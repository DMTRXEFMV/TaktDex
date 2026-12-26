//! Synchronous in-process kernels. The Windows host owns file access and USB
//! authorization. Only borrowed buffers and fixed-size numeric records cross FFI.
use memchr::memrchr;
use regex_lite::Regex;
use serde_json::Value;
use std::sync::LazyLock;
static PHASE: LazyLock<Regex> = LazyLock::new(|| {
    Regex::new(r#"^\{"timestamp":"([^"]+)",.{0,135}"type":"event_msg","payload":\{"type":"(task_started|task_complete|turn_aborted|task_cancelled|task_failed|turn_failed)""#).unwrap()
});
static QUESTION: LazyLock<Regex> = LazyLock::new(|| {
    Regex::new(r#"^\{"timestamp":"([^"]+)",.{0,100}"type":"response_item","payload":\{"type":"(?:function_call",[^{}]{0,160}"name":"request_user_input_async"|message",[^{}]{0,120}"role":"user","content":\[\{"type":"input_text","text":"<send_user_message_question_reply>)"#).unwrap()
});
fn time(s: &str) -> Option<i64> {
    chrono::DateTime::parse_from_rfc3339(s)
        .ok()
        .map(|d| d.timestamp_millis())
}
fn lifecycle(line: &[u8]) -> Option<(i64, i64)> {
    let b = &line[..line.len().min(480)];
    if !b.starts_with(b"{\"timestamp\":\"")
        || !(memchr::memmem::find(b, b"\"event_msg\"").is_some()
            || memchr::memmem::find(b, b"request_user_input_async").is_some()
            || memchr::memmem::find(b, b"<send_user_message_question_reply>").is_some())
    {
        return None;
    }
    let s = std::str::from_utf8(b)
        .unwrap_or_else(|e| std::str::from_utf8(&b[..e.valid_up_to()]).unwrap_or_default());
    let c = PHASE.captures(s).or_else(|| QUESTION.captures(s))?;
    let at = time(&c[1])?;
    let id = match c.get(2).map(|x| x.as_str()) {
        Some("task_started") => 1,
        Some("task_complete") => 2,
        Some("task_failed" | "turn_failed") => 3,
        None if s.contains("<send_user_message_question_reply>") => 1,
        None => 5,
        _ => 4,
    };
    Some((id, at / 1000))
}
fn window(v: &Value) -> Option<[i64; 3]> {
    let mins = v["window_minutes"].as_i64()?;
    let used = v["used_percent"].as_f64()?;
    if !(1..=i32::MAX as i64).contains(&mins) || !used.is_finite() {
        return None;
    }
    Some([
        mins,
        used.clamp(0., 100.).to_bits() as i64,
        v["resets_at"].as_i64().unwrap_or(-1),
    ])
}
fn tokens(line: &[u8], out: &mut [i64; 16]) {
    if !(70..=16384).contains(&line.len())
        || memchr::memmem::find(&line[..line.len().min(256)], b"\"token_count\"").is_none()
    {
        return;
    }
    let Ok(v) = serde_json::from_slice::<Value>(line) else {
        return;
    };
    let p = &v["payload"];
    if v["type"] != "event_msg" || p["type"] != "token_count" {
        return;
    }
    let Some(at) = v["timestamp"].as_str().and_then(time) else {
        return;
    };
    let info = &p["info"];
    if let Some(total) = info["total_token_usage"]["total_tokens"].as_i64() {
        if total >= 0 && at > out[12] {
            out[12] = at;
            out[13] = total
        }
    }
    if let (Some(n), Some(cap)) = (
        info["last_token_usage"]["total_tokens"].as_i64(),
        info["model_context_window"].as_i64(),
    ) {
        if at > out[2] && n >= 0 && cap > 0 {
            out[2] = at;
            out[3] = n;
            out[4] = cap
        }
    }
    let r = &p["rate_limits"];
    if at <= out[5]
        || !(r["limit_id"].is_null() || matches!(r["limit_id"].as_str(), Some("" | "codex")))
    {
        return;
    }
    let a = window(&r["primary"]);
    let b = window(&r["secondary"]);
    if a.is_some() || b.is_some() {
        out[5] = at;
        out[6..9].copy_from_slice(&a.unwrap_or_default());
        out[9..12].copy_from_slice(&b.unwrap_or_default())
    }
}
// Entries beginning in the overlap belong to the adjacent block.
fn scan(data: &[u8], stop: usize, phase: bool) -> [i64; 16] {
    let mut out = [0; 16];
    let mut end = data.len();
    while end > 0 {
        let i = memrchr(b'\n', &data[..end]).map_or(0, |p| p + 1);
        if i < stop && i < end && data[i] == b'{' {
            if phase {
                if let Some((id, at)) = lifecycle(&data[i..end]) {
                    out[0] = id;
                    out[1] = at;
                    break;
                }
            } else {
                tokens(&data[i..end], &mut out);
                if out[2] > 0 && out[5] > 0 {
                    break;
                }
            }
        }
        if i == 0 {
            break;
        }
        end = i - 1;
    }
    out
}
/// # Safety
/// Caller pins len input bytes and 16 output i64 values in separate arrays.
#[no_mangle]
pub unsafe extern "C" fn td_scan(
    src: *const u8,
    len: usize,
    stop: usize,
    mode: i32,
    out: *mut i64,
) -> i32 {
    if src.is_null() || out.is_null() || len > 1048576 || stop > len {
        return 0;
    }
    let x = scan(std::slice::from_raw_parts(src, len), stop, mode == 1);
    std::ptr::copy_nonoverlapping(x.as_ptr(), out, 16);
    1
}
// Read the last complete quota sample for this exact week before local midnight.
// The host supplies a block with overlap. Never count the same record twice.
fn opening(data: &[u8], stop: usize, day: i64, reset: i64, best: i64) -> [i64; 2] {
    let mut end = data.len();
    while let Some(last) = memrchr(b'\n', &data[..end]) {
        let start = memrchr(b'\n', &data[..last]).map_or(0, |p| p + 1);
        if start < stop && last - start < 16384 && data[start] == b'{' {
            let mut r = [0; 16];
            tokens(&data[start..last], &mut r);
            if r[5] > 0 && r[5] < day.saturating_mul(1000) {
                if r[5] <= best || r[5] < reset.saturating_sub(604800).saturating_mul(1000) {
                    return [-1, 0];
                }
                for i in [6, 9] {
                    if r[i] == 10080 && r[i + 2] == reset {
                        return [r[5], r[i + 1]];
                    }
                }
            }
        }
        if start == 0 {
            break;
        }
        end = start;
    }
    [0, 0]
}
/// # Safety
/// Caller pins len input bytes and two writable i64 values in separate arrays.
#[no_mangle]
pub unsafe extern "C" fn td_opening(
    src: *const u8,
    len: usize,
    stop: usize,
    day: i64,
    reset: i64,
    best: i64,
    out: *mut i64,
) -> i32 {
    if src.is_null() || out.is_null() || len > 1048576 || stop > len {
        return 0;
    }
    let value = opening(std::slice::from_raw_parts(src, len), stop, day, reset, best);
    std::ptr::copy_nonoverlapping(value.as_ptr(), out, 2);
    1
}
#[repr(C)]
struct Memory {
    len: u32,
    load: u32,
    rest: [u64; 7],
}
#[cfg(windows)]
#[link(name = "kernel32")]
extern "system" {
    fn GetSystemTimes(idle: *mut u64, k: *mut u64, u: *mut u64) -> i32;
    fn GlobalMemoryStatusEx(m: *mut Memory) -> i32;
}
/// # Safety
/// Caller supplies four writable u64 words. History stays in the host for fallback.
#[cfg(windows)]
#[no_mangle]
pub unsafe extern "C" fn td_system(out: *mut u64) -> i32 {
    if out.is_null() {
        return 0;
    }
    let result = std::slice::from_raw_parts_mut(out, 4);
    let (mut idle, mut k, mut u) = (0, 0, 0);
    let mut m = Memory {
        len: std::mem::size_of::<Memory>() as u32,
        load: 0,
        rest: [0; 7],
    };
    if GetSystemTimes(&mut idle, &mut k, &mut u) == 0 || GlobalMemoryStatusEx(&mut m) == 0 {
        return 0;
    }
    let tot = k + u;
    let used =
        1. - idle.saturating_sub(result[0]) as f64 / tot.saturating_sub(result[1]).max(1) as f64;
    result.copy_from_slice(&[
        idle,
        tot,
        (100. * used).round_ties_even().clamp(0., 100.) as u64,
        m.load as u64,
    ]);
    1
}
// Produce one contiguous response. Only UTF-8 conversion and framing, no commands.
fn encode(text: &[u16], header: &[u8], dest: &mut [u8]) -> Option<usize> {
    let reserved = header.len() + 16;
    if dest.len() < reserved {
        return None;
    }
    let mut n = reserved;
    for c in char::decode_utf16(text.iter().copied()) {
        n += c
            .unwrap_or(char::REPLACEMENT_CHARACTER)
            .encode_utf8(dest.get_mut(n..n + 4)?)
            .len();
    }
    let size = n - reserved;
    let length = size.to_string();
    let offset = header.len() + length.len() + 4;
    dest.copy_within(reserved..n, offset);
    dest[..header.len()].copy_from_slice(header);
    dest[header.len()..offset - 4].copy_from_slice(length.as_bytes());
    dest[offset - 4..offset].copy_from_slice(b"\r\n\r\n");
    Some(offset + size)
}
/// # Safety
/// Host pins three non-overlapping arrays of the lengths given, valid until return.
#[no_mangle]
pub unsafe extern "C" fn td_frame(
    s: *const u16,
    n: usize,
    h: *const u8,
    m: usize,
    out: *mut u8,
    len: usize,
) -> i32 {
    if s.is_null() || h.is_null() || out.is_null() || n > 2097152 || m > 1024 || len > 8388608 {
        return 0;
    }
    encode(
        std::slice::from_raw_parts(s, n),
        std::slice::from_raw_parts(h, m),
        std::slice::from_raw_parts_mut(out, len),
    )
    .unwrap_or_default() as i32
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn task() {
        let line=br#"{"timestamp":"2026-01-03T08:03:00Z","type":"event_msg","payload":{"type":"task_complete"}}"#;
        assert_eq!(scan(line, line.len(), true)[0], 2);
        assert_eq!(scan(line, 0, true)[0], 0);
        let sample=br#"{"timestamp":"2026-01-03T08:03:00Z","type":"event_msg","payload":{"type":"token_count","info":{"model_context_window":250000,"last_token_usage":{"total_tokens":18}},"rate_limits":{"primary":{"used_percent":70.5,"window_minutes":10080}}}}"#;
        let x = scan(sample, sample.len(), false);
        assert_eq!(&x[3..5], &[18, 250000]);
        assert_eq!(x[6], 10080);
        assert_eq!(f64::from_bits(x[7] as u64), 70.5);
        assert_eq!(x[8], -1);
        assert_eq!(
            scan(&sample[..sample.len() - 1], sample.len() - 1, false)[2],
            0
        );
    }
    #[test]
    fn weekly_boundary() {
        let s=br#"{"timestamp":"2026-01-03T08:03:00Z","type":"event_msg","payload":{"type":"token_count","rate_limits":{"secondary":{"used_percent":12.5,"window_minutes":10080,"resets_at":1767490000}}}}
"#;
        let t = time("2026-01-03T08:03:00Z").unwrap() / 1000;
        let line = [s.as_slice(), b"{}\n", b"{"].concat();
        let run = |day, reset, prior| opening(&line, line.len(), day, reset, prior);
        assert_eq!(run(t, 1767490000, 0)[0], 0);
        assert_eq!(run(t + 2, 1767490001, 0)[0], 0);
        assert_eq!(
            run(t + 2, 1767490000, 0),
            [t * 1000, 12.5f64.to_bits() as i64]
        );
        assert_eq!(run(t + 2, 1767490000, t * 1000)[0], -1);
    }
    #[test]
    fn unicode() {
        let mut dest = [0; 100];
        let text = "я🚀";
        let n = encode(&text.encode_utf16().collect::<Vec<_>>(), b"len:", &mut dest).unwrap();
        assert_eq!(&dest[..n], "len:6\r\n\r\nя🚀".as_bytes());
        assert_eq!(encode(&[], b"", &mut []), None);
    }
}

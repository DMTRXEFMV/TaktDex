//! TaktDex read-only telemetry. No arguments from the network, no remote listeners.
mod ksp;
use std::{
    io::{self, BufRead, Write},
    net::UdpSocket,
    thread,
    time::{Duration, Instant},
};
const NONE: f64 = -999999.;
fn valid(a: &[f64]) -> bool {
    a.iter().all(|v| v.is_finite() && v.abs() <= 1e15)
}
fn dash(b: &[u8]) -> Option<[f64; 12]> {
    if !matches!(b.len(), 311 | 331) || b[..4] != 1u32.to_le_bytes() {
        return None;
    }
    let f = |i: usize| f32::from_le_bytes(b[i..i + 4].try_into().unwrap()) as f64;
    let a = [
        3.,
        f(244) * 3.6,
        b[302] as f64,
        u16::from_le_bytes([b[300], b[301]]) as f64 + 1.,
        NONE,
        b[307] as f64,
        f(16),
        NONE,
        f(292),
        f(284),
        f(232),
        f(240),
    ];
    (valid(&a) && a[1] >= 0. && a[6] >= 0.).then_some(a)
}
fn emit(a: &[f64]) -> io::Result<()> {
    if valid(a) {
        let mut out = io::stdout().lock();
        writeln!(out, "{a:?}")?;
        out.flush()?;
    }
    Ok(())
}
fn forza(port: u16) -> io::Result<()> {
    let sock = UdpSocket::bind(("127.0.0.1", port))?;
    let mut b = [0; 65536];
    let mut prev = None;
    let mut last = Instant::now() - Duration::from_secs(5);
    loop {
        let n = sock.recv(&mut b)?;
        if let Some(a) = dash(&b[..n]) {
            let stamp = u32::from_le_bytes(b[4..8].try_into().unwrap());
            if let Some(t) = prev {
                if stamp != 0
                    && last.elapsed() < Duration::from_millis(800)
                    && (stamp == t || stamp.wrapping_sub(t) > i32::MAX as u32)
                {
                    continue;
                }
            }
            if last.elapsed() >= Duration::from_millis(12) {
                emit(&a)?;
                prev = Some(stamp);
                last = Instant::now();
            }
        }
    }
}
fn main() -> io::Result<()> {
    let args: Vec<_> = std::env::args().collect();
    if args.get(1).map(String::as_str) == Some("check") {
        return emit(&[218.]);
    }
    // End the helper even if the host crashes with the game idle.
    thread::spawn(|| {
        let mut buf = String::new();
        let _ = io::stdin().lock().read_line(&mut buf);
        std::process::exit(0)
    });
    match args.get(1).map(String::as_str) {
        Some("forza") => forza(args.get(2).and_then(|v| v.parse().ok()).unwrap_or(20777)),
        Some("ksp") => ksp::run(),
        _ => Err(io::ErrorKind::InvalidInput.into()),
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn race() {
        let mut b = [0; 331];
        assert!(dash(&b).is_none());
        b[0] = 1;
        b[244..248].copy_from_slice(&25f32.to_le_bytes());
        b[300] = 3;
        b[302] = 4;
        b[307] = 6;
        b[292..296].copy_from_slice(&42f32.to_le_bytes());
        for n in [311, 331] {
            let a = dash(&b[..n]).unwrap();
            assert_eq!((a[1], a[2], a[3], a[5], a[8]), (90., 4., 4., 6., 42.));
        }
        for n in 0..311 {
            assert!(dash(&b[..n]).is_none());
        }
        b[232..236].copy_from_slice(&f32::NAN.to_le_bytes());
        assert!(dash(&b).is_none());
    }
}

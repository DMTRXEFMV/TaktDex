//! NV21 -> normalised RGB tensor, for hand crops and the face detector.
//! No allocator, filesystem, network or retained pointers. Built directly for Android.
#![no_std]
#![allow(clippy::too_many_arguments)]
#[cfg(not(test))]
#[panic_handler]
fn panic(_: &core::panic::PanicInfo) -> ! {
    loop {
        core::hint::spin_loop()
    }
}
#[cfg(not(test))]
#[no_mangle]
pub extern "C" fn rust_eh_personality() {}
use core::{ffi::c_void, mem::transmute};
type Env = *mut *const *const ();
type Obj = *mut c_void;
fn convert(
    frame: &[u8],
    w: i32,
    h: i32,
    flip: bool,
    out: &mut [f32],
    dim: i32,
    cx: f32,
    cy: f32,
    a: f32,
    b: f32,
    face: bool,
) {
    let u = 0.5 - dim as f32 * 0.5;
    let mut dst = out.chunks_exact_mut(3);
    for j in 0..dim {
        let v = j as f32 + u;
        let mut xx = cx + a * u - b * v;
        let mut yy = cy + b * u + a * v;
        for i in 0..dim {
            let (mut x, mut y) = if face {
                (((i as f32 + u) * a + cx) as i32, (v * a + cy) as i32)
            } else {
                (xx as i32, yy as i32)
            };
            xx += a;
            yy += b;
            let Some(px) = dst.next() else { return };
            if x < 0 || y < 0 || x >= w || y >= h {
                px.fill(if face { -1. } else { 0. });
                continue;
            }
            if flip {
                y = h - 1 - y
            } else {
                x = w - 1 - x
            }
            let off = (w * h + (y >> 1) * w + (x & !1)) as usize;
            let l = 298 * (frame[(y * w + x) as usize] as i32 - 16);
            let v = frame[off] as i32 - 128;
            let u = frame[off + 1] as i32 - 128;
            for (p, c) in px
                .iter_mut()
                .zip([l + 409 * v, l - 100 * u - 208 * v, l + 516 * u])
            {
                let val = ((c + 128) >> 8).clamp(0, 255) as f32;
                *p = if face { val / 127.5 - 1.0 } else { val / 255.0 };
            }
        }
    }
}
/// # Safety
/// Called only by ART with a live JNIEnv, byte[] and a separate direct ByteBuffer.
/// JNI table offsets from jni.h (JNI 1.4). Never call JNI with an array pinned.
#[no_mangle]
pub unsafe extern "system" fn Java_app_tactdeck_panel_Pixels219_fill(
    env: Env,
    _class: Obj,
    src: Obj,
    w: i32,
    h: i32,
    flip: i32,
    buf: Obj,
    dim: i32,
    cx: f32,
    cy: f32,
    a: f32,
    b: f32,
    face: i32,
) -> i32 {
    if src.is_null()
        || buf.is_null()
        || !(2..=8192).contains(&w)
        || !(2..=8192).contains(&h)
        || (w | h) & 1 != 0
        || !matches!(dim, 128 | 192 | 224)
    {
        return 0;
    }
    let length: unsafe extern "system" fn(Env, Obj) -> i32 = transmute(*(*env).add(171));
    let addr: unsafe extern "system" fn(Env, Obj) -> *mut f32 = transmute(*(*env).add(230));
    let capacity: unsafe extern "system" fn(Env, Obj) -> i64 = transmute(*(*env).add(231));
    let pin: unsafe extern "system" fn(Env, Obj, *mut u8) -> *mut u8 = transmute(*(*env).add(222));
    let release: unsafe extern "system" fn(Env, Obj, *mut u8, i32) = transmute(*(*env).add(223));
    let n = dim * dim * 3;
    let bytes = w * h * 3 / 2;
    let dst = addr(env, buf);
    if dst.is_null()
        || (dst as usize) & 3 != 0
        || capacity(env, buf) < i64::from(n) * 4
        || length(env, src) < bytes
    {
        return 0;
    }
    let ptr = pin(env, src, core::ptr::null_mut());
    if ptr.is_null() {
        return 0;
    }
    convert(
        core::slice::from_raw_parts(ptr, bytes as usize),
        w,
        h,
        flip != 0,
        core::slice::from_raw_parts_mut(dst, n as usize),
        dim,
        cx,
        cy,
        a,
        b,
        face != 0,
    );
    release(env, src, ptr, 2);
    1
}
#[test]
fn black_white() {
    let mut rgb = [0.; 12];
    convert(
        &[16, 235, 16, 235, 128, 128],
        2,
        2,
        false,
        &mut rgb,
        2,
        1.,
        1.,
        1.,
        0.,
        true,
    );
    assert_eq!(rgb, [1., 1., 1., -1., -1., -1., 1., 1., 1., -1., -1., -1.]);
}

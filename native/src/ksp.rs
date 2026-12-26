//! Small, read-only subset of the kRPC 0.5.4 protobuf wire format.
//! https://github.com/krpc/krpc/blob/v0.5.4/protobuf/krpc.proto
use super::{emit, NONE};
use std::io::{self, Read, Write};
use std::net::TcpStream;
use std::time::{Duration, Instant};
type Bytes = Vec<u8>;
type Result<T> = io::Result<T>;
fn bad() -> io::Error {
    io::ErrorKind::InvalidData.into()
}
fn num(mut n: usize) -> Bytes {
    let mut b = vec![];
    while n > 127 {
        b.push(n as u8 | 128);
        n >>= 7
    }
    b.push(n as u8);
    b
}
fn size(mut r: impl Read) -> Result<usize> {
    let mut n = 0;
    for i in 0..4 {
        let mut b = [0];
        r.read_exact(&mut b)?;
        n |= ((b[0] & 127) as usize) << (i * 7);
        if b[0] < 128 {
            return Ok(n);
        }
    }
    Err(bad())
}
fn put(dst: &mut Bytes, field: u8, data: &[u8]) {
    dst.push(field * 8 + 2);
    dst.extend(num(data.len()));
    dst.extend(data)
}
fn fields(mut b: &[u8], tag: u8) -> Result<Vec<&[u8]>> {
    let mut items = vec![];
    while !b.is_empty() {
        let id = b[0];
        b = &b[1..];
        if id != tag * 8 + 2 || items.len() >= 1024 {
            return Err(bad());
        }
        let n = size(&mut b)?;
        items.push(b.get(..n).ok_or_else(bad)?);
        b = &b[n..];
    }
    Ok(items)
}
fn call(name: &str, args: &[&[u8]]) -> Bytes {
    let mut m = vec![];
    put(&mut m, 1, b"SpaceCenter");
    put(&mut m, 2, name.as_bytes());
    for (i, v) in args.iter().enumerate() {
        let mut arg = vec![8, i as u8];
        put(&mut arg, 2, v);
        put(&mut m, 3, &arg)
    }
    m
}
struct Client(TcpStream);
impl Client {
    fn send(&mut self, req: Bytes) -> Result<Bytes> {
        let mut frame = num(req.len());
        frame.extend(req);
        self.0.write_all(&frame)?;
        let n = size(&mut self.0)?;
        if n > 65536 {
            return Err(bad());
        }
        let mut buf = vec![0; n];
        self.0.read_exact(&mut buf)?;
        Ok(buf)
    }
    fn batch(&mut self, calls: &[Bytes]) -> Result<Vec<Bytes>> {
        let mut req = vec![];
        for c in calls {
            put(&mut req, 1, c)
        }
        let r = self.send(req)?;
        let mut replies = vec![];
        for result in fields(&r, 2)? {
            let v = fields(result, 2)?;
            replies.push(v.first().copied().unwrap_or_default().to_vec());
        }
        if replies.len() != calls.len() {
            return Err(bad());
        }
        Ok(replies)
    }
    fn one(&mut self, name: &str, a: &[&[u8]]) -> Result<Bytes> {
        Ok(self.batch(&[call(name, a)])?.remove(0))
    }
}
fn scalar(b: &[u8]) -> Result<f64> {
    match b.len() {
        4 => Ok(f32::from_le_bytes(b.try_into().unwrap()) as f64),
        8 => Ok(f64::from_le_bytes(b.try_into().unwrap())),
        _ => Err(bad()),
    }
}
fn marker(b: &[u8]) -> Result<[f64; 2]> {
    if b.is_empty() {
        return Ok([180., 180.]);
    }
    let v = fields(b, 1)?;
    if v.len() != 3 {
        return Err(bad());
    }
    let (x, y, z) = (scalar(v[0])?, scalar(v[1])?, scalar(v[2])?);
    if x.hypot(y).hypot(z) < 0.1 {
        return Ok([180., 180.]);
    }
    Ok([x.atan2(y).to_degrees(), (-z).atan2(x.hypot(y)).to_degrees()])
}
fn present(b: &[u8]) -> bool {
    !b.is_empty() && b != [0]
}
struct Vessel {
    v: Bytes,
    frame: Bytes,
    body: Vec<Bytes>,
    read: Vec<Bytes>,
}
impl Vessel {
    fn open(c: &mut Client, v: Bytes) -> Result<Self> {
        let handles = c.batch(&[
            call("Vessel_Flight", &[&v, &[0]]),
            call("Vessel_get_Orbit", &[&v]),
            call("Vessel_get_Resources", &[&v]),
            call("Vessel_get_ReferenceFrame", &[&v]),
            call("Vessel_get_Control", &[&v]),
        ])?;
        let f = &handles[0];
        let o = &handles[1];
        let r = &handles[2];
        let frame = handles[3].clone();
        let body = c.one("Orbit_get_Body", &[o])?;
        let refs = c.batch(&[
            call("CelestialBody_get_ReferenceFrame", &[&body]),
            call("CelestialBody_get_NonRotatingReferenceFrame", &[&body]),
        ])?;
        let mut read: Vec<_> = [
            "MeanAltitude",
            "Speed",
            "Pitch",
            "VerticalSpeed",
            "Latitude",
            "Heading",
            "Roll",
            "Longitude",
        ]
        .iter()
        .map(|name| call(&format!("Flight_get_{name}"), &[f]))
        .collect();
        for name in ["ApoapsisAltitude", "PeriapsisAltitude", "TrueAnomaly"] {
            read.push(call(&format!("Orbit_get_{name}"), &[o]))
        }
        for name in ["Resources_Amount", "Resources_Max"] {
            read.push(call(name, &[r, b"\x0aLiquidFuel"]))
        }
        for rf in &refs {
            read.push(call("Vessel_Velocity", &[&v, rf]))
        }
        read.push(call("get_TargetVessel", &[]));
        read.push(call("Control_get_Nodes", &[&handles[4]]));
        read.push(call("get_ActiveVessel", &[]));
        Ok(Self {
            v,
            frame,
            body: refs,
            read,
        })
    }
    fn sample(&self, c: &mut Client) -> Result<Vec<f64>> {
        let x = c.batch(&self.read)?;
        if x[17] != self.v {
            return Err(bad());
        }
        let v = x[..13]
            .iter()
            .map(|a| scalar(a))
            .collect::<Result<Vec<_>>>()?;
        let mut out = vec![
            1.,
            v[0] / 1000.,
            v[1],
            if v[8].is_finite() { v[8] / 1000. } else { NONE },
            v[9] / 1000.,
            if v[12] > 0. {
                100. * v[11] / v[12]
            } else {
                NONE
            },
            v[2],
            -v[3],
            v[4],
            v[5],
            v[6],
            v[7],
        ];
        let mut more: Vec<_> = (0..2)
            .map(|i| {
                call(
                    "TransformDirection",
                    &[&x[13 + i], &self.body[i], &self.frame],
                )
            })
            .collect();
        let target = present(&x[15]);
        if target {
            more.push(call("Vessel_Position", &[&x[15], &self.frame]))
        }
        let nodes = fields(&x[16], 1)?;
        if let Some(node) = nodes.first() {
            more.push(call("Node_RemainingBurnVector", &[node, &self.frame]))
        }
        let m = c.batch(&more)?;
        out.extend(marker(&m[0])?);
        out.extend(marker(&m[1])?);
        out.extend(if target { marker(&m[2])? } else { [180., 180.] });
        out.push(v[10]);
        out.extend(if nodes.is_empty() {
            [180., 180.]
        } else {
            marker(m.last().unwrap())?
        });
        Ok(out)
    }
}
pub fn run() -> Result<()> {
    let mut c = Client(TcpStream::connect_timeout(
        &([127, 0, 0, 1], 50000).into(),
        Duration::from_secs(2),
    )?);
    c.0.set_nodelay(true)?;
    c.0.set_read_timeout(Some(Duration::from_secs(10)))?;
    c.0.set_write_timeout(Some(Duration::from_secs(2)))?;
    let mut hello = vec![];
    put(&mut hello, 2, b"TaktDex");
    let response = c.send(hello)?;
    if response.is_empty() || response[0] == 8 && response.get(1) != Some(&0) {
        return Err(bad());
    }
    c.0.set_read_timeout(Some(Duration::from_secs(2)))?;
    loop {
        let v = c.one("get_ActiveVessel", &[])?;
        if !present(&v) {
            std::thread::sleep(Duration::from_millis(500));
            continue;
        }
        let vessel = Vessel::open(&mut c, v)?;
        let start = Instant::now();
        while start.elapsed() < Duration::from_secs(3) {
            let t = Instant::now();
            let a = vessel.sample(&mut c)?;
            if t.elapsed() < Duration::from_millis(500) {
                emit(&a)?
            }
            std::thread::sleep(Duration::from_millis(30).saturating_sub(t.elapsed()));
        }
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn bounds() {
        assert!(fields(&[10, 3, 7], 1).is_err());
        assert!(size(&[255; 8][..]).is_err());
        assert!(fields(&[10, 0], 2).is_err());
        for n in [0, 127, 128, 255, 65536] {
            assert_eq!(size(num(n).as_slice()).unwrap(), n)
        }
    }
    #[test]
    fn orientation() {
        let mut v = vec![];
        for n in [1.0f64, 0., 1.] {
            put(&mut v, 1, &n.to_le_bytes())
        }
        assert_eq!(marker(&v).unwrap(), [90., -45.]);
        assert_eq!(marker(&[]).unwrap(), [180., 180.]);
    }

    #[test]
    fn loopback_orbit() {
        let server = std::net::TcpListener::bind("127.0.0.1:0").unwrap();
        let addr = server.local_addr().unwrap();
        let peer = std::thread::spawn(move || {
            let (mut sock, _) = server.accept().unwrap();
            sock.set_read_timeout(Some(Duration::from_secs(3))).unwrap();
            sock.set_nodelay(true).unwrap();
            let mut vec3 = vec![];
            for v in [1.0f64, 0., 1.] {
                put(&mut vec3, 1, &v.to_le_bytes());
            }
            let mut sample: Vec<Bytes> = [
                105000.0f64,
                2500.,
                10.,
                -5.,
                32.,
                90.,
                -20.,
                80.,
                115000.,
                100000.,
                1.5,
                50.,
                200.,
            ]
            .iter()
            .map(|n| n.to_le_bytes().to_vec())
            .collect();
            sample.extend([vec3.clone(), vec3.clone(), vec![0], vec![], vec![1]]);
            for values in [
                vec![vec![2]; 5],
                vec![vec![3]],
                vec![vec![4]; 2],
                sample,
                vec![vec3.clone(), vec3],
            ] {
                let len = size(&mut sock).unwrap();
                let mut b = vec![0; len];
                sock.read_exact(&mut b).unwrap();
                let calls = fields(&b, 1).unwrap();
                assert_eq!(calls.len(), values.len());
                let mut response = vec![];
                for (call, raw) in calls.iter().zip(values) {
                    assert!(call.starts_with(b"\x0a\x0bSpaceCenter"));
                    assert!(!call.windows(4).any(|p| p == b"set_"));
                    let mut r = vec![];
                    if !raw.is_empty() {
                        put(&mut r, 2, &raw);
                    }
                    put(&mut response, 2, &r);
                }
                sock.write_all(&num(response.len())).unwrap();
                sock.write_all(&response).unwrap();
            }
        });
        let mut client = Client(TcpStream::connect(addr).unwrap());
        let ship = Vessel::open(&mut client, vec![1]).unwrap();
        let out = ship.sample(&mut client).unwrap();
        assert_eq!(
            out,
            [
                1., 105., 2500., 115., 100., 25., 10., 5., 32., 90., -20., 80., 90., -45., 90.,
                -45., 180., 180., 1.5, 180., 180.
            ]
        );
        peer.join().unwrap();
    }
}

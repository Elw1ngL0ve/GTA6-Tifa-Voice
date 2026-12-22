//! Offline replay through the very same Windows lookup, file I/O and PCM decoder as VODKA.
//! Input records: u32 row, u32 packet page size (0 for flat), u32 bytes, packet pages.
#[path = "../../core/crates/larp-opus/src/voice_en.rs"]
mod voice_en;
use std::io::{self, BufReader, BufWriter, Read, Write};

fn value(r: &mut impl Read) -> io::Result<u32> {
    let mut bytes = [0; 4];
    r.read_exact(&mut bytes)?;
    Ok(u32::from_le_bytes(bytes))
}

fn main() -> io::Result<()> {
    let mut r = BufReader::new(io::stdin().lock());
    let mut w = BufWriter::new(io::stdout().lock());
    voice_en::load();
    loop {
        let id = value(&mut r)?;
        if id == u32::MAX {break;}
        let page = value(&mut r)? as usize;
        let len = value(&mut r)? as usize;
        let mut bytes = vec![0;len];
        r.read_exact(&mut bytes)?;
        let mut hits = Vec::new();
        let mut count = 0;
        let mut stereo = 0;
        let mut changed = 0;
        let mut short = 0;
        let mut pcm = [f32::NAN; 1920];
        for block in bytes.chunks(if page==0 {len} else {page}) {
            let mut input = block;
            while input.len() >= 2 {
                let len = u16::from_le_bytes([input[0],input[1]]) as usize;
                if len==0 || len==65535 {break;}
                assert!(len<=1275 && len+2<=input.len(), "bad packet at row {id}");
                let packet=&input[2..2+len];
                input=&input[2+len..];
                let ch=1+((packet[0]>>2)&1) as usize;
                if ch==2 {stereo+=1;}
                if len<8 {short+=1;}
                pcm[0]=f32::NAN;
                voice_en::replace(packet,ch,&mut pcm[..960*ch]);
                if count%8==0 {hits.push(0u8);}
                if pcm[0].is_finite() {
                    *hits.last_mut().unwrap() |= 1 << (count%8);
                    if pcm[..960*ch].iter().any(|&x|x!=0.0) {changed+=1;}
                }
                count+=1;
            }
        }
        for v in [id,count,short,stereo,changed] {w.write_all(&v.to_le_bytes())?;}
        w.write_all(&hits)?;
    }
    w.flush()
}

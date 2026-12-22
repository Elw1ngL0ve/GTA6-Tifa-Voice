//! Local English voice bank. Leave the real Opus stream intact so decoder
//! history, scrubbing, packet skips and mixer timing are all preserved.
use std::fs::File;
use std::io::{self, Read, Seek, SeekFrom};
use std::os::windows::fs::FileExt;
use std::sync::OnceLock;
use std::sync::atomic::{AtomicBool, Ordering};

#[path = "voice_compact.rs"]
mod compact;
#[path = "voice_tracks.rs"]
pub(crate) mod tracks;
use compact::v2 as codec;
use codec::{FRAME, RAW, LENGTH_BITS, LENGTH_MASK};

const HEADER: u64 = 64;
const PCM_ENTRY: usize = 16;
const PACKED_ENTRY: usize = 20;
const MAX_ENTRIES: u64 = 12_000_000;
static PACK: OnceLock<Option<Pack>> = OnceLock::new();
static FIRST: AtomicBool = AtomicBool::new(false);

enum Format {
    Pcm,
    Lossless,
    Compact(Box<compact::Tables>),
    Tracks(Box<compact::Tables>, Option<Box<tracks::Index>>),
}

struct Pack {
    file: File,
    index: Vec<u8>,
    index_offset: u64,
    format: Format,
}

fn u32le(bytes: &[u8]) -> u32 {
    u32::from_le_bytes(bytes[..4].try_into().unwrap())
}
fn u64le(bytes: &[u8]) -> u64 {
    u64::from_le_bytes(bytes[..8].try_into().unwrap())
}

impl Pack {
    fn open() -> io::Result<Option<Self>> {
        let exe = std::env::current_exe()?;
        let Some(dir) = exe.parent() else { return Ok(None) };
        if dir.join("TifaEN.off").is_file() { return Ok(None); }
        let mut file = match File::open(dir.join("TifaEN.voice")) {
            Ok(f) => f,
            Err(e) if e.kind() == io::ErrorKind::NotFound => return Ok(None),
            Err(e) => return Err(e),
        };
        let mut head = [0u8; HEADER as usize];
        file.read_exact(&mut head)?;
        let slots = u64le(&head[16..]);
        let entries = u64le(&head[24..]);
        let lines = u64le(&head[32..]);
        let magic = &head[..8];
        if u32le(&head[8..]) != 48000
            || u32le(&head[12..]) != FRAME as u32 || slots > MAX_ENTRIES
            || entries == 0 || entries > slots || lines == 0 || lines > slots {
            return Err(io::Error::new(io::ErrorKind::InvalidData, "invalid Tifa English voice header"));
        }
        let (index_offset, table_size, mut format, label) = if magic == tracks::PACKED {
            let (offset,size)=tracks::Index::layout(&head)?;
            let n=file.metadata()?.len().checked_sub(offset)
                .filter(|&n|n<=size as u64).ok_or_else(||io::Error::new(io::ErrorKind::InvalidData,"invalid compact ID directory"))?;
            (offset,n,Format::Tracks(Box::new(compact::Tables::new()),None),"native AWC ID V5")
        } else if magic == tracks::MAGIC {
            let (offset, size) = tracks::Index::layout(&head)?;
            (offset,size as u64,Format::Tracks(Box::new(compact::Tables::new()),None),"native AWC ID V4")
        } else if magic == compact::MAGIC {
            let size = compact::index_len(entries as usize)
                .ok_or_else(|| io::Error::new(io::ErrorKind::InvalidData, "oversized voice index"))?;
            (u64le(&head[48..]), size as u64, Format::Compact(Box::new(compact::Tables::new())), "lossless V3")
        } else if magic == b"TIFAVC02" {
            (u64le(&head[48..]), entries * PACKED_ENTRY as u64, Format::Lossless, "lossless V2")
        } else if magic == b"TIFAVC01" {
            (HEADER + slots * RAW as u64, entries * PCM_ENTRY as u64, Format::Pcm, "PCM")
        } else {
            return Err(io::Error::new(io::ErrorKind::InvalidData, "unknown Tifa English voice format"));
        };
        if index_offset < HEADER || index_offset.checked_add(table_size) != Some(file.metadata()?.len()) {
            return Err(io::Error::new(io::ErrorKind::InvalidData, "incomplete Tifa English voice bank"));
        }
        let mut index = vec![0u8; table_size as usize];
        file.seek(SeekFrom::Start(index_offset))?;
        file.read_exact(&mut index)?;
        if magic==tracks::PACKED {index=tracks::unpack(&head,&index)?;}
        if let Format::Tracks(_, directory) = &mut format {
            *directory = Some(Box::new(tracks::Index::open(&head, &index)?));
        }
        eprintln!("[Tifa EN] ready, {lines} streams, {entries} packet keys, {label}");
        Ok(Some(Self { file, index, index_offset, format }))
    }
    #[inline]
    fn lookup<const WIDTH: usize>(&self, key: u64, tag: u32) -> Option<&[u8]> {
        let entries = self.index.as_chunks::<WIDTH>().0;
        let i = entries.binary_search_by_key(&(key, tag), |r| (u64le(r), u32le(&r[8..]))).ok()?;
        Some(&entries[i][12..])
    }

    #[inline]
    fn find(&self, packet: &[u8], cursor:&mut tracks::Cursor) -> Option<(u64, usize)> {
        let mut key = 0xcbf29ce484222325_u64 ^ packet.len() as u64;
        for &b in packet {
            key = (key ^ u64::from(b)).wrapping_mul(0x100000001b3);
        }
        // The table is ordered by the whole packet fingerprint and a
        // second, direct 4-byte check. Generic silence has no entry.
        let tag = u32le(&packet[1..]);
        let (pos, size) = match &self.format {
            Format::Tracks(_, directory) => return directory.as_ref()?.find(&self.index, self.index_offset, packet, (key,tag),cursor),
            Format::Compact(_) => return compact::find(&self.index, self.index_offset, key, tag),
            Format::Lossless => {
                let address = u64le(self.lookup::<PACKED_ENTRY>(key, tag)?);
                (address >> LENGTH_BITS, (address & LENGTH_MASK) as usize)
            }
            Format::Pcm => {
                let slot = u64::from(u32le(self.lookup::<PCM_ENTRY>(key, tag)?));
                (HEADER + slot * RAW as u64, RAW)
            }
        };
        if pos < HEADER || !(2..=RAW).contains(&size) || pos + size as u64 > self.index_offset {
            return None;
        }
        Some((pos, size))
    }

    #[inline]
    fn decode(&self, bytes: &[u8], pcm: &mut [i16; FRAME]) -> Option<()> {
        match &self.format {
            Format::Compact(tables) | Format::Tracks(tables, _) => compact::decode(bytes, pcm, tables),
            _ => codec::decode(bytes, pcm),
        }
    }
}

pub(super) fn load() {
    PACK.get_or_init(|| match Pack::open() {
        Ok(pack) => pack,
        Err(err) => {
            eprintln!("[Tifa EN] {err}, using original speech");
            None
        }
    });
}

#[inline]
pub(super) fn replace(packet: &[u8], channels: usize, pcm: &mut [f32]) {
    play(packet,channels,pcm,&mut tracks::Cursor::default());
}

#[inline]
pub(super) fn play(packet: &[u8], channels: usize, pcm: &mut [f32], cursor:&mut tracks::Cursor) {
    if packet.len() < 8 || channels == 0 || pcm.len() != FRAME * channels { cursor.clear();return; }
    let Some(Some(pack)) = PACK.get() else { return };
    let Some((pos, size)) = pack.find(packet,cursor) else { return };
    let mut bytes = [0u8; RAW];
    let mut decoded = [0i16; FRAME];
    if pack.file.seek_read(&mut bytes[..size], pos).ok() != Some(size)
        || pack.decode(&bytes[..size], &mut decoded).is_none() {
        return;
    }
    for (frame, sample) in pcm.chunks_exact_mut(channels).zip(decoded) {
        frame.fill(f32::from(sample) * (1.0 / 32768.0));
    }
    if !FIRST.load(Ordering::Relaxed) && !FIRST.swap(true, Ordering::Relaxed) {
        eprintln!("[Tifa EN] first matching speech packet decoded");
    }
}

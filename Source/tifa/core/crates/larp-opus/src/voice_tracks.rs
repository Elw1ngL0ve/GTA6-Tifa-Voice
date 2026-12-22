//! Track identities survive AWC read, seek and APU stream reuse. No audio
//! recognition or speaker inference is performed in the player.
use super::{HEADER, LENGTH_BITS, LENGTH_MASK, RAW, compact, u32le, u64le};
use std::collections::{BTreeMap, HashMap};
use std::io;
use std::sync::{OnceLock, RwLock};

const TRACK: usize = 40;
const FRAME: usize = 28;
pub(crate) const PACKED: &[u8; 8] = b"TIFAID05";
pub(super) const MAGIC: &[u8; 8] = b"TIFAID04";

#[derive(Clone, Copy, PartialEq, Eq, Hash, Default, Debug)]
struct Id {
    archive: u32,
    bank: u64,
    sid: u32,
    ordinal: u32,
}
#[derive(Default)]
pub(crate) struct Cursor {
    active: Option<(Id, usize, u32)>,
}
impl Cursor {
    pub(crate) fn clear(&mut self) {
        self.active = None;
    }
}
#[derive(Clone, Copy)]
struct Location {
    end: usize,
    pack: u32,
    offset: u64,
}
static READS: OnceLock<RwLock<BTreeMap<usize, Location>>> = OnceLock::new();

// Cache virtual file positions only. No game pointer is ever dereferenced.
// The signature is always checked even for a contiguous file mapping.
pub(crate) fn observe(name: &str, offset: u64, bytes: &[u8]) {
    let pack = match name {
        "story000.rpf" => 0,
        "story000_restofworld.rpf" => 1,
        "shared_minigame000.rpf" => 8,
        _ => u32::MAX,
    };
    if bytes.is_empty() {
        return;
    }
    let at = bytes.as_ptr() as usize;
    let end = at.saturating_add(bytes.len());
    if pack == u32::MAX {
        // A reused destination no longer belongs to the previous AWC, even
        // if another archive writes exactly the same short compressed unit.
        let Some(lock) = READS.get() else { return };
        let Ok(map) = lock.read() else { return };
        if map
            .range(..end)
            .next_back()
            .is_none_or(|(_, v)| v.end <= at)
        {
            return;
        }
    }
    let Ok(mut map) = READS.get_or_init(Default::default).write() else {
        return;
    };
    if map.len() >= 8192 {
        map.clear();
    }
    // A small overwrite can split an existing read. Preserve the address
    // of its untouched suffix, including repeated silence and short units
    // that intentionally have no route for a detached buffer.
    let suffix = map.range(..end).next_back().and_then(|(&base, &loc)| {
        if loc.end <= end {
            return None;
        }
        Some(Location {
            offset: loc.offset.checked_add((end - base) as u64)?,
            ..loc
        })
    });
    if let Some((_, old)) = map.range_mut(..at).next_back() {
        old.end = old.end.min(at);
    }
    while let Some((&k, _)) = map.range(at..end).next() {
        map.remove(&k);
    }
    if let Some(tail) = suffix {
        map.insert(end, tail);
    }
    if pack != u32::MAX {
        map.insert(at, Location { end, pack, offset });
    }
}
fn position(packet: &[u8]) -> Option<(u32, u64)> {
    let at = packet.as_ptr() as usize;
    let map = READS.get()?.try_read().ok()?;
    let (start, loc) = map.range(..=at).next_back()?;
    if at.checked_add(packet.len())? > loc.end {
        return None;
    }
    Some((loc.pack, loc.offset.checked_add((at - start) as u64)?))
}
pub(super) struct Index {
    table: HashMap<Id, (usize, usize)>,
    order: Vec<(usize, Id)>,
    direct: Vec<((u32, u64), Id)>,
    mixed: Vec<((u32, u64), usize)>,
    frames: usize,
    routes: usize,
    count: usize,
}
fn invalid() -> io::Error {
    io::Error::new(io::ErrorKind::InvalidData, "bad Tifa track directory")
}
/// Expand the small on-disk directory once. The mixer still receives the
/// exact ID04 layout, with no additional per-packet reads or search steps.
pub(crate) fn unpack(h: &[u8], src: &[u8]) -> io::Result<Vec<u8>> {
    fn take<'a>(s: &mut &'a [u8], n: usize) -> io::Result<&'a [u8]> {
        let (a, b) = s.split_at_checked(n).ok_or_else(invalid)?;
        *s = b;
        Ok(a)
    }
    let (limit, size) = Index::layout(h)?;
    let mut s = src;
    let nf = u64le(&h[16..]) as usize;
    let nr = u64le(&h[24..]) as usize;
    let nt = u64le(&h[32..]) as usize;
    if nf > 12_000_000 || nr > nf || src.len() < nt * TRACK + 15 * nf + compact::DIR + 3 * nr {
        return Err(invalid());
    }
    let tracks = take(&mut s, nt * TRACK)?;
    let mut out = Vec::with_capacity(size);
    out.extend_from_slice(tracks);
    let mut pos = HEADER;
    for tr in tracks.chunks_exact(TRACK) {
        let count = u32le(&tr[24..]) as usize;
        if count == 0 || out.len() + count * FRAME > nt * TRACK + nf * FRAME {
            return Err(invalid());
        }
        let mut delta = 0u32;
        let mut ord = 0u32;
        for _ in 0..count {
            let row = take(&mut s, 15)?;
            let flags = u16::from_le_bytes([row[12], row[13]]);
            let bytes = (flags & 2047) as u64;
            if !(2..=1920).contains(&bytes) || flags & 0x1800 != 0 {
                return Err(invalid());
            }
            delta = if row[14] == 255 {
                u32le(take(&mut s, 4)?)
            } else {
                delta.checked_add(row[14] as u32).ok_or_else(invalid)?
            };
            if flags & 0x2000 != 0 {
                ord = u32le(take(&mut s, 4)?);
            }
            if ord >= 0x7fffffff {
                return Err(invalid());
            }
            let offset = if flags & 0x4000 != 0 {
                let back = u32le(take(&mut s, 4)?) as u64;
                if back < HEADER || back + bytes > pos {
                    return Err(invalid());
                }
                back
            } else {
                let cur = pos;
                pos += bytes;
                cur
            };
            out.extend_from_slice(&row[..12]);
            out.extend_from_slice(&delta.to_le_bytes());
            out.extend_from_slice(&((offset << 11) | bytes).to_le_bytes());
            out.extend_from_slice(&(ord | ((flags as u32 & 0x8000) << 16)).to_le_bytes());
            ord += 1;
        }
    }
    if pos != limit || out.len() != nt * TRACK + nf * FRAME || s.len() != compact::DIR + 3 * nr {
        return Err(invalid());
    }
    out.extend_from_slice(take(&mut s, compact::DIR)?);
    for n in s.chunks_exact(3) {
        let slot = u32::from_le_bytes([n[0], n[1], n[2], 0]);
        if slot as usize >= nf {
            return Err(invalid());
        }
        out.extend_from_slice(&slot.to_le_bytes());
    }
    Ok(out)
}

impl Index {
    pub(super) fn layout(h: &[u8]) -> io::Result<(u64, usize)> {
        let (nf, nr, nt) = (u64le(&h[16..]), u64le(&h[24..]), u64le(&h[32..]));
        let (base, frames, routes) = (u64le(&h[40..]), u64le(&h[48..]), u64le(&h[56..]));
        if nt > 500_000
            || base < HEADER
            || base.checked_add(nt * TRACK as u64) != Some(frames)
            || frames.checked_add(nf * FRAME as u64) != Some(routes)
        {
            return Err(invalid());
        }
        Ok((
            base,
            (routes - base) as usize + compact::DIR + 4 * nr as usize,
        ))
    }
    pub(super) fn open(h: &[u8], buf: &[u8]) -> io::Result<Self> {
        let count = u64le(&h[16..]) as usize;
        let n = u64le(&h[32..]) as usize;
        let frames = n * TRACK;
        let routes = frames + count * FRAME;
        let mut table = HashMap::with_capacity(n);
        let mut order = Vec::with_capacity(n);
        let mut direct = Vec::with_capacity(n);
        let mut mixed = Vec::new();
        let mut end = 0;
        for a in buf[..frames].chunks_exact(TRACK) {
            let id = Id {
                archive: u32le(a),
                bank: u64le(&a[8..]),
                sid: u32le(&a[4..]),
                ordinal: u32le(&a[16..]),
            };
            let start = u32le(&a[20..]) as usize;
            let len = u32le(&a[24..]) as usize;
            if start != end
                || len == 0
                || len > count - end
                || id.sid > 0x1fffffff
                || !matches!(id.archive, 0 | 1 | 8)
                || table.insert(id, (start, len)).is_some()
            {
                return Err(invalid());
            }
            order.push((start, id));
            if u32le(&a[28..]) == 0 {
                direct.push(((id.archive, u64le(&a[32..])), id));
            } else {
                for slot in start..start + len {
                    let delta = u32le(&buf[frames + slot * FRAME + 12..]);
                    let absolute = id.bank.checked_add(delta as u64).ok_or_else(invalid)?;
                    mixed.push(((id.archive, absolute), slot));
                }
            }
            end += len;
        }
        if end != count || u32le(&buf[routes + compact::DIR - 4..]) as u64 != u64le(&h[24..]) {
            return Err(invalid());
        }
        direct.sort_unstable_by_key(|r| r.0);
        mixed.sort_unstable_by_key(|r| r.0);
        Ok(Self {
            table,
            order,
            direct,
            mixed,
            frames,
            routes,
            count,
        })
    }
    #[inline]
    fn row<'a>(&self, buf: &'a [u8], slot: usize) -> Option<&'a [u8]> {
        if slot >= self.count {
            return None;
        }
        let start = self.frames + slot * FRAME;
        buf.get(start..start + FRAME)
    }
    // For the engine's intact file buffer resolve the AWC and actual byte
    // offset first. A suspended/resumed track may begin on any frame.
    fn native(&self, buf: &[u8], packet: &[u8]) -> Option<(Id, usize)> {
        let (archive, pos) = position(packet)?;
        if let Ok(index) = self.mixed.binary_search_by_key(&(archive, pos), |r| r.0) {
            return self.owner(self.mixed[index].1);
        }
        let j = self
            .direct
            .partition_point(|r| r.0 <= (archive, pos))
            .checked_sub(1)?;
        let (_, id) = self.direct[j];
        if id.archive != archive {
            return None;
        }
        let offset = u32::try_from(pos.checked_sub(id.bank)?).ok()?;
        let &(start, n) = self.table.get(&id)?;
        let first = self.frames + start * FRAME;
        let rows = buf.get(first..first + n * FRAME)?.as_chunks::<FRAME>().0;
        let i = rows
            .binary_search_by_key(&offset, |r| u32le(&r[12..]))
            .ok()?;
        Some((id, i))
    }
    // The APU also copies data into separate connection memory, without a
    // bank ID. Use a unique unit or a verified, same-actor repeated take.
    // This table never points to PCM. It resolves a track and relative slot.
    fn detached(&self, buf: &[u8], key: (u64, u32)) -> Option<(Id, usize)> {
        let dir = &buf[self.routes..];
        let at = (key.0 >> 48) as usize * 4;
        let l = u32le(&dir[at..]) as usize;
        let h = u32le(&dir[at + 4..]) as usize;
        let rows = dir[compact::DIR..].as_chunks::<4>().0.get(l..h)?;
        let i = rows
            .binary_search_by_key(&key, |r| {
                self.row(buf, u32le(r) as usize)
                    .map(|v| (u64le(v), u32le(&v[8..])))
                    .unwrap_or_default()
            })
            .ok()?;
        let slot = u32le(&rows[i]) as usize;
        self.owner(slot)
    }
    fn owner(&self, slot: usize) -> Option<(Id, usize)> {
        let j = self.order.partition_point(|r| r.0 <= slot).checked_sub(1)?;
        let (start, id) = self.order[j];
        Some((id, slot - start))
    }
    fn resolve(
        &self,
        buf: &[u8],
        limit: u64,
        key: (u64, u32),
        id: Id,
        relative: usize,
        next: Option<u32>,
        cursor: &mut Cursor,
    ) -> Option<(u64, usize)> {
        let &(first, count) = self.table.get(&id)?;
        if relative >= count {
            return None;
        }
        let fr = self.row(buf, first + relative)?;
        let stamp = u32le(&fr[24..]);
        // If the same compressed bytes occur in any other position the
        // cursor itself cannot prove ownership after a seek or stream swap.
        if next.is_some() && stamp & 0x8000_0000 != 0 {
            return None;
        }
        let seq = stamp & 0x7fff_ffff;
        if next.is_some_and(|expected| expected != seq) || (u64le(fr), u32le(&fr[8..])) != key {
            return None;
        }
        let address = u64le(&fr[16..]);
        let offset = address >> LENGTH_BITS;
        let size = (address & LENGTH_MASK) as usize;
        if offset < HEADER || !(2..=RAW).contains(&size) || offset + size as u64 > limit {
            return None;
        }
        if relative + 1 < count {
            cursor.active = Some((id, relative + 1, seq.wrapping_add(1)))
        }
        Some((offset, size))
    }
    pub(super) fn find(
        &self,
        buf: &[u8],
        limit: u64,
        packet: &[u8],
        key: (u64, u32),
        cursor: &mut Cursor,
    ) -> Option<(u64, usize)> {
        let last = cursor.active.take();
        if let Some((id, i, seq)) = last {
            if let Some(pos) = self.resolve(buf, limit, key, id, i, Some(seq), cursor) {
                return Some(pos);
            }
        }
        if let Some((id, i)) = self.native(buf, packet) {
            if let Some(pos) = self.resolve(buf, limit, key, id, i, None, cursor) {
                return Some(pos);
            }
        }
        let (id, i) = self.detached(buf, key)?;
        // A repeated recording can have slightly different timing at each
        // placement. Only after checking the all-Lucia route, prefer the
        // current take's exact frame. Unknown/shared keys never reach here.
        if let Some((prev, next, ordinal)) = last {
            if let Some(&(first, n)) = self.table.get(&prev) {
                if next < n
                    && self
                        .row(buf, first + next)
                        .is_some_and(|fr| u32le(&fr[24..]) == (ordinal | 0x8000_0000))
                {
                    if let Some(pos) = self.resolve(buf, limit, key, prev, next, None, cursor) {
                        return Some(pos);
                    }
                }
            }
        }
        self.resolve(buf, limit, key, id, i, None, cursor)
    }
}

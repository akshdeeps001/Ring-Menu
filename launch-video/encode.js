// Encodes the film to H.264 + AAC with the browser's own codecs and wraps it in an MP4 (index first, so it streams).
(function () {
  const u8 = (...a) => new Uint8Array(a), u16 = (n) => u8(n >> 8 & 255, n & 255), u32 = (n) => u8(n >>> 24, n >> 16 & 255, n >> 8 & 255, n & 255), str = (s) => new TextEncoder().encode(s), zeros = (n) => new Uint8Array(n);
  const cat = (...p) => { p = p.flat(); const o = new Uint8Array(p.reduce((s, x) => s + x.length, 0)); let i = 0; for (const x of p) { o.set(x, i); i += x.length; } return o; };
  const box = (type, ...p) => { const b = cat(...p); return cat(u32(b.length + 8), str(type), b); }, full = (type, v, f, ...p) => box(type, u8(v, f >> 16, f >> 8 & 255, f & 255), ...p);
  const table = (rows, w = 1) => { const o = new Uint8Array(rows.length * 4 * w), d = new DataView(o.buffer); rows.flat().forEach((n, i) => d.setUint32(i * 4, n)); return o; };
  const matrix = cat([0x10000, 0, 0, 0, 0x10000, 0, 0, 0, 0x40000000].map(u32));
  const desc = (tag, ...p) => { const b = cat(...p); return cat(u8(tag, 0x80, 0x80, 0x80, b.length), b); };

  function mp4(video, audio) {
    const MS = 1000, dur = (t) => Math.round(t.samples.length * t.delta / t.scale * MS), CH = 0.5; // half-second chunks, interleaved
    const tracks = [video, audio].map((t, i) => { const per = Math.max(1, Math.round(CH * t.scale / t.delta)), chunks = []; for (let k = 0; k < t.samples.length; k += per) chunks.push(t.samples.slice(k, k + per)); return { ...t, id: i + 1, chunks }; });
    const order = []; for (let k = 0; k < Math.max(...tracks.map((t) => t.chunks.length)); k++) for (const t of tracks) if (t.chunks[k]) order.push([t, t.chunks[k]]);
    const moov = (base) => {
      let at = base; tracks.forEach((t) => (t.offsets = [])); for (const [t, c] of order) { t.offsets.push(at); for (const s of c) at += s.data.length; }
      const trak = (t) => {
        const stsc = []; t.chunks.forEach((c, i) => { if (!i || c.length !== t.chunks[i - 1].length) stsc.push([i + 1, c.length, 1]); });
        const v = t === tracks[0], keys = t.samples.flatMap((s, i) => s.key ? [i + 1] : []);
        const entry = v ? box('avc1', zeros(6), u16(1), zeros(16), u16(t.w), u16(t.h), u32(0x480000), u32(0x480000), zeros(4), u16(1), zeros(32), u16(24), u16(65535), box('avcC', t.config), box('colr', str('nclx'), u16(1), u16(1), u16(1), u8(0)))
          : box('mp4a', zeros(6), u16(1), zeros(8), u16(2), u16(16), zeros(4), u32(t.scale * 65536 >>> 0), full('esds', 0, 0, desc(3, u16(1), u8(0), desc(4, u8(0x40, 0x15), zeros(3), u32(t.bitrate), u32(t.bitrate), desc(5, t.config)), desc(6, u8(2)))));
        return box('trak', full('tkhd', 0, 3, zeros(8), u32(t.id), zeros(4), u32(dur(t)), zeros(8), u16(0), u16(0), u16(v ? 0 : 256), zeros(2), matrix, u32((t.w || 0) * 65536), u32((t.h || 0) * 65536)),
          box('mdia', full('mdhd', 0, 0, zeros(8), u32(t.scale), u32(t.samples.length * t.delta), u16(0x55c4), u16(0)), full('hdlr', 0, 0, zeros(4), str(v ? 'vide' : 'soun'), zeros(12), str('Ring Menu\0')),
            box('minf', v ? full('vmhd', 0, 1, zeros(8)) : full('smhd', 0, 0, zeros(4)), box('dinf', full('dref', 0, 0, u32(1), full('url ', 0, 1))),
              box('stbl', full('stsd', 0, 0, u32(1), entry), full('stts', 0, 0, u32(1), u32(t.samples.length), u32(t.delta)), v ? full('stss', 0, 0, u32(keys.length), table(keys.map((k) => [k]))) : zeros(0), full('stsc', 0, 0, u32(stsc.length), table(stsc, 3)), full('stsz', 0, 0, u32(0), u32(t.samples.length), table(t.samples.map((s) => [s.data.length]))), full('stco', 0, 0, u32(t.offsets.length), table(t.offsets.map((o) => [o])))))));
      };
      return box('moov', full('mvhd', 0, 0, zeros(8), u32(MS), u32(Math.max(...tracks.map(dur))), u32(0x10000), u16(256), zeros(10), matrix, zeros(24), u32(3)), ...tracks.map(trak));
    };
    const ftyp = box('ftyp', str('isom'), u32(512), str('isomiso2avc1mp41')), size = moov(0).length, data = order.flatMap(([, c]) => c.map((s) => s.data));
    return new Blob([ftyp, moov(ftyp.length + size + 8), u32(data.reduce((n, d) => n + d.length, 8)), str('mdat'), ...data], { type: 'video/mp4' });
  }

  const copy = (chunk) => { const d = new Uint8Array(chunk.byteLength); chunk.copyTo(d); return d; }, bytes = (b) => new Uint8Array(ArrayBuffer.isView(b) ? b.buffer.slice(b.byteOffset, b.byteOffset + b.byteLength) : b);
  // Encodes frames [from, to) of the picture in every size in outs; run in several browsers at once and join, since every part starts on a key frame.
  window.encodePart = async function (cv, draw, from, to, fps, outs) {
    let fail; const all = outs.map((o) => {
      const r = { samples: [], config: null }; let last = -1; const small = o.h === cv.height ? null : new OffscreenCanvas(o.h * 16 / 9, o.h), g = small && small.getContext('2d', { alpha: false }); if (g) g.imageSmoothingQuality = 'high';
      const enc = new VideoEncoder({ error: (e) => (fail = e), output: (c, m) => { if (m.decoderConfig) r.config = bytes(m.decoderConfig.description); if (c.timestamp <= last) fail = new Error('frames out of order'); last = c.timestamp; r.samples.push({ data: copy(c), key: c.type === 'key' }); } });
      enc.configure({ codec: o.codec, width: o.h * 16 / 9, height: o.h, framerate: fps, bitrate: o.bitrate, bitrateMode: 'variable', latencyMode: 'quality', hardwareAcceleration: 'prefer-software', avc: { format: 'avc' } });
      return { r, enc, take: () => { if (g) g.drawImage(cv, 0, 0, small.width, small.height); return small || cv; } };
    });
    for (let i = from; i < to; i++) { draw(i / fps); for (const { enc, take } of all) { const f = new VideoFrame(take(), { timestamp: Math.round(i * 1e6 / fps), duration: Math.round(1e6 / fps) }); enc.encode(f, { keyFrame: (i - from) % (fps * 2) === 0 }); f.close(); } while (all.some((x) => x.enc.encodeQueueSize > 3)) await new Promise((r) => setTimeout(r, 2)); if (fail) throw fail; if (i % 30 === 0) console.log('frame', i); }
    for (const { enc } of all) await enc.flush(); if (fail) throw fail; if (all.some((x) => x.r.samples.length !== to - from)) throw new Error('lost frames'); return all.map((x) => x.r);
  };
  window.encodeSound = async function (buf, bitrate = 192000) {
    const samples = []; let config, fail; const enc = new AudioEncoder({ error: (e) => (fail = e), output: (c, m) => { if (m.decoderConfig) config = bytes(m.decoderConfig.description); samples.push({ data: copy(c), key: true }); } });
    enc.configure({ codec: 'mp4a.40.2', sampleRate: buf.sampleRate, numberOfChannels: 2, bitrate });
    const n = 4800; for (let i = 0; i < buf.length; i += n) { const k = Math.min(n, buf.length - i), d = new Float32Array(k * 2); d.set(buf.getChannelData(0).subarray(i, i + k)); d.set(buf.getChannelData(1).subarray(i, i + k), k); const a = new AudioData({ format: 'f32-planar', sampleRate: buf.sampleRate, numberOfFrames: k, numberOfChannels: 2, timestamp: Math.round(i * 1e6 / buf.sampleRate), data: d }); enc.encode(a); a.close(); }
    await enc.flush(); if (fail) throw fail; return { samples, config, scale: buf.sampleRate, delta: 1024, bitrate };
  };
  // Parts travel through the local server as one file: a JSON index, then the bytes.
  window.pack = (p) => { const head = str(JSON.stringify({ sizes: p.samples.map((s) => s.data.length), keys: p.samples.map((s) => s.key ? 1 : 0), config: [...p.config] })); return new Blob([u32(head.length), head, ...p.samples.map((s) => s.data)]); };
  window.unpack = (buf) => { const b = new Uint8Array(buf), n = new DataView(buf).getUint32(0), h = JSON.parse(new TextDecoder().decode(b.subarray(4, 4 + n))); let at = 4 + n; return { config: new Uint8Array(h.config), samples: h.sizes.map((s, i) => { const data = b.subarray(at, at + s); at += s; return { data, key: !!h.keys[i] }; }) }; };
  window.mp4 = mp4;
})();

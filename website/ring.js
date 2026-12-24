// The ring itself: the same geometry the Windows app draws, shared by this site and the launch video.
(function (root) {
  const TAU = Math.PI * 2, CORNER = 6, GAP = 5, POP = 7;

  // A few shortcuts make a tight ring, many make a wider one.
  const metrics = (n) => n <= 5 ? { ro: 138, ri: 58 } : n <= 8 ? { ro: 150, ri: 62 } : n <= 10 ? { ro: 162, ri: 72 } : { ro: 174, ri: 82 };
  const mid = (i, n) => (i / n) * TAU - TAU / 4;

  // One slice as an SVG path, inset by its corner radius; a round-joined stroke of twice that grows it back.
  function slice(cx, cy, i, n, ro, ri, corner = CORNER, gap = GAP) {
    const m = mid(i, n), sweep = TAU / n, a = ro - corner, b = ri + corner, e = gap / 2 + corner;
    const ao = sweep / 2 - Math.asin(e / a), ai = Math.max(0.001, sweep / 2 - Math.asin(Math.min(1, e / b)));
    const p = (r, t) => (cx + r * Math.cos(t)).toFixed(2) + ' ' + (cy + r * Math.sin(t)).toFixed(2);
    return `M${p(a, m - ao)}A${a} ${a} 0 ${ao * 2 > Math.PI ? 1 : 0} 1 ${p(a, m + ao)}L${p(b, m + ai)}A${b} ${b} 0 ${ai * 2 > Math.PI ? 1 : 0} 0 ${p(b, m - ai)}Z`;
  }

  // Which slice a point is on: -1 is the middle, -2 is nothing.
  function hit(dx, dy, n, anyDistance, m = metrics(n)) {
    const d = Math.hypot(dx, dy);
    if (d < m.ri) return -1;
    if (!n || (!anyDistance && d > m.ro + 8)) return -2;
    const s = TAU / n, a = Math.atan2(dy, dx) + TAU / 4 + s / 2;
    return Math.floor((((a % TAU) + TAU) % TAU) / s) % n;
  }

  // Line icons on a 24 grid.
  const icons = {
    folder: 'M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z',
    download: 'M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 10l5 5 5-5M12 15V3',
    terminal: 'M4 17l6-6-6-6M12 19h8',
    calculator: 'M6 2h12a2 2 0 0 1 2 2v16a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2ZM8 6h8M8 11h.01M12 11h.01M16 11h.01M8 15h.01M12 15h.01M16 15v3M8 18h.01M12 18h.01',
    camera: 'M14.5 4h-5L7 7H4a2 2 0 0 0-2 2v9a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2V9a2 2 0 0 0-2-2h-3ZM15 13a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z',
    play: 'M6 4l14 8-14 8Z',
    note: 'M15 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V7ZM14 2v6h6M8 13h8M8 17h5',
    globe: 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0ZM2 12h20M12 2a15 15 0 0 1 0 20M12 2a15 15 0 0 0 0 20',
    keyboard: 'M4 5h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2ZM6 9h.01M10 9h.01M14 9h.01M18 9h.01M8 12.5h.01M12 12.5h.01M16 12.5h.01M7 16h10',
    text: 'M4 7V4h16v3M9 20h6M12 4v16',
    windows: 'M10 3h9a2 2 0 0 1 2 2v7a2 2 0 0 1-2 2h-9a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2ZM8 10H5a2 2 0 0 0-2 2v7a2 2 0 0 0 2 2h9a2 2 0 0 0 2-2v-5',
    recent: 'M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8M3 3v5h5M12 7v5l4 2',
    ring: 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0ZM16 12a4 4 0 1 1-8 0 4 4 0 0 1 8 0Z',
    layers: 'M12 2 2 7l10 5 10-5ZM2 12l10 5 10-5M2 17l10 5 10-5',
    volume: 'M11 5 6 9H2v6h4l5 4ZM15.5 8.5a5 5 0 0 1 0 7M19 5a10 10 0 0 1 0 14',
    mute: 'M11 5 6 9H2v6h4l5 4ZM22 9l-6 6M16 9l6 6',
    lock: 'M5 11h14a2 2 0 0 1 2 2v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-7a2 2 0 0 1 2-2ZM7 11V7a5 5 0 0 1 10 0v4',
    home: 'M3 10l9-7 9 7v10a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2ZM9 22V12h6v10',
    copy: 'M10 8h10a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H10a2 2 0 0 1-2-2V10a2 2 0 0 1 2-2ZM4 16a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2',
    undo: 'M3 7v6h6M21 17a9 9 0 0 0-15-6.7L3 13',
    move: 'M12 2v20M2 12h20M5 9l-3 3 3 3M9 5l3-3 3 3M15 19l-3 3-3-3M19 9l3 3-3 3',
    line: 'M5 19 19 5M7 19a2 2 0 1 1-4 0 2 2 0 0 1 4 0ZM21 5a2 2 0 1 1-4 0 2 2 0 0 1 4 0Z',
    circle: 'M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0ZM12 12h.01M12 12l6-6',
    trim: 'M9 6a3 3 0 1 1-6 0 3 3 0 0 1 6 0ZM9 18a3 3 0 1 1-6 0 3 3 0 0 1 6 0ZM20 4 8.1 15.9M14.5 14.5 20 20M8.1 8.1 12 12',
    offset: 'M4 20V10a6 6 0 0 1 6-6h10M10 20v-7a3 3 0 0 1 3-3h7',
    extents: 'M8 3H5a2 2 0 0 0-2 2v3M21 8V5a2 2 0 0 0-2-2h-3M3 16v3a2 2 0 0 0 2 2h3M16 21h3a2 2 0 0 0 2-2v-3',
    private: 'M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2ZM3 11l8-8M3 19 19 3M7 21 21 7M15 21l6-6',
    polyline: 'M4 19 9 7l6 8 5-11',
    dimension: 'M3 12h18M7 8l-4 4 4 4M17 8l4 4-4 4M3 4v16M21 4v16',
    plus: 'M12 5v14M5 12h14',
    close: 'M18 6 6 18M6 6l12 12',
    back: 'M19 12H5M12 19l-7-7 7-7',
    next: 'M5 12h14M12 5l7 7-7 7',
    search: 'M19 11a8 8 0 1 1-16 0 8 8 0 0 1 16 0ZM21 21l-4.35-4.35',
    reload: 'M21 12a9 9 0 1 1-2.64-6.36L21 8M21 3v5h-5',
    palette: 'M12 3v18M3 12h18M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z',
    filter: 'M3 4h18l-7 9v5l-4 3v-8Z', pen: 'M4 20h4L20 8l-4-4L4 16Z', save: 'M5 3h11l5 5v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2ZM7 3v5h8V3M7 21v-7h10v7', grid: 'M4 3h16a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1ZM3 9h18M3 15h18M9 3v18M15 3v18',
    down: 'M12 4v16M5 13l7 7 7-7', up: 'M12 21V8M6 14l6-6 6 6M4 3h16', trash: 'M4 7h16M9 7V4h6v3M6 7l1 14h10l1-14M10 11v6M14 11v6', swap: 'M4 8h15M15 4l4 4-4 4M20 16H5M9 12l-4 4 4 4', brace: 'M8 3c-3 0-3 2-3 4s0 4-3 5c3 1 3 3 3 5s0 4 3 4M16 3c3 0 3 2 3 4s0 4 3 5c-3 1-3 3-3 5s0 4-3 4', out: 'M7 17 17 7M9 7h8v8', square: 'M4 4h16v16H4Z', tune: 'M3 8h9M18 8h3M3 16h3M12 16h9M18 8a3 3 0 1 1-6 0 3 3 0 0 1 6 0ZM12 16a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z',
    dot: 'M0 0',
    help: 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0ZM9.1 9a3 3 0 0 1 5.8 1c0 2-3 3-3 3M12 17h.01',
  };

  const rgb = (h) => [1, 3, 5].map((k) => parseInt(h.slice(k, k + 2), 16));
  const mix = (a, b, t) => { const x = rgb(a), y = rgb(b); return '#' + x.map((v, i) => Math.round(v + (y[i] - v) * Math.max(0, Math.min(1, t))).toString(16).padStart(2, '0')).join(''); };
  const inkOn = (h) => { const [r, g, b] = rgb(h).map((v) => Math.pow(v / 255, 2.2)); return 0.2126 * r + 0.7152 * g + 0.0722 * b > 0.3 ? '#17130a' : '#f7f8fa'; };

  const dark = { slice: '#2b2d31', center: '#1e1f22', edge: '#45484e', text: '#f2f3f5', dim: '#a3a7af', accent: '#fcba3c' };
  const light = { slice: '#fbfbfc', center: '#fdfdfe', edge: '#cdd0d6', text: '#1b1d21', dim: '#5d626b', accent: '#fcba3c' };

  function icon(ctx, name, x, y, size, color, weight = 1.8) {
    if (name.startsWith('L:')) { ctx.save(); ctx.fillStyle = color; ctx.font = `600 ${size * (name.length > 4 ? 0.5 : 0.75)}px "Host Grotesk", sans-serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(name.slice(2), x, y); ctx.restore(); return; }
    const p = icons[name]; if (!p) return;
    ctx.save(); ctx.translate(x - size / 2, y - size / 2); ctx.scale(size / 24, size / 24);
    ctx.strokeStyle = color; ctx.lineWidth = weight; ctx.lineCap = ctx.lineJoin = 'round'; ctx.stroke(new Path2D(p)); ctx.restore();
  }

  function wrap(ctx, text, width) {
    const lines = []; let line = '';
    for (const w of text.split(' ')) { const t = line ? line + ' ' + w : w; if (line && ctx.measureText(t).width > width) { lines.push(line); line = w; } else line = t; }
    lines.push(line); return lines;
  }

  /* Draws a ring on a canvas, centred on (x, y).
     items: [{ name, icon, ring, color }], heat: 0..1 per slice, hot: named slice, open: 0..1 entrance,
     title: name of a nested ring, volume: 0..1 or -1, m: { ro, ri } to override the size while it changes. */
  function draw(ctx, o) {
    // A see-through ring is drawn whole on a spare canvas first, so overlapping strokes don't show as seams.
    const fade = ctx.globalAlpha * (o.open === undefined ? 1 : Math.max(0, Math.min(1, o.open * 1.4)));
    if (o.layer && fade < 0.999) {
      if (fade <= 0) return;
      const k = o.layer.getContext('2d'); k.setTransform(1, 0, 0, 1, 0, 0); k.clearRect(0, 0, o.layer.width, o.layer.height); k.setTransform(ctx.getTransform());
      draw(k, Object.assign({}, o, { layer: null, solid: true }));
      ctx.save(); ctx.setTransform(1, 0, 0, 1, 0, 0); ctx.globalAlpha = fade; ctx.drawImage(o.layer, 0, 0); ctx.restore(); return;
    }
    const items = o.items, n = items.length, big = o.label || 1, th = o.theme || dark, heat = o.heat || [], m = o.m || metrics(n), font = o.font || 'sans-serif';
    ctx.save();
    ctx.translate(o.x, o.y);
    const s = (o.scale || 1) * (o.open === undefined ? 1 : 0.82 + 0.18 * o.open);
    ctx.scale(s, s);
    if (o.turn) ctx.rotate(o.turn);
    ctx.globalAlpha = o.solid ? 1 : fade;

    const r = m.ro + 28, g = ctx.createRadialGradient(0, 0, 0, 0, 0, r), k = o.shadow === undefined ? 0.45 : o.shadow;
    g.addColorStop(0, `rgba(0,0,0,${k})`); g.addColorStop((m.ro - 8) / r, `rgba(0,0,0,${k})`); g.addColorStop((m.ro + 9) / r, `rgba(0,0,0,${k / 4})`); g.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = g; ctx.beginPath(); ctx.arc(0, 0, r, 0, TAU); ctx.fill();

    const order = items.map((_, i) => i).sort((a, b) => (heat[a] || 0) - (heat[b] || 0));
    for (const i of order) {
      const it = items[i], h = heat[i] || 0, a = mid(i, n), dx = Math.cos(a), dy = Math.sin(a), push = POP * h, grow = it.grow === undefined ? 1 : it.grow;
      if (grow <= 0.01) continue;
      const rest = it.color ? mix(th.slice, it.color, 0.5) : th.slice, lit = it.color || th.accent;
      const fill = mix(rest, lit, h), ink = mix(it.color ? inkOn(rest) : th.text, inkOn(lit), h), path = new Path2D(slice(0, 0, i, n, m.ro, m.ri));
      ctx.save(); ctx.translate(dx * push, dy * push);
      ctx.globalAlpha *= grow; ctx.lineJoin = 'round';
      ctx.strokeStyle = mix(it.color || th.edge, lit, h); ctx.lineWidth = CORNER * 2 + 2; ctx.stroke(path);
      ctx.strokeStyle = ctx.fillStyle = fill; ctx.lineWidth = CORNER * 2; ctx.stroke(path); ctx.fill(path);
      if (it.ring) { const rr = m.ro - 9, half = 9 / rr; ctx.beginPath(); ctx.arc(0, 0, rr, a - half, a + half); ctx.strokeStyle = ink; ctx.lineWidth = 3; ctx.lineCap = 'round'; ctx.stroke(); }
      const at = (m.ro + m.ri) / 2, x = dx * at, y = dy * at;
      ctx.translate(x, y); if (o.turn) ctx.rotate(-o.turn);
      icon(ctx, it.icon, 0, 0, 27 * (1 + 0.1 * h), ink);
      ctx.restore();
    }

    if (o.turn) ctx.rotate(-o.turn);
    const c = m.ri - 7;
    ctx.beginPath(); ctx.arc(0, 0, c, 0, TAU); ctx.fillStyle = th.center; ctx.fill(); ctx.strokeStyle = th.edge; ctx.lineWidth = 1; ctx.stroke();
    ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    const say = (t, size, color, y, lines = 3) => {
      ctx.font = `500 ${size}px ${font}`; ctx.fillStyle = color;
      const l = wrap(ctx, t, c * 2 - 18).slice(0, lines), lh = size * 1.25;
      l.forEach((x, i) => ctx.fillText(x, 0, y + (i - (l.length - 1) / 2) * lh));
    };
    if (o.volume !== undefined && o.volume >= 0) {
      ctx.lineWidth = 4; ctx.lineCap = 'round'; ctx.strokeStyle = th.edge; ctx.beginPath(); ctx.arc(0, 0, c - 6, 0, TAU); ctx.stroke();
      if (o.volume > 0.005) { ctx.strokeStyle = th.accent; ctx.beginPath(); ctx.arc(0, 0, c - 6, -TAU / 4, -TAU / 4 + TAU * Math.min(1, o.volume)); ctx.stroke(); }
      icon(ctx, o.volume <= 0.005 ? 'mute' : 'volume', 0, -12, 20, th.text); say(Math.round(o.volume * 100) + '%', 14 * big, th.text, 14);
    } else if (o.hot >= 0 && items[o.hot]) say(items[o.hot].name, 14 * big, th.text, 0);
    else if (o.title) { icon(ctx, 'back', 0, -15, 15, th.dim); say(o.title, 13 * big, th.dim, 10, 2); }
    else icon(ctx, 'close', 0, 0, 15, th.dim);
    ctx.restore();
  }

  root.Ring = { TAU, metrics, mid, slice, hit, icons, icon, draw, dark, light, mix, inkOn };
})(typeof window === 'undefined' ? globalThis : window);

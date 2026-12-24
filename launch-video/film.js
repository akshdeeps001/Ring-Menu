// The launch film: a pure function of time, so any frame can be drawn on its own. Cut to 128 bpm; b counts beats.
(function () {
  const { mul, T, S, RX, RY, RZ, point, lin, scale, blend } = M4, TAU = Math.PI * 2, BPM = 128, LENGTH = 36, beat = (t) => t * BPM / 60, time = (b) => b * 60 / BPM;
  const cl = (x) => Math.max(0, Math.min(1, x)), seg = (t, a, b) => cl((t - a) / (b - a)), lerp = (a, b, t) => a + (b - a) * t, l3 = (a, b, t) => a.map((x, i) => lerp(x, b[i], t));
  const out = (x) => 1 - Math.pow(1 - x, 4), expo = (x) => x >= 1 ? 1 : 1 - Math.pow(2, -10 * x), inout = (x) => x < 0.5 ? 8 * x ** 4 : 1 - Math.pow(-2 * x + 2, 4) / 2, soft = (x) => x * x * (3 - 2 * x), inn = (x) => x * x * x, back = (x) => { const c = 1.9; return 1 + (c + 1) * Math.pow(x - 1, 3) + c * Math.pow(x - 1, 2); };
  const hash = (n) => { const x = Math.sin(n * 127.1 + 311.7) * 43758.5453; return x - Math.floor(x); }, hit = (b, at, k = 3) => b < at ? 0 : Math.exp(-(b - at) * k), pulse = (b, k = 4) => Math.exp(-(b - Math.floor(b)) * k);
  const AMBER = lin('#ffb01f'), INK = lin('#eceef1'), DIM = lin('#8d939d'), FAINT = lin('#3c4048'), DARK = lin('#2a2c31'), HUB = lin('#1a1b1f'), BLACK = lin('#0a0b0d'), GLOW = scale(AMBER, 1.5), AINK = lin('#1a1204');
  const HUES = ['#ff4d4f', '#ff7a1a', '#ffb01f', '#8fd14a', '#2fbf71', '#13b5b1', '#22a6f2', '#4c6fff', '#7a5cff', '#b14bf4', '#ef4bb2', '#ff4d7e'].map(lin);
  const icons = {
    filter: 'M3 4h18l-7 9v5l-4 3v-8Z', pen: 'M4 20h4L20 8l-4-4L4 16Z', save: 'M5 3h11l5 5v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2ZM7 3v5h8V3M7 21v-7h10v7', grid: 'M4 3h16a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1ZM3 9h18M3 15h18M9 3v18M15 3v18',
    down: 'M12 4v16M5 13l7 7 7-7', up: 'M12 21V8M6 14l6-6 6 6M4 3h16', trash: 'M4 7h16M9 7V4h6v3M6 7l1 14h10l1-14M10 11v6M14 11v6', swap: 'M4 8h15M15 4l4 4-4 4M20 16H5M9 12l-4 4 4 4', brace: 'M8 3c-3 0-3 2-3 4s0 4-3 5c3 1 3 3 3 5s0 4 3 4M16 3c3 0 3 2 3 4s0 4 3 5c-3 1-3 3-3 5s0 4-3 4', out: 'M7 17 17 7M9 7h8v8', square: 'M4 4h16v16H4Z', tune: 'M3 8h9M18 8h3M3 16h3M12 16h9M18 8a3 3 0 1 1-6 0 3 3 0 0 1 6 0ZM12 16a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z',
  };
  const MAIN = [['Downloads', 'folder'], ['Notes', 'note'], ['Website', 'globe'], ['Work', 'layers'], ['Terminal', 'terminal'], ['Screenshot', 'camera'], ['Open windows', 'windows'], ['Play', 'play']];
  // The app's own ready-made rings: what each slice is, and which one the film picks.
  const APPS = [
    ['Browsers', '#ffb01f', 4, ['plus', 'next', 'close', 'undo', 'search', 'reload', 'private', 'download', 'back', 'home'], 'Find on page'],
    ['Excel', '#1fbf6b', 0, ['L:\u03A3', 'filter', 'plus', 'pen', 'down', 'grid', 'search', 'save', 'undo', 'home'], 'Sum'],
    ['AutoCAD', '#ff4b3e', 2, ['L:L', 'L:PL', 'L:C', 'L:M', 'L:CO', 'L:TR', 'L:O', 'L:DIM', 'extents', 'undo', 'home'], 'Circle'],
    ['VS Code', '#2aa8ff', 3, ['terminal', 'note', 'search', 'L:>_', 'L://', 'brace', 'out', 'play', 'save', 'home'], 'Terminal'],
    ['After Effects', '#a07bff', 4, ['play', 'trim', 'L:[', 'L:]', 'L:F9', 'L:U', 'layers', 'square', 'tune', 'extents', 'undo', 'home'], 'Easy ease'],
    ['Premiere Pro', '#e06bff', 1, ['play', 'trim', 'L:[', 'L:]', 'trash', 'swap', 'L:V', 'L:I', 'L:O', 'up', 'undo', 'home'], 'Cut here'],
  ].map(([name, hue, pick, ic, label]) => ({ name, hue: lin(hue), pick, icons: ic, label }));
  const angle = (i, n) => TAU / 4 - i / n * TAU, dims = (n) => { const m = Ring.metrics(n); return { ro: m.ro / 100, ri: m.ri / 100 }; };
  const volume = (t) => { const b = beat(t); return b < 53 ? 0.12 : Math.min(1, 0.12 + Math.floor(soft(seg(b, 53, 57)) * 22.01) * 0.04); };

  let G, SH;
  // Letters arrive one after another and leave the same way.
  const letters = (b, a, z = 1e9, o = {}) => (i, n) => ({ p: expo(seg(b, a + i * (o.gap === undefined ? 0.055 : o.gap), a + i * (o.gap === undefined ? 0.055 : o.gap) + (o.len || 1.1))), q: inn(seg(b, z + i * 0.03, z + i * 0.03 + 0.55)), ...(o.more ? o.more(i, n) : {}) });
  const word = (s, x, y, size, col, each, o = {}) => G.text(s, mul(G.hud(x, y, o.z), RY(o.ry || 0), RX(o.rx || 0), RZ(o.rz || 0)), { size, col, each, ...o });

  /* A ring in 3D, facing +z. o: icons, m (its matrix), turn (how far m has turned it, so the icons stay upright), heat[], hue or hues[], open 0..1 or a function of the slice, label, lift, dims, hub, alpha */
  function ring(o) {
    const n = o.icons.length, d = o.dims || dims(n), base = dims(n), k = d.ro / base.ro, M = o.m || M4.I(), mesh = SH.slice(n, base.ro, base.ri), at = (d.ro + d.ri) / 2, fade = o.alpha === undefined ? 1 : o.alpha;
    for (let i = 0; i < n; i++) {
      const e = o.open === undefined ? 1 : typeof o.open === 'function' ? o.open(i, n) : o.open; if (e <= 0.001) continue;
      const h = o.heat ? o.heat[i] || 0 : 0, a = angle(i, n), hue = o.hues ? o.hues[i] : o.hue || AMBER, x = o.each ? o.each(i, n) : {}, u = 1 - e, push = 0.09 * h + (x.push || 0);
      const R = mul(M, x.pre || M4.I(), RZ(a + u * (x.spin === undefined ? -1.2 : x.spin)), T(push + u * (x.far === undefined ? 1.6 : x.far), 0, 0.10 * h + (x.z || 0) + u * (x.fall === undefined ? 4 : x.fall)), RY(u * 1.3 + (x.flip || 0)));
      const tint = o.tint ? o.tint[i] : 0, body = blend(blend(DARK, hue, tint * 0.75), hue, h), s = k * (0.4 + 0.6 * Math.min(1, e));
      G.mesh(mesh, mul(R, S(s, s, 1)), { col: body, emit: scale(hue, h * (o.power || 0.42) + tint * 0.10), rough: o.rough === undefined ? 0.3 : o.rough, alpha: fade * Math.min(1, e * 3) });
      G.icon(o.icons[i], mul(R, T(at, 0, 0.135), RZ(-a - (o.turn || 0) - u * (x.spin === undefined ? -1.2 : x.spin)), S(0.26 * (1 + 0.12 * h) * s * (o.big || 1))), blend(o.ink || INK, o.hotInk || AINK, h), fade * cl(e * 2 - 0.8));
    }
    if (o.hub !== false) { const e = o.hubOpen === undefined ? 1 : o.hubOpen; if (e > 0.01) { G.mesh(SH.disc(base.ri - 0.07, 0.2), mul(M, S(k * e, k * e, 1)), { col: o.hubCol || HUB, rough: 0.38, alpha: fade }); if (o.label) G.text(o.label, mul(M, T(0, -0.3 * (o.labelSize || 0.19), 0.115)), { size: Math.min(o.labelSize || 0.19, (d.ri * 1.5) / Math.max(3, G.width(o.label, 600))), col: o.labelCol || INK, weight: 600, hud: false, top: false, alpha: fade * (o.labelA === undefined ? 1 : o.labelA) }); } }
  }
  const pointer = (p, size = 0.42, o = {}) => G.mesh(SH.arrow(), mul(T(...p), RZ(o.rz || 0), RX(o.rx || -0.25), RY(o.ry || 0.25), S(size)), { col: lin('#ffffff'), emit: [0.30, 0.30, 0.32], rough: 0.25, alpha: o.alpha === undefined ? 1 : o.alpha });
  const mouse = (M, press, roll, a = 1) => { G.mesh(SH.mouse(), M, { col: lin('#4a4d55'), rough: 0.26, kind: 1, alpha: a }); const w = mul(M, T(0, 0.27, 0.198 - press * 0.014), RY(Math.PI / 2)); G.mesh(SH.disc(0.066, 0.05, 0.012), w, { col: AMBER, emit: scale(AMBER, 0.35 + press * 1.6), rough: 0.35, alpha: a }); for (let i = 0; i < 10; i++) G.mesh(SH.tile(0.012, 0.012, 0.004, 0.054, 0.002), mul(w, RZ(i / 10 * TAU + roll), T(0.067, 0, 0)), { col: BLACK, rough: 0.6, alpha: a }); };
  const dust = (t, n, box, col, a, o = {}) => { for (let i = 0; i < n; i++) { const p = box(i, hash(i), hash(i + 0.37), hash(i + 0.71), t); if (p) G.dot(p, (o.r || 0.016) * (0.5 + hash(i + 0.9)), col, a * (0.35 + 0.65 * hash(i + 0.13)), { noMirror: true }); } };
  const shockwave = (c, b, at, size, col, M) => { const u = b - at; if (u < 0 || u > 2.2) return; const e = out(seg(u, 0, 2.2)); G.quad(mul(M || T(...c), S(size * e + 0.05)), col, (1 - e) * 1.6, 2, { k: 0.02 + 0.03 * (1 - e) }); G.quad(mul(M || T(...c), S(size * 0.62 * e + 0.05)), col, (1 - e) * 0.7, 2, { k: 0.012 }); };
  const sparks = (c, b, at, n, power, col, o = {}) => { const u = b - at; if (u < 0 || u > 3) return; for (let i = 0; i < n; i++) { const a = hash(i + at) * TAU, z = (hash(i + at + 0.5) - 0.35) * 1.4, v = power * (0.35 + hash(i + at + 0.2)), f = (x) => { const d = v * (1 - Math.exp(-x * 1.9)); return [c[0] + Math.cos(a) * d, c[1] + Math.sin(a) * d - 0.12 * x * x, c[2] + z * d * 0.8]; }, p = f(u), q = f(Math.max(0, u - 0.16)); G.beam(q, p, 0.010 + 0.012 * hash(i), col, (1 - seg(u, 0.6, 1.6 + hash(i))) * 2.2, o); } };

  // ---- 1. Far apart (0 to 16) ----
  const TILES = [[-3.6, 1.5, 0.4, 'folder'], [3.9, -1.5, -1.6, 'globe'], [-3.2, -1.9, -3.4, 'note'], [3.5, 2.0, -5, 'terminal']], EXTRA = Array.from({ length: 34 }, (_, i) => { const a = i * 2.4, r = 5 + hash(i) * 6; return [Math.cos(a) * r, Math.sin(a) * r * 0.62, -2 - hash(i + 0.4) * 15, ['camera', 'play', 'calculator', 'windows', 'keyboard', 'text', 'lock', 'copy', 'layers', 'home', 'search', 'save'][i % 12]]; });
  const STOPS = [[0.5, 0.2, -3, 2], [2, ...TILES[0]], [4, ...TILES[1]], [6, ...TILES[2]], [8, ...TILES[3]]], CORE = [0, 0, 0];
  const chase = (b) => { let i = 0; while (i < STOPS.length - 1 && b > STOPS[i + 1][0]) i++; const a = STOPS[i], c = STOPS[Math.min(i + 1, STOPS.length - 1)], e = inout(seg(b, a[0] + 0.55, c[0])); let p = l3(a.slice(1, 4), c.slice(1, 4), e); p[0] += Math.sin(e * Math.PI) * 0.5; p[1] += Math.sin(e * Math.PI) * 0.7; p[2] += 0.55 + Math.sin(e * Math.PI) * 1.2; return l3(p, [0, 0, 0.4], inout(seg(b, 9, 11.5))); };
  const far = {
    camera: (b) => { const p = chase(b), k = seg(b, 0, 9), e = inout(seg(b, 9, 12)), shake = inn(seg(b, 13, 15.4)) * 0.05; return { eye: l3([p[0] * 0.38 + Math.sin(b * 0.3) * 0.4, p[1] * 0.35 + 0.2, 8.4 - k * 1.2], [Math.sin(b * 60) * shake, Math.cos(b * 71) * shake, 7.6 - 3.4 * inn(seg(b, 12.5, 15.5))], e), at: l3([p[0] * 0.24, p[1] * 0.22, -1.5], CORE, e), roll: Math.sin(b * 0.4) * 0.05 * (1 - e) + inn(seg(b, 12.5, 15.5)) * 0.35, fov: 0.78, lens: 0.055 * (1 - e * 0.6), focus: lerp(Math.max(2, 7.4 - p[2]), 7.6, e) }; },
    world(b, t) {
      const suck = (i) => inn(seg(b, 11.6 + hash(i) * 1.4, 14.2 + hash(i + 0.3) * 1.2)), dead = b > 15.5; G.back(scale(lin('#1d2430'), 0.5 * seg(b, 0, 3) * (dead ? 0 : 1)), scale(lin('#07080b'), dead ? 0 : 1), [0.5, 0.45, 0.8, 0.9], t); G.amb = 0.12 * seg(b, 0.2, 2.5);
      const cur = chase(b); G.light = [{ p: [cur[0], cur[1], cur[2] + 0.4], c: scale(AMBER, 1.6 * seg(b, 1, 2)) }, { p: [0, 0, 0.3], c: scale(AMBER, 9 * inn(seg(b, 12, 15.4)) * (dead ? 0 : 1)) }];
      if (!dead) {
        [...TILES, ...EXTRA].forEach((q, i) => { const e = suck(i), a = out(seg(b, 0.2 + (i % 9) * 0.12, 2.2 + (i % 9) * 0.12)), hot = i < 4 ? hit(b, STOPS[i + 1][0], 0.9) : 0, sw = e * 5, x = q[0] * (1 - e), y = q[1] * (1 - e), c = Math.cos(sw), s = Math.sin(sw), bob = Math.sin(t * 0.8 + i) * 0.08 * (1 - e), P = [x * c - y * s, x * s + y * c + bob, q[2] * (1 - e)]; if (e >= 1) return;
          const M = mul(T(...P), RY(Math.sin(t * 0.5 + i * 1.7) * 0.4 + e * 5), RX(Math.cos(t * 0.43 + i) * 0.3 + e * 4), RZ(Math.sin(i) * 0.15), S((i < 4 ? 0.62 : 0.55) * a * (1 - e * 0.75) * (1 + 0.14 * hit(b, i < 4 ? STOPS[i + 1][0] : 99, 3)))); G.mesh(SH.tile(1.5, 1.5, 0.36, 0.34, 0.08), M, { col: blend(DARK, AMBER, hot), emit: scale(AMBER, hot * 0.9), rough: 0.24 }); G.icon(q[3], mul(M, T(0, 0, 0.18), S(0.52)), blend(INK, AINK, cl(hot * 1.5)), a);
          if (e > 0.02) { const e2 = Math.max(0, e - 0.05), s2 = e2 * 5, x2 = q[0] * (1 - e2), y2 = q[1] * (1 - e2); G.beam([x2 * Math.cos(s2) - y2 * Math.sin(s2), x2 * Math.sin(s2) + y2 * Math.cos(s2), q[2] * (1 - e2)], P, 0.03, AMBER, e * 1.4); }
        });
        TILES.forEach((q, i) => { const a = STOPS[i + 1][0]; if (b > a && b < a + 2) shockwave(null, b, a, 1.5, AMBER, T(q[0], q[1], q[2] + 0.1)); });
        for (let i = 0; i < 26; i++) { const k0 = b - 0.05 - i * 0.045; if (k0 > 0.6 && b < 13) G.beam(chase(k0 - 0.045), chase(k0), 0.028 * (1 - i / 26), AMBER, (1 - i / 26) * 1.1); }
        dust(t, 150, (i, x, y, z) => { const e = inn(seg(b, 12, 15.2)); return [(x - 0.5) * 20 * (1 - e) + Math.sin(t * 0.3 + i) * 0.2, (y - 0.5) * 11 * (1 - e) + ((t * 0.12 * (1 + z)) % 1) * 0.5, (4 - z * 16) * (1 - e)]; }, blend(INK, AMBER, 0.4), 0.42 * seg(b, 0.3, 2)); pointer(cur, 0.62 * (1 - 0.2 * seg(b, 11, 15)), { alpha: seg(b, 0.6, 1.1) });
        G.dot(CORE, 0.2 + 1.5 * inn(seg(b, 12, 15.4)), GLOW, 1.4 * inn(seg(b, 11.8, 15.3)));
      } else { const k = 1 - soft(seg(b, 15.5, 15.98)); G.dot(CORE, 0.05 + 0.3 * k, GLOW, 1.4); }
      word('Everything you open', 960, 500, 150, INK, letters(b, 1, 6.6), {}); word('is somewhere else.', 960, 660, 150, INK, letters(b, 3, 6.8)); word('Bring it all', 960, 470, 190, INK, letters(b, 9, 13)); word('to your pointer.', 960, 660, 190, AMBER, letters(b, 10, 13.2));
    },
    look: (b) => ({ fade: b > 15.5 ? 1 : 1, ca: 0.004 + 0.016 * inn(seg(b, 12.5, 15.5)) * (b < 15.5 ? 1 : 0), expo: seg(b, 0, 1.2) * (1 + 0.5 * inn(seg(b, 13, 15.5)) * (b < 15.5 ? 1 : 0)) }),
  };

  // ---- 2. Hold, point, let go (16 to 26) ----
  const C2 = [1.75, 0, 0], tilt2 = (b) => mul(T(...C2), RY(-0.42 + 0.10 * Math.sin((b - 16) * 0.35) + 0.22 * hit(b, 16, 0.9)), RX(-0.22 + 0.05 * Math.sin(b * 0.5)));
  const PICKS = [[18.75, 1], [20, 3], [21, 5], [22, 0]], where = (b) => { if (b < 18.75) return [0, angle(1, 8)]; let i = 0; while (i < PICKS.length - 1 && b >= PICKS[i + 1][0]) i++; const [a, s] = PICKS[i], prev = i ? angle(PICKS[i - 1][1], 8) : angle(1, 8); let to = angle(s, 8); while (to > prev + 1e-6) to -= TAU; const e = expo(seg(b, a, a + 0.75)); return [i ? 1.12 : 1.12 * e, lerp(prev, to, e)]; };
  const heat2 = (b) => Array.from({ length: 8 }, (_, i) => { let h = 0; for (let k = 0; k < 6; k++) { const [r, a] = where(b - k * 0.045); if (r > 0.6 && Math.floor((((TAU / 4 - a + TAU / 16) % TAU) + TAU) % TAU / (TAU / 8)) === i) h += 1 / 6; } return h; });
  const hold = {
    camera: (b) => { const u = b - 16, k = hit(b, 16, 1.1), fly = soft(seg(b, 23.3, 25.9)), P = point(tilt2(b), [0, 1.06, 0.4 + 3.3 * inn(seg(b, 23, 25.9))]), sh = 0.10 * hit(b, 16, 2.2) + 0.05 * hit(b, 23, 3); return { eye: [lerp(-0.5 + u * 0.05, P[0] - 0.1, fly) + Math.sin(b * 41) * sh, lerp(0.35 + 0.1 * Math.sin(u * 0.4), P[1] + 0.05, fly) + Math.cos(b * 53) * sh, lerp(7.1 - u * 0.05 + 2.4 * k, P[2] + 1.25, fly)], at: l3([0.35, 0, 0], P, fly), roll: -0.35 * k + 0.05 * Math.sin(u * 0.4), fov: 0.72 + 0.28 * k, lens: 0.035, focus: lerp(7.0 + 2.2 * k, 1.2, fly) }; },
    world(b, t) {
      const M = tilt2(b), h = heat2(b), [r, a] = where(b), go = inn(seg(b, 23, 25.9)), tip = point(M, [Math.cos(a) * r + 0.10 * r, Math.sin(a) * r - 0.10 * r, 0.34]), gone = seg(b, 24.2, 25);
      G.back(blend(scale(AMBER, 0.42), scale(lin('#222936'), 0.62), seg(b, 16, 18.5)), lin('#06070a'), [0.67, 0.5, 0.62 + 0.4 * hit(b, 16, 1), 0.7], t);
      G.light = [{ p: point(M, [Math.cos(a) * 1.05, Math.sin(a) * 1.05, 0.75]), c: scale(AMBER, r > 0.5 ? 1.3 : 0.4) }, { p: [C2[0], 0, 1.6], c: scale(AMBER, 16 * hit(b, 16, 1.6)) }];
      ring({ icons: MAIN.map((x) => x[1]), m: M, heat: h.map((x, i) => i ? x * (1 - gone) : Math.max(x, seg(b, 22, 22.2))), open: (i) => out(seg(b, 15.92 + 0.05 * i, 16.75 + 0.05 * i)), hubOpen: back(seg(b, 16, 16.8)), label: b > 18.8 && b < 23 ? MAIN[PICKS.filter((p) => b >= p[0] + 0.12).slice(-1)[0]?.[1] ?? 1][0] : '',
        each: (i) => ({ fall: 5, far: 2.4, spin: -1.6, z: i ? -2.2 * out(seg(b, 23 + i * 0.03, 25)) : 3.3 * go, push: i ? 0.9 * out(seg(b, 23 + i * 0.03, 25)) : 0, flip: i ? 0.9 * seg(b, 23, 25) : 0 }) });
      const W = (k) => mul(M, T(0, 0, k)); shockwave(null, b, 16, 6, AMBER, W(0)); shockwave(null, b, 16.25, 4, INK, W(-0.2)); sparks(C2, b, 16, 110, 6, GLOW); PICKS.forEach(([at, i]) => { if (b > at + 0.1 && b < at + 1.6) shockwave(null, b, at + 0.12, 0.62, AMBER, mul(M, T(Math.cos(angle(i, 8)) * 1.06, Math.sin(angle(i, 8)) * 1.06, 0.3))); });
      if (b >= 23) { const p = point(M, [0, 1.06, 0.4 + 3.3 * go]); shockwave(null, b, 23, 4, AMBER, W(0.1)); sparks(p, b, 23, 60, 4, GLOW); }
      dust(t, 90, (i, x, y, z) => [(x - 0.4) * 13, (y - 0.5) * 8 + Math.sin(t * 0.5 + i) * 0.2, 3 - z * 9], INK, 0.32); if (b < 24) pointer(tip, 0.5, { alpha: 1 - seg(b, 23.3, 23.9) });
      const press = seg(b, 15.95, 16.05) * (1 - seg(b, 22.95, 23.05)), mo = 1 - inn(seg(b, 23.8, 24.8)); mouse(mul(T(-2.35, -1.62 - 1.6 * (1 - back(seg(b, 16.2, 17.2))) - 2 * (1 - mo), 0.6), RY(0.38), RX(-0.62), RZ(-0.12), S(1.12)), press, 0);
      const L = [['Hold.', 16.1, 18.75], ['Point.', 18.75, 23], ['Let go.', 23, 27]]; L.forEach(([s, at, e], i) => { const on = b < at ? 0 : 1 - seg(b, e, e + 0.3); word(s, 130, 265 + i * 185, 205, blend(FAINT, i === 2 ? AMBER : INK, on), letters(b, at, 24 + i * 0.1), { align: 'left', ry: 0.16 }); });
      const f = inn(seg(b, 24.9, 25.95)); if (f > 0) G.quad(mul(G.hud(960, 540), S(1100, 700, 1)), scale(AMBER, 0.92), f, 4, { hud: true, top: true, k: 0.001 });
    },
    look: (b) => ({ bloom: 0.17 + 0.32 * hit(b, 16, 1.6), ca: 0.004 + 0.03 * hit(b, 16, 1.8) + 0.012 * hit(b, 23, 2.5), expo: 1 + 0.7 * hit(b, 16, 3), glitch: 0.5 * hit(b, 16, 5) }),
    shock: (b) => [[...G.screen(C2), 0.05 + (b - 16) * 0.42, 0.055 * hit(b, 16, 1.3)], [...G.screen(C2), (b - 23) * 0.4, b < 23 ? 0 : 0.035 * hit(b, 23, 1.6)]],
  };

  // ---- 3. What it opens, one per beat, on amber (26 to 32) ----
  const WHAT = [['Apps', 'windows'], ['Folders', 'folder'], ['Websites', 'globe'], ['Shortcuts', 'keyboard'], ['Your words', 'text'], ['All at once', 'layers']];
  const anything = {
    camera: (b) => { const i = Math.min(5, Math.floor(b - 26 + 1e-6)), u = b - 26 - i, s = i % 2 ? 1 : -1; return { eye: [s * (1.0 - u * 0.35), -0.5 + (i % 3) * 0.45, 5.2 + 1.3 * Math.exp(-u * 9)], at: [0, -0.1, 0], roll: s * 0.06 * Math.exp(-u * 3), fov: 0.72, lens: 0.03 }; },
    world(b, t) {
      const i = Math.min(5, Math.floor(b - 26 + 1e-6)), u = b - 26 - i, e = expo(cl(u / 0.55)), s = i % 2 ? 1 : -1; G.back(scale(lin('#ffc04a'), 0.98), scale(lin('#f08a00'), 0.92), [0.5, 0.6, 0.85, 0.25], t); G.amb = 0.5; G.light = [{ p: [s * 2, -1.5, 2], c: scale(AMBER, 2.2) }];
      for (let k = 0; k < 3; k++) { const r = (1.2 + k * 1.5 + (b - 26) * 0.9) % 5.4; G.quad(mul(T(0, 0.35, -2.5), S(r * 1.5)), lin('#ffe2a6'), 0.35 * (1 - r / 5.4), 2, { k: 0.03 }); }
      if (i === 5) { for (let k = 4; k >= 0; k--) { const x = (k - 2) * 1.05 * e; tileAt([x, 0.62 - Math.abs(k - 2) * 0.1, 0.4 - Math.abs(k - 2) * 0.5], -(k - 2) * 0.22, 0.62, WHAT[k][1], e, u); } } else tileAt([0, 0.62, 0.2], s * (0.42 + (1 - e) * 2.6) - u * s * 0.25, 1.12, WHAT[i][1], e, u);
      word(WHAT[i][0], 960, 905, 300, AINK, (k) => ({ p: expo(seg(u, k * 0.018, 0.35 + k * 0.018)), q: b > 31.6 ? seg(b, 31.6, 32) : 0 }));
      sparks([0, 0.6, 0.3], b, 26 + i, 26, 4.5, lin('#fff3d6')); const w = 1 - expo(seg(b, 26, 26.6)); if (w > 0) G.quad(mul(G.hud(960, 540), S(1100, 700, 1)), scale(AMBER, 0.92), w, 4, { hud: true, top: true, k: 0.001 });
      const d = inn(seg(b, 31.45, 32)); if (d > 0) G.quad(mul(G.hud(960, 540), S(1100, 700, 1)), [0.002, 0.002, 0.003], d, 4, { hud: true, top: true, k: 0.001 });
    },
    look: (b) => ({ bloom: 0.05, ca: 0.003 + 0.02 * pulse(b, 7), vig: 0.35, glitch: 0.35 * pulse(b, 14), sat: 1.02 }),
  };
  function tileAt(p, ry, size, ic, e, u) { const M = mul(T(...p), RY(ry), RX(0.12 + (1 - e) * 1.2), S(size * (0.55 + 0.45 * back(cl(u / 0.5))))); G.mesh(SH.tile(1.7, 1.7, 0.42, 0.4, 0.09), M, { col: lin('#1c1d21'), rough: 0.2, amb: 0.25 }); G.icon(ic, mul(M, T(0, 0, 0.215), S(0.66)), GLOW, 1); }

  // ---- 4. Rings inside rings: flying through them (32 to 40) ----
  const GAP = 5, zAt = (b) => { const u = b - 32; return 6.5 - GAP * (u + 0.16 * Math.sin(u * TAU) / TAU * -1) * (b < 39 ? 1 : 1); }, deep = (b) => b < 38.5 ? zAt(b) : lerp(zAt(38.5), -37.6 + 6.2, out(seg(b, 38.5, 40.2)));
  const tunnel = {
    camera: (b) => { const z = deep(b), end = seg(b, 38, 39.6), w = 1 - end; return { eye: [Math.sin(b * 0.9) * 0.34 * w, Math.cos(b * 0.75) * 0.24 * w, z], at: [Math.sin(b * 0.9 + 0.7) * 0.3 * w, Math.cos(b * 0.75 + 0.7) * 0.2 * w, z - 6], roll: (b - 32) * 0.16 * w + 0.12 * Math.sin(b), fov: lerp(1.15, 0.72, soft(end)), lens: 0.02, focus: 6 }; },
    world(b, t) {
      const z = deep(b), end = -37.6; G.back(scale(lin('#2a2140'), 0.5), lin('#050609'), [0.5, 0.5, 0.5, 0.6], t); G.light = [{ p: [0, 0, z - 3], c: scale(AMBER, 2.4) }, { p: [0, 0, z - 9], c: scale(HUES[Math.floor(b) % 12], 3) }];
      for (let i = 11; i >= 0; i--) { const rz = 1.6 - GAP * i - (i === 0 ? 0 : 0), last = i === 11, Z = last ? end : rz, near = z - Z; if (near < -0.3 || near > 44 || (!last && Z < end + 3)) continue; const n = [8, 10, 6, 12, 9][i % 5], hue = last ? AMBER : HUES[(i * 5 + 2) % 12], beatHot = Math.floor(b * 4 + i * 3) % n, ic = last ? MAIN.map((x) => x[1]) : Array.from({ length: n }, (_, k) => [...MAIN.map((x) => x[1]), 'search', 'copy', 'home', 'save'][(k + i * 3) % 12]), N = ic.length, m = last ? 0.9 : 1.5, turn = last ? (1 - out(seg(b, 37, 40))) * 3 : (i % 2 ? 1 : -1) * ((b - 32) * 0.35 + i);
        ring({ icons: ic, m: mul(T(0, 0, Z), RZ(turn)), turn, hue, hub: last, hubOpen: 1, heat: Array.from({ length: N }, (_, k) => last ? 0 : k === beatHot ? 1 : (k + Math.floor(N / 2)) % N === beatHot ? 0.8 : 0), dims: last ? undefined : { ro: 1.74 * m, ri: 0.98 * m }, alpha: seg(b, 32, 32.4), big: last ? 1 : 1.05, power: 0.55 }); }
      const sp = 1 - seg(b, 38.4, 39.6); for (let i = 0; i < 130; i++) { const a = hash(i) * TAU, r = 3.1 + hash(i + 0.3) * 3.5, q = z - ((hash(i + 0.6) * 40 + 0) % 40) - 0, L = 40, wz = ((hash(i + 0.6) * L - z) % L + L) % L, p = z - wz; G.beam([Math.cos(a) * r, Math.sin(a) * r, p], [Math.cos(a) * r, Math.sin(a) * r, p - 1.8 * sp - 0.05], 0.014, i % 3 ? INK : AMBER, 0.7 * sp * seg(b, 32, 33)); }
      if (b > 38.9) { sparks([0, 0, end], b, 39, 40, 5, GLOW); shockwave(null, b, 39, 4.5, AMBER, T(0, 0, end + 0.1)); }
      G.quad(mul(G.hud(960, 1010), S(1300, 330, 1)), [0, 0, 0], 0.86 * seg(b, 32.2, 33) * (1 - seg(b, 38.6, 39.4)), 4, { hud: true, top: true, k: 0.9 }); word('Rings inside rings.', 960, 960, 170, INK, letters(b, 32.4, 38.4));
    },
    look: (b) => ({ bloom: 0.2, ca: 0.003 + 0.010 * pulse(b, 4) * (b < 39 ? 1 : 0.3), vig: 1, expo: 1 + 0.15 * pulse(b, 5) }), shock: (b) => [[0.5, 0.5, (b - 39) * 0.5, b < 39 ? 0 : 0.03 * hit(b, 39, 1.8)]],
  };

  // ---- 5. A ring for each app (40 to 52) ----
  const C5 = [1.55, -0.02, 0], apps = {
    camera: (b) => { const k = hit(b, 40 + 2 * Math.floor((b - 40) / 2 + 1e-6), 2.6), u = b - 40; return { eye: [-0.2 + Math.sin(u * 0.32) * 0.5, 0.5 + Math.cos(u * 0.4) * 0.22, 6.6 + 0.7 * k + 0], at: [0.55, 0.02, 0], roll: 0.03 * Math.sin(u * 0.5) + 0.05 * k * (Math.floor(u / 2) % 2 ? 1 : -1), fov: 0.72, lens: 0.035 }; },
    world(b, t) {
      const i = Math.min(5, Math.floor((b - 40) / 2 + 1e-6)), u = b - 40 - i * 2, A = APPS[i], prev = APPS[Math.max(0, i - 1)], hue = blend(prev.hue, A.hue, soft(seg(u, 0, 0.4))), pull = inn(seg(b, 51.4, 52)); G.back(scale(hue, 0.20), lin('#06070a'), [0.70, 0.5, 0.62, 0.7], t);
      const draw = (X, w, flip, show) => { const n = X.icons.length, on = w ? 0 : expo(seg(u, 0.62, 1.05)), a = angle(X.pick, n), M = mul(T(...C5), RY(-0.38 + 0.08 * Math.sin(b * 0.6)), RX(-0.2 + 0.06 * Math.cos(b * 0.5)), RZ(w ? 0 : (1 - expo(seg(u, 0, 1.2))) * -1.1)); ring({ icons: X.icons, m: M, hue: X.hue, heat: X.icons.map((_, k) => k === X.pick ? on : 0), open: show, hub: !w, hubOpen: 1, label: w || on < 0.5 ? '' : X.label, each: (k) => ({ fall: w ? -3 : 2.4, far: w ? 2.2 : 0.9, spin: w ? 1 : -1.1, pre: M4.I() }) });
        if (!w) { G.light = [{ p: point(M, [Math.cos(a) * 1.15, Math.sin(a) * 1.15, 0.8]), c: scale(X.hue, 1.3 * on + 0.3) }, { p: [C5[0], 0, 1.5], c: scale(X.hue, 7 * hit(u, 0, 3)) }]; const P = expo(seg(u, 0.4, 0.95)); pointer(point(M, [Math.cos(a) * 1.2 * P + 0.13 * P, Math.sin(a) * 1.2 * P - 0.11 * P, 0.36]), 0.48, { alpha: seg(u, 0.25, 0.45) }); if (u > 0.7) shockwave(null, u, 0.72, 0.7, X.hue, mul(M, T(Math.cos(a) * 1.15, Math.sin(a) * 1.15, 0.3))); shockwave(null, u, 0, 3.2, X.hue, mul(M, T(0, 0, -0.2))); } };
      if (i > 0 && u < 0.6) draw(prev, true, 0, (k) => 1 - out(seg(u, k * 0.015, 0.5))); draw(A, false, 0, (k, n) => (1 - pull) * out(seg(u, 0.02 + k * 0.03, 0.62 + k * 0.03))); sparks(C5, u, 0, 34, 4.5, scale(A.hue, 1.6));
      dust(t, 80, (k, x, y, z) => [(x - 0.4) * 13, (y - 0.5) * 8 + Math.sin(t * 0.5 + k) * 0.2, 3 - z * 9], blend(INK, hue, 0.6), 0.4);
      word('Every app gets', 130, 270, 112, INK, letters(b, 40.1, 51.2, { gap: 0.03 }), { align: 'left', ry: 0.14 }); word('its own ring.', 130, 395, 112, INK, letters(b, 40.5, 51.3, { gap: 0.03 }), { align: 'left', ry: 0.14 });
      APPS.forEach((X, k) => { const a = 40 + 2 * k, z = k === 5 ? 51.3 : a + 1.5; if (b < a || b > z + 0.8) return; const size = Math.min(200, 640 / G.width(X.name)); word(X.name, 130, 760, size, scale(X.hue, 1.15), letters(b, a + 0.04, z, { gap: 0.025, len: 0.7 }), { align: 'left', ry: 0.14 }); });
      for (let k = 0; k < 6; k++) { const w = k === i ? 1 : 0, y = 0; G.quad(mul(G.hud(160 + k * 62, 870 + y), S(k === i ? 26 : 22, 3.4, 1)), k === i ? A.hue : FAINT, (k < i ? 1 : 0.9) * seg(b, 40.5, 41) * (1 - pull), 4, { hud: true, top: true, k: 0.2 }); }
      word('28 ready-made rings', 130, 940, 46, DIM, letters(b, 41, 51.2, { gap: 0.015 }), { align: 'left', ry: 0.14, weight: 600 });
    },
    look: (b) => { const k = hit(b, 40 + 2 * Math.min(5, Math.floor((b - 40) / 2 + 1e-6)), 3.4); return { bloom: 0.17 + 0.12 * k, ca: 0.003 + 0.011 * k, glitch: 0.45 * hit(b, 40 + 2 * Math.min(5, Math.floor((b - 40) / 2 + 1e-6)), 9) }; },
  };

  // ---- 6. The wheel is the volume (52 to 58). The soundtrack follows this dial. ----
  const loud = {
    camera: (b) => { const u = b - 52, v = volume(time(b)); return { eye: [Math.sin(u * 0.28) * 1.4, -4.6 + u * 0.12, 5.6 + 0.8 * hit(b, 52, 1.5) - 0.16 * v * pulse(b)], at: [0, 0.32, 0.2], roll: 0.02 * Math.sin(b * 2), fov: 0.72, lens: 0.04, focus: 7 }; },
    world(b, t) {
      const v = volume(t), p = pulse(b, 3.5), leave = inn(seg(b, 57.3, 58)); G.back(scale(blend(lin('#222936'), scale(AMBER, 0.7), v * 0.5), 0.6 + 0.35 * v * p), lin('#06070a'), [0.5, 0.5, 0.7, 0.6], t); G.light = [{ p: [0, 0, 1.4], c: scale(AMBER, 0.8 + 2.6 * v * p) }, { p: [0, -2.4, 0.8], c: scale(AMBER, 2.2 * v) }];
      const N = 72; for (let i = 0; i < N; i++) { const a = angle(i, N), f = Math.abs(((i / N * 2) % 1) - 0.5) * 2, on = i / N < v ? 1 : 0, w = 0.5 + 0.5 * Math.sin(b * TAU * (0.5 + f) + i * 1.7) * Math.cos(b * 3.1 + i * 0.9), h = 0.06 + (0.15 + 1.25 * w * (0.35 + 0.65 * p)) * (0.10 + 0.9 * v) * (on ? 1 : 0.22), R = 1.98, e = back(seg(b, 52 + i * 0.008, 52.7 + i * 0.008)) * (1 - leave); if (e <= 0) continue; G.mesh(SH.tile(0.26, 0.075, 0.03, 1, 0.012), mul(RZ(a), T(R, 0, h / 2 - 0.1), S(e, e, h)), { col: on ? AMBER : DARK, emit: scale(AMBER, on ? 0.25 + 0.3 * p * v : 0), rough: 0.3 }); }
      ring({ icons: MAIN.map((x) => x[1]), m: S(0.98 + 0.03 * v * p), hubOpen: 1.12, open: (i) => out(seg(b, 51.95 + i * 0.03, 52.7)) * (1 - leave), label: Math.round(v * 100) + '%', labelCol: GLOW, labelSize: 0.36, tint: Array(8).fill(v * 0.25 * p) });
      for (let k = 0; k < 4; k++) { const r = ((b * 0.5 + k / 4) % 1); G.quad(mul(T(0, 0, -0.15), S(2 + r * 6 * (0.3 + v))), AMBER, (1 - r) * 0.55 * v * seg(b, 53, 54) * (1 - leave), 2, { k: 0.012 }); }
      mouse(mul(T(2.55, -1.45, 0.9 + (1 - back(seg(b, 52.2, 53))) * 4), RX(0.42), RY(0.12), RZ(0.32), S(1.45 * (1 - leave))), 0.5, -v * 22);
      word('Scroll for volume.', 960, 170, 140, INK, letters(b, 52.2, 57.1)); dust(t, 70, (i, x, y, z) => [(x - 0.5) * 12, (y - 0.5) * 9, 2.5 * z + v * p * 0.3 * hash(i + 0.5)], AMBER, 0.5);
    },
    look: (b, t) => { const v = volume(t); return { bloom: 0.12 + 0.11 * v * pulse(b), ca: 0.003 + 0.014 * v * pulse(b), expo: 1 + 0.18 * v * pulse(b) }; }, shock: (b, t) => { const v = volume(t); return [[0.5, 0.5, (b % 1) * 0.75, 0.016 * v * v * (1 - b % 1)]]; },
  };

  // ---- 7. Make it yours: it grows, takes colour, works in light (58 to 66) ----
  const GROW = ['folder', 'globe', 'note', 'terminal', 'camera', 'play', 'calculator', 'windows', 'recent', 'keyboard', 'text', 'lock'];
  const yours = {
    camera: (b) => { const u = b - 58, s = inout(seg(b, 61.6, 64)); return { eye: [Math.sin(u * 0.3 + s * 0.5) * 1.8, 0.7 - s * 0.9, 7.2 - 0.25 * pulse(b, 3) * (b > 59.9 && b < 64 ? 1 : 0)], at: [0, 0.18, 0], roll: -0.05 + s * 0.10, fov: 0.72, lens: 0.03 }; },
    world(b, t) {
      const L = inout(seg(b, 63, 64)), n = Math.min(12, 3 + Math.max(0, Math.floor((b - 58.25) / 0.1875 + 1e-6))), at = 58.25 + (n - 3) * 0.1875, e = n > 3 ? back(seg(b, at, at + 0.35)) : 1, m = dims(n), was = dims(Math.max(3, n - 1)), leave = inn(seg(b, 65.2, 66)), col = (i) => soft(seg(b, 60 + i * 0.125, 60.4 + i * 0.125));
      G.back(blend(scale(lin('#262b38'), 0.6), lin('#ffffff'), L), blend(lin('#06070a'), lin('#d9dde4'), L), [0.5, 0.48, 0.75 + L * 0.3, 0.5 * (1 - L)], t); G.amb = lerp(0.16, 0.72, L); G.light = [{ p: [0, 0, 1.6], c: scale(HUES[Math.floor(b * 2) % 12], (1 - L) * 2.4 * seg(b, 60, 61)) }];
      const ic = GROW.slice(0, n), k = Math.min(1, e), turn = inout(seg(b, 61.8, 63.6)) * TAU / 6 - leave * 2; ring({ icons: ic, m: mul(T(0, -0.05, 0), RY(Math.sin(b * 0.5) * 0.25), RX(-0.12), RZ(turn)), turn, dims: { ro: lerp(was.ro, m.ro, k) * (1.0 + 0.02 * pulse(b, 4)), ri: lerp(was.ri, m.ri, k) }, hues: HUES, tint: ic.map((_, i) => col(i)), heat: ic.map((_, i) => Math.max(b < 60 && i === n - 1 && n > 3 ? hit(b, at, 5) : 0, col(i) > 0 ? hit(b, 60.2 + i * 0.125, 2.4) : 0)), hotInk: AINK, open: (i) => i === n - 1 && n > 3 ? cl(e) * (1 - leave) : out(seg(b, 57.95 + i * 0.06, 58.55 + i * 0.06)) * (1 - leave), each: () => ({ fall: 2.2, far: 0.8, spin: -0.5 }), label: '', hubCol: blend(HUB, lin('#f4f5f8'), L), rough: 0.28 });
      if (L > 0.02) shockwave(null, b, 63.3, 5, scale(AMBER, 0.6), T(0, 0, -0.6)); if (b < 63) dust(t, 80, (i, x, y, z) => [(x - 0.5) * 13, (y - 0.5) * 8 + Math.sin(t * 0.5 + i) * 0.2, 3 - z * 9], INK, 0.35 * (1 - L));
      word('Make it yours.', 960, 190, 165, blend(INK, lin('#15171b'), L), (i) => ({ ...letters(b, 58.2, 65)(i), col: b > 60 ? blend(blend(INK, HUES[i % 12], hit(b, 60.2 + i * 0.12, 0.9)), lin('#15171b'), L) : undefined }));
      const d = inn(seg(b, 65.4, 66)); if (d > 0) G.quad(mul(G.hud(960, 540), S(1100, 700, 1)), [0.002, 0.002, 0.003], d, 4, { hud: true, top: true, k: 0.001 });
    },
    look: (b) => { const L = inout(seg(b, 63, 64)); return { bloom: lerp(0.18, 0.03, L), vig: lerp(0.75, 0.2, L), ca: 0.004 + 0.012 * (b > 60 && b < 63 ? pulse(b * 2, 4) : 0) }; },
  };

  // ---- 8. The name (66 to the end) ----
  const FLOOR = -1.66, name = {
    camera: (b) => { const e = out(seg(b, 66, 71)), u = b - 66, sh = 0.07 * hit(b, 68, 2.4); return { eye: [lerp(-3.4, 0, e) + Math.sin(b * 47) * sh, lerp(0.2, 0.28, e) + Math.cos(b * 59) * sh, lerp(5.2, 8.6, e) - u * 0.05], at: [0, lerp(0.7, -0.12, e), 0], roll: lerp(-0.22, 0, e), fov: 0.72, lens: 0.03, focus: lerp(5.4, 8.5, e) }; },
    mirror: () => [FLOOR, 0.30, 1.9],
    world(b, t) {
      G.back(scale(blend(lin('#2a2f3b'), AMBER, 0.14 + 0.5 * hit(b, 68, 0.9)), 0.62 * seg(b, 66, 68)), lin('#040507'), [0.5, 0.64, 0.55, 0.6], t); const c = [0, 1.02, 0], a = angle(1, 8), lit = b < 70 ? 0 : 0.6 + 0.4 * out(seg(b, 70, 70.4)), M = mul(T(...c), RY((1 - out(seg(b, 66.4, 70))) * 2.4 + 0.16 * Math.sin(b * 0.5)), RX(-0.08), RZ((1 - out(seg(b, 66, 69))) * -2), S(0.84));
      G.light = [{ p: point(M, [Math.cos(a) * 1.05, Math.sin(a) * 1.05, 0.9]), c: scale(AMBER, 1.1 * lit) }, { p: [0, 0.9, 1.6], c: scale(AMBER, 14 * hit(b, 68, 1.6)) }];
      ring({ icons: Array(8).fill('dot'), m: M, heat: Array.from({ length: 8 }, (_, i) => i === 1 ? lit : 0.0), open: (i) => out(seg(b, 66 + i * 0.12, 68 + i * 0.01)), hubOpen: back(seg(b, 67.6, 68.3)), each: (i) => ({ fall: 3 + i * 0.6, far: 3.4, spin: -2.2 })}); shockwave(null, b, 68, 7, AMBER, mul(T(0, FLOOR + 0.01, 0), RX(-Math.PI / 2))); shockwave(null, b, 68, 5, AMBER, mul(T(...c))); sparks(c, b, 68, 110, 6.5, GLOW);
      const q = out(seg(b, 68.8, 70)), r = lerp(4.5, 1.02, q); pointer(point(M, [Math.cos(a - (1 - q) * 0.9) * r, Math.sin(a - (1 - q) * 0.9) * r, 0.42]), 0.42, { alpha: seg(b, 68.8, 69.1) }); if (b > 70) shockwave(null, b, 70, 1.1, AMBER, mul(M, T(Math.cos(a) * 1.05, Math.sin(a) * 1.05, 0.35)));
      G.text('Ring Menu', T(0, -0.98, 0.4), { size: 0.98, col: scale(INK, 1.0), hud: false, top: false, weight: 700, each: (i) => ({ p: expo(seg(b, 68 + i * 0.07, 69.2 + i * 0.07)), q: 0 }) }); G.text('Free for Windows', T(0, -1.50, 0.4), { size: 0.29, col: DIM, hud: false, top: false, weight: 600, noMirror: true, each: letters(b, 70, 1e9, { gap: 0.03 }) });
      dust(t, 110, (i, x, y, z) => [(x - 0.5) * 13, FLOOR + ((y + t * 0.03 * (0.4 + z)) % 1) * 5, 3.5 - z * 8], blend(INK, AMBER, 0.6), 0.5);
    },
    look: (b) => ({ bloom: 0.17 + 0.25 * hit(b, 68, 1.6), ca: 0.003 + 0.028 * hit(b, 68, 1.8), expo: 1 + 0.5 * hit(b, 68, 3), fade: 1 - soft(seg(b, 74.6, 76.5)) }), shock: (b) => [[...G.screen([0, 1.02, 0]), (b - 68) * 0.42, b < 68 ? 0 : 0.05 * hit(b, 68, 1.3)]],
  };

  const CUTS = [[0, far], [16, hold], [26, anything], [32, tunnel], [40, apps], [52, loud], [58, yours], [66, name]], sceneAt = (b) => CUTS.filter((c) => b >= c[0] - 1e-6).slice(-1)[0];
  function make(canvas, font) {
    G = Engine(canvas, font); SH = G.shape;
    // Samples of one frame stay in one scene, so a cut is a cut.
    return function draw(t, o) { const [a, s] = sceneAt(beat(t)), i = CUTS.findIndex((c) => c[0] === a), z = CUTS[i + 1] ? CUTS[i + 1][0] - 1e-4 : 1e9, B = (u) => Math.max(a, Math.min(z, beat(u))); G.frame(t, { camera: (u) => s.camera(B(u)), mirror: s.mirror && ((u) => s.mirror(B(u))), world: (u) => s.world(B(u), u) }, Object.assign((u) => s.look(B(u), u), { shock: s.shock && ((u) => s.shock(B(u), u)) }), o); };
  }
  window.Film = { LENGTH, BPM, icons: { ...icons, dot: 'M0 0' }, make, volume, beat, time, APPS };
})();

// The 3D ring that travels down the page. It sits on a see-through canvas behind the text and follows the empty .spot boxes in the layout:
// each one says where the ring goes, how big it is and which ring it shows. Uses the launch film's renderer.
(function () {
  const cv = document.getElementById('stage'), spots = [...document.querySelectorAll('.spot')]; if (!cv || !spots.length) return;
  const { mul, T, S, RX, RY, RZ, lin, scale, blend } = M4, TAU = Math.PI * 2, calm = matchMedia('(prefers-reduced-motion: reduce)'), cl = (x) => Math.max(0, Math.min(1, x)), out = (x) => 1 - Math.pow(1 - cl(x), 4), soft = (x) => { x = cl(x); return x * x * (3 - 2 * x); };
  const MAIN = [['Downloads', 'folder'], ['Notes', 'note'], ['Website', 'globe'], ['Work', 'layers'], ['Terminal', 'terminal'], ['Screenshot', 'camera'], ['Open windows', 'windows'], ['Play', 'play']];
  const KINDS = [['App or file', 'windows'], ['Website', 'globe'], ['Another ring', 'ring'], ['All at once', 'layers'], ['Key press', 'keyboard'], ['Typed text', 'text'], ['Recent', 'recent']];
  const GROW = [['Downloads', 'folder'], ['Website', 'globe'], ['Notes', 'note'], ['Terminal', 'terminal'], ['Screenshot', 'camera'], ['Play', 'play'], ['Calculator', 'calculator'], ['Open windows', 'windows'], ['Recent files', 'recent'], ['Key press', 'keyboard'], ['Typed text', 'text'], ['Lock', 'lock']];
  // icons and the slice to pick for each app, in the order of the list in the page
  const APPS = [
    [['plus', 'next', 'close', 'undo', 'search', 'reload', 'private', 'download', 'back'], 4, 'Find on page'], [['L:\u03A3', 'filter', 'plus', 'pen', 'down', 'grid', 'search', 'save', 'undo'], 0, 'Sum'], [['L:L', 'L:PL', 'L:C', 'L:M', 'L:CO', 'L:TR', 'L:O', 'L:DIM', 'extents', 'undo'], 2, 'Circle'],
    [['terminal', 'note', 'search', 'L:>_', 'L://', 'brace', 'out', 'play', 'save'], 3, 'Terminal'], [['play', 'trim', 'L:[', 'L:]', 'L:F9', 'L:U', 'layers', 'square', 'tune', 'extents', 'undo'], 4, 'Easy ease'], [['play', 'trim', 'L:[', 'L:]', 'trash', 'swap', 'L:V', 'L:I', 'L:O', 'up', 'undo'], 1, 'Cut here']];
  const dark = { body: lin('#2a2c31'), hub: lin('#1a1b1f'), ink: lin('#f1f2f4'), amb: [0.17], glow: [1], shade: [0], bloom: [0.15] }, black = { body: lin('#1d1a14'), hub: lin('#14120d'), ink: lin('#ffe9bd'), amb: [0.30], glow: [0], shade: [0.42], bloom: [0.07] }, white = { body: lin('#b4b8c1'), hub: lin('#c3c7d0'), ink: lin('#1b1e23'), amb: [0.34], glow: [0], shade: [0.34], bloom: [0] };
  const LOOK = { hero: { rx: -0.2, ry: -0.42, theme: dark, aim: true }, film: { rx: 0, ry: 0, theme: dark, spin: 0.12 }, apps: { rx: -0.2, ry: -0.36, theme: dark }, holds: { rx: -0.16, ry: 0.36, theme: black }, yours: { rx: -0.16, ry: -0.3, theme: white }, download: { rx: -0.1, ry: 0, theme: dark, aim: true } };
  let app = 0, appHue = '#fcba3c', appAt = 0, kind = 0, slices = 8, accent = '#fcba3c';
  const ringOf = (name) => name === 'apps' ? { key: 'app' + app, items: APPS[app][0].map((i, n) => [n === APPS[app][1] ? APPS[app][2] : '', i]), hot: APPS[app][1], hue: appHue } : name === 'holds' ? { key: 'kinds', items: KINDS, hot: kind, hue: '#fff0cc' } : name === 'yours' ? { key: 'yours', items: GROW.slice(0, slices), hot: slices - 1, hue: accent } : { key: 'main', items: MAIN, hot: 1, hue: accent };

  let G = null, flat = null, font = getComputedStyle(document.body).fontFamily;
  try { G = Engine(cv, font, { live: true }); } catch (e) { flat = cv.getContext('2d'); }
  const FOV = 0.5, DIST = 10, HALF = Math.tan(FOV / 2) * DIST;
  const CAM = { eye: [0, 0, DIST], at: [0, 0, 0], fov: FOV };
  let W = innerWidth, H = innerHeight, quality = 1, slow = 0, mx = 0, my = 0, seen = 0, used = 0, last = 0, now = 0, alive = 0, empty = false, layers = [], bursts = [], heat = [], pose = null, theme = null, hue = lin(accent), at = 'hero', first = true, over = -2;
  function size() { W = cv.clientWidth || innerWidth; H = innerHeight; const d = Math.min(devicePixelRatio || 1, 1.5, Math.sqrt(2.4e6 / (W * H))) * quality, w = Math.round(W * d), h = Math.round(H * d); if (G) G.resize(w, h); else { cv.width = w; cv.height = h; } }

  // Where the layout wants the ring: the nearest spot, easing over to the next one as the page scrolls.
  function target() {
    let sum = 0, near = 1e9, best = null; const p = [0, 0, 0, 0, 0];
    for (const el of spots) { const r = el.getBoundingClientRect(), name = el.dataset.spot, L = LOOK[name], d = Math.abs(r.top + r.height / 2 - H / 2) / H, w = Math.exp(-((d / 0.32) ** 2)) + 1e-9; [r.left + r.width / 2, r.top + r.height / 2, Math.min(r.width, r.height) / 2, L.rx, L.ry].forEach((v, i) => (p[i] += v * w)); sum += w; if (d < near) { near = d; best = name; } }
    return { name: best, p: p.map((v) => v / sum), show: 1 - soft((near - 0.62) / 0.3) };
  }
  function change(name) {
    const r = ringOf(name), cur = layers[layers.length - 1]; if (cur && !cur.gone && cur.key === r.key) { while (cur.born.length < r.items.length) cur.born.push(now); cur.born.length = r.items.length; cur.items = r.items; return r; }
    if (cur && !cur.gone) cur.gone = now; const start = first ? now + 0.25 : now + 0.06, step = first ? 0.075 : 0.024; layers.push({ key: r.key, items: r.items, born: r.items.map((_, i) => start + i * step), big: first, len: first ? 1.1 : 0.55 }); heat = []; if (first) bursts.push({ t: start + 0.62, n: 44 }); else if (r.key.startsWith('app')) bursts.push({ t: now + 0.1, n: 18 }); first = false; appAt = now; return r;
  }

  function slice3d(L, i, n, M, h, e, leaving) {
    const d = Ring.metrics(n), ro = d.ro / 100, ri = d.ri / 100, a = TAU / 4 - i / n * TAU, u = 1 - e, far = leaving ? 1.6 : L.big ? 2.6 : 0.8, fall = leaving ? -2.4 : L.big ? 5 : 1.8, spin = leaving ? 0.8 : L.big ? -1.7 : -0.9, s = 0.45 + 0.55 * Math.min(1, e);
    const R = mul(M, RZ(a + u * spin), T(0.09 * h + u * far, 0, 0.12 * h + u * fall), RY(u * 1.3));
    G.mesh(G.shape.slice(n, ro, ri), mul(R, S(s, s, 1)), { col: blend(theme.body, hue, h), emit: scale(hue, h * (0.06 + 0.16 * theme.glow[0])), rough: 0.3, alpha: Math.min(1, e * 3) });
    const lum = hue[0] * 0.21 + hue[1] * 0.72 + hue[2] * 0.07; G.icon(L.items[i][1], mul(R, T((ro + ri) / 2, 0, 0.135), RZ(-a - pose.turn - u * spin), S(0.26 * (1 + 0.12 * h) * s)), blend(theme.ink, lum > 0.18 ? [0.012, 0.009, 0.004] : [1, 1, 1], h), cl(e * 2 - 0.8));
  }
  function world(r, M, show) {
    const c = [pose.x, pose.y, 0], k = pose.s; G.amb = theme.amb[0]; const px = (mx / W * 2 - 1) * HALF * W / H, py = (1 - my / H * 2) * HALF;
    G.light = [{ p: seen ? [px, py, 1.5] : [c[0] + 1, c[1] + 1, 1.5], c: scale(hue, 1.5 * theme.glow[0]) }];
    if (theme.shade[0] > 0.01) G.quad(mul(T(c[0] + 0.12 * k, c[1] - 0.42 * k, -0.9), S(2.5 * k * show)), [0, 0, 0], theme.shade[0], 5);
    layers = layers.filter((L) => !L.gone || now - L.gone < 0.45);
    for (const L of layers) { const n = L.items.length; for (let i = 0; i < n; i++) { const e = L.gone ? 1 - out((now - L.gone) / 0.42 - i * 0.012) : calm.matches ? 1 : out((now - L.born[i]) / L.len); if (e > 0.001) slice3d(L, i, n, M, L.gone ? 0 : heat[i] || 0, e, !!L.gone); } }
    const L = layers[layers.length - 1], n = L.items.length, ri = Ring.metrics(n).ri / 100, e = calm.matches ? 1 : out((now - L.born[0]) / 0.7); G.mesh(G.shape.disc(ri - 0.07, 0.2), mul(M, S(e, e, 1)), { col: theme.hub, rough: 0.38 });
    const said = L.items[r.hot] && L.items[r.hot][0]; if (said && e > 0.9) G.text(said, mul(M, RZ(-pose.turn), T(0, -0.055, 0.115)), { size: Math.min(0.2, ri * 1.5 / Math.max(3, G.width(said, 600))), col: theme.ink, weight: 600, hud: false, top: false });
  }
  // Sparks and the shock ring are light on top of everything, so they can fly across the page while only the ring's own area is drawn in full.
  function sparks(M) {
    const c = [pose.x, pose.y, 0], k = pose.s, bright = hue.map((v) => Math.pow(v, 1 / 2.2));
    bursts = bursts.filter((b) => now - b.t < 1.6); for (const b of bursts) { const t = now - b.t; if (t < 0 || calm.matches) continue; const q = out(t / 1.1), hot = bright; G.quad(mul(M, T(0, 0, 0.1), S(1 + 3.4 * q)), hot, (1 - q) * 1.2, 2, { k: 0.012 + 0.02 * (1 - q) }); for (let i = 0; i < b.n; i++) { const h = (j) => { const x = Math.sin((i + b.t % 7) * 91.7 + j * 47.3) * 4375.85; return x - Math.floor(x); }, a = h(1) * TAU, v = (1.2 + 3.2 * h(2)) * k, f = (x) => { const d = 0.8 * k + v * (1 - Math.exp(-x * 3.4)); return [c[0] + Math.cos(a) * d, c[1] + Math.sin(a) * d - 0.5 * x * x, (h(3) - 0.3) * d]; }; G.beam(f(Math.max(0, t - 0.07)), f(t), 0.012 + 0.012 * h(4), hot, (1 - cl(t / (0.6 + 0.8 * h(5)))) * 2); } }
  }

  function frame(ms) {
    requestAnimationFrame(frame); const real = ms / 1000, gap = real - last, rest = calm.matches ? (real - used > 1.2 ? 1 : 0) : cl((real - used - 20) / 3); if (rest === 1) { last = real; return; } // glides to a stop when nobody has moved for a while
    last = real; const dt = Math.min(0.05, gap); now += dt; alive += dt * (1 - rest); const g = target(), tx = (g.p[0] / W * 2 - 1) * HALF * W / H, ty = (1 - g.p[1] / H * 2) * HALF, ts = g.p[2] / (H / 2) * HALF / 1.66;
    if (g.show <= 0.003) { if (!empty) { empty = true; if (G) G.live(CAM, () => {}, 0); else flat.clearRect(0, 0, cv.width, cv.height); } pose = null; return; } empty = false;
    if (!pose) pose = { x: tx, y: ty, s: ts, rx: g.p[3], ry: g.p[4], turn: 0 }; const f = calm.matches ? 1 : 1 - Math.exp(-dt * 16); pose.x += (tx - pose.x) * f; pose.y += (ty - pose.y) * f; pose.s += (ts - pose.s) * f; pose.rx += (g.p[3] - pose.rx) * f; pose.ry += (g.p[4] - pose.ry) * f;
    at = g.name; const look = LOOK[at], r = change(at), slow1 = calm.matches ? 1 : 1 - Math.exp(-dt * 8), to = lin(r.hue); if (!theme) theme = { ...look.theme }; for (const k in theme) theme[k] = blend(theme[k], look.theme[k], slow1); hue = blend(hue, to, slow1);
    pose.turn = look.spin && !calm.matches ? pose.turn + dt * look.spin * (1 - rest) : pose.turn * Math.exp(-dt * 6);
    // Point at a slice, as in the app: near the ring it is the slice under the pointer; in the hero any distance counts.
    const cx = (pose.x / (HALF * W / H) + 1) / 2 * W, cy = (1 - pose.y / HALF) / 2 * H, unit = pose.s * H / 2 / HALF / 100, dx = (mx - cx) / unit / Math.cos(pose.ry), dy = (my - cy) / unit / Math.cos(pose.rx), n = r.items.length; over = seen && n ? Ring.hit(dx, dy, n, false) : -2;
    if (look.aim) { if (seen) r.hot = Ring.hit(dx, dy, n, true); else if (!calm.matches) r.hot = [1, 3, 5, 0][Math.floor(now / 1.5) % 4]; } else if (at === 'film') r.hot = calm.matches ? 1 : Math.floor(now * 1.6) % n; else if (at === 'apps') r.hot = now - appAt > 0.5 || calm.matches ? r.hot : -1; else if (at === 'yours' && over >= 0) r.hot = over;
    for (let i = 0; i < n; i++) heat[i] = (heat[i] || 0) + ((i === r.hot ? 1 : 0) - (heat[i] || 0)) * (calm.matches ? 1 : 1 - Math.exp(-dt * 16));
    const lean = calm.matches || !seen ? 0 : 1, float = calm.matches ? 0 : 1, M = mul(T(pose.x, pose.y + Math.sin(alive * 0.9) * 0.035 * float, 0), RY(pose.ry + lean * (mx / W - 0.5) * 0.34 + Math.sin(alive * 0.6) * 0.03 * float), RX(pose.rx + lean * (my / H - 0.5) * 0.28), RZ(pose.turn), S(pose.s * g.show));
    if (G) { // the ring at rest needs little room, slices flying in or out need more
      const L = layers[layers.length - 1], fly = now - L.born[L.born.length - 1] < L.len || layers.some((l) => l.gone && now - l.gone < 0.45), far = L.big && fly ? 99 : (fly ? 3.4 : 2.3) * pose.s, bx = HALF * W / H;
      G.live(CAM, () => world(r, M, g.show), theme.bloom[0], [(pose.x - far) / bx / 2 + 0.5, (pose.y - far * (theme.shade[0] > 0.01 ? 1.25 : 1)) / HALF / 2 + 0.5, (pose.x + far) / bx / 2 + 0.5, (pose.y + far) / HALF / 2 + 0.5], bursts.length ? () => sparks(M) : null);
    }
    else { const d = cv.width / W; flat.setTransform(d, 0, 0, d, 0, 0); flat.clearRect(0, 0, W, H); Ring.draw(flat, { x: cx, y: cy, scale: unit * g.show, items: r.items.map(([name, icon]) => ({ name, icon })), heat, hot: r.hot, font, theme: { ...(at === 'yours' ? Ring.light : Ring.dark), accent: r.hue } }); }
    // Too slow for this screen? Draw fewer pixels.
    // Only when about half of the last seconds' frames were late: changing size is a hitch too, so one busy moment must not cause it.
    if (gap < 0.2 && now > 2) { slow += ((gap > 0.022 ? 1 : 0) - slow) * 0.012; if (slow > 0.45 && quality > 0.55) { quality *= 0.75; slow = 0; size(); } }
  }
  // Make the other rings' shapes and icons a little at a time, so changing rings doesn't stutter.
  const idle = window.requestIdleCallback ? (f) => requestIdleCallback(f, { timeout: 400 }) : (f) => setTimeout(f, 30);
  function prepare() { const jobs = [7, 9, 10, 11, 12, 6, 5, 4, 3].map((n) => () => { const d = Ring.metrics(n); G.shape.slice(n, d.ro / 100, d.ri / 100); G.shape.disc(d.ri / 100 - 0.07, 0.2); }).concat([...new Set([...APPS.flatMap((a) => a[0]), ...KINDS.map((k) => k[1]), ...GROW.map((k) => k[1])])].map((n) => () => G.warm([n])), [...APPS.map((a) => a[2]), ...KINDS.map((k) => k[0]), ...GROW.map((k) => k[0])].map((s) => () => G.width(s, 600))), step = () => { const j = jobs.shift(); if (j) { j(); idle(step); } }; step(); }
  const touch = () => (used = performance.now() / 1000);
  addEventListener('pointermove', (e) => { if (e.pointerType === 'touch') return; mx = e.clientX; my = e.clientY; seen = 1; touch(); }, { passive: true }); addEventListener('scroll', touch, { passive: true }); addEventListener('resize', () => { size(); touch(); });
  addEventListener('click', (e) => { if (over >= 0 && !e.target.closest('a,button,input,summary,video,canvas,.play')) { bursts.push({ t: now, n: 30 }); touch(); if (at === 'holds' && Stage.onkind) Stage.onkind(over); } });
  window.Stage = { app(i, h) { app = i; appHue = h; touch(); }, kind(i) { kind = i; touch(); }, yours(n, h) { slices = n; accent = h; touch(); }, burst() { bursts.push({ t: now, n: 40 }); touch(); }, get state() { return { at, quality, webgl: !!G, x: pose && pose.x, hot: heat.map((h) => +h.toFixed(2)) }; } };
  Promise.all([window.Warm, document.fonts ? Promise.all([600, 700].map((w) => document.fonts.load(w + ' 40px "Host Grotesk"', 'Ring\u03A3'))).catch(() => {}) : 0]).then(() => { size(); touch(); requestAnimationFrame((ms) => { last = ms / 1000; requestAnimationFrame(frame); }); if (G) setTimeout(prepare, 2200); });
})();

// The live ring in "Try it": hold a mouse button (or a finger) in the panel, point, let go. Keyboard works too.
(function () {
  const cv = document.getElementById('ring'); if (!cv) return;
  const say = document.getElementById('said'), cx = cv.getContext('2d'), font = getComputedStyle(document.body).fontFamily, still = matchMedia('(prefers-reduced-motion: reduce)');
  const back = { name: 'My ring', icon: 'ring', ring: 1, to: 'mine' };
  const RINGS = {
    mine: [['Downloads', 'folder'], ['Notes', 'note'], ['Website', 'globe'], ['Work', 'ring', 'work'], ['Terminal', 'terminal'], ['Screenshot', 'camera'], ['Lock', 'lock'], ['Play / Pause', 'play']],
    work: [['Copy', 'copy'], ['Type my email', 'text'], ['Project files', 'folder'], ['Morning setup', 'layers'], ['Calculator', 'calculator'], ['Undo', 'undo']],
    browser: [['New tab', 'plus'], ['Next tab', 'next'], ['Close tab', 'close'], ['Reopen closed tab', 'undo'], ['Find on page', 'search'], ['Reload', 'reload'], ['Private window', 'private'], ['Downloads', 'download'], ['Previous tab', 'back'], back],
    autocad: [['Line', 'line'], ['Polyline', 'polyline'], ['Circle', 'circle'], ['Move', 'move'], ['Copy', 'copy'], ['Trim', 'trim'], ['Offset', 'offset'], ['Dimension', 'dimension'], ['Zoom extents', 'extents'], ['Undo', 'undo'], back],
  };
  for (const k in RINGS) RINGS[k] = RINGS[k].map((x) => Array.isArray(x) ? { name: x[0], icon: x[1], ring: x[2] ? 1 : 0, to: x[2] } : x);

  let base = 'mine', stack = ['mine'], held = false, keys = false, x = 0, y = 0, px = 0, py = 0, hot = -2, since = 0, heat = [], open = 1, volume = 0.4, volumeAt = -1e9, raf = 0, before = 0, w = 0, h = 0, scale = 1;
  const items = () => RINGS[stack[stack.length - 1]], active = () => held || keys;
  function size() { const r = cv.getBoundingClientRect(), d = Math.min(2, devicePixelRatio || 1); w = r.width; h = r.height; cv.width = Math.round(w * d); cv.height = Math.round(h * d); cx.setTransform(d, 0, 0, d, 0, 0); scale = Math.min(1.7, w / 390, h / 430); if (!active()) home(); wake(); }
  function home() { stack = [base]; x = w / 2; y = h / 2; hot = -2; }
  // Like the app: the whole ring stays on screen near an edge.
  function place(nx, ny) { const r = (Ring.metrics(items().length).ro + 10) * scale; x = Math.max(r, Math.min(w - r, nx)); y = Math.max(r, Math.min(h - r, ny)); open = still.matches ? 1 : 0; heat = []; since = performance.now(); }
  const aim = () => { const was = hot; hot = Ring.hit((px - x) / scale, (py - y) / scale, items().length, held); if (hot !== was) since = performance.now(); };
  function pick() {
    const it = items()[hot], done = () => { held = keys = false; home(); wake(); };
    if (!it) { if (hot === -1 && stack.length > 1) { stack.pop(); if (keys) { hot = 0; place(x, y); wake(); return; } } say.textContent = 'Closed without choosing.'; return done(); }
    if (it.to) { enter(it); if (held) { held = false; done(); say.textContent = 'Rest on ' + it.name + ' for a moment to open its ring.'; } return; }
    say.textContent = 'In the app, that would run ' + it.name + '.'; done();
  }
  function enter(it) { stack.push(it.to); if (keys) { hot = 0; place(x, y); } else { place(px, py); aim(); } say.textContent = it.name + ' is open.'; wake(); }

  function frame(now) {
    raf = 0; const dt = Math.min(50, now - before || 16); before = now;
    if (held && hot >= 0 && items()[hot].to && now - since > 350) enter(items()[hot]);
    const list = items(), step = still.matches ? 1 : 1 - Math.exp(-dt / 45); let moving = held || now - volumeAt < 1000;
    open += (1 - open) * step; if (open < 0.995) moving = true; else open = 1;
    list.forEach((_, i) => { const to = i === hot ? 1 : 0; heat[i] = (heat[i] || 0) + (to - (heat[i] || 0)) * step; if (Math.abs(to - heat[i]) > 0.01) moving = true; else heat[i] = to; });
    cx.clearRect(0, 0, w, h);
    Ring.draw(cx, { x, y, scale, items: list, heat, hot, open, font, title: stack.length > 1 ? 'Back' : '', volume: now - volumeAt < 1000 ? volume : -1 });
    if (moving) wake();
  }
  function wake() { if (!raf) raf = requestAnimationFrame(frame); }
  const at = (e) => { const r = cv.getBoundingClientRect(); px = e.clientX - r.left; py = e.clientY - r.top; };

  cv.addEventListener('pointerdown', (e) => { if (e.button > 1) return; e.preventDefault(); cv.focus({ preventScroll: true }); at(e); keys = false; held = true; stack = [base]; place(px, py); aim(); try { cv.setPointerCapture(e.pointerId); } catch (_) {} say.textContent = 'Point at a slice, then let go.'; wake(); });
  cv.addEventListener('mousedown', (e) => { if (e.button === 1) e.preventDefault(); });
  cv.addEventListener('auxclick', (e) => e.preventDefault());
  cv.addEventListener('pointermove', (e) => { at(e); if (keys) return; aim(); wake(); });
  cv.addEventListener('pointerleave', () => { if (!active()) { hot = -2; wake(); } });
  cv.addEventListener('pointerup', () => { if (held) { aim(); pick(); } });
  cv.addEventListener('pointercancel', () => { if (held) { held = false; home(); wake(); } });
  cv.addEventListener('wheel', (e) => { if (!held) return; e.preventDefault(); volume = Math.max(0, Math.min(1, volume - Math.sign(e.deltaY) * 0.04)); volumeAt = performance.now(); wake(); }, { passive: false });
  cv.addEventListener('keydown', (e) => {
    const n = items().length, go = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[e.key];
    if (go) { e.preventDefault(); keys = true; hot = hot < 0 ? 0 : (hot + go + n) % n; say.textContent = items()[hot].name; }
    else if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); if (!keys) { keys = true; hot = 0; place(w / 2, h / 2); say.textContent = items()[0].name; } else pick(); }
    else if (e.key === 'Escape' && active()) { held = keys = false; home(); say.textContent = 'Closed without choosing.'; }
    else if (e.key === 'Backspace' && stack.length > 1) { e.preventDefault(); stack.pop(); hot = 0; place(x, y); }
    wake();
  });
  cv.addEventListener('blur', () => { if (keys) { keys = false; home(); wake(); } });
  document.querySelectorAll('.switch button').forEach((b) => b.addEventListener('click', () => { document.querySelectorAll('.switch button').forEach((o) => o.setAttribute('aria-pressed', o === b)); base = b.value; held = keys = false; home(); place(w / 2, h / 2); say.textContent = b.dataset.say; wake(); }));
  new ResizeObserver(size).observe(cv); document.fonts.ready.then(wake); addEventListener('ringcolour', wake); size();
})();

// Everything that answers scrolling and clicking: the film's screen, the app rings, the kinds of slice, the colour picker,
// and a ring that opens anywhere on the page when the middle button is held.
(function () {
  const $ = (s) => document.querySelector(s), all = (s) => [...document.querySelectorAll(s)], root = document.documentElement, calm = matchMedia('(prefers-reduced-motion: reduce)'), stage = window.Stage || { app() {}, kind() {}, yours() {}, burst() {} }, cl = (x) => Math.max(0, Math.min(1, x));
  const go = (el) => el.scrollIntoView({ behavior: calm.matches ? 'auto' : 'smooth', block: el.matches('.kind') ? 'center' : 'start' });

  // The film: one big button until it plays, then the browser's own controls.
  const film = $('.film video'), play = $('.play');
  // Until it plays, the film is a plain picture, which scrolls more smoothly than a video player does.
  const still = new Image(); still.src = film.poster; still.alt = ''; still.className = 'still'; film.before(still); film.hidden = true; still.addEventListener('click', () => begin());
  film.controls = false; play.hidden = false; const begin = () => { film.hidden = false; still.remove(); play.hidden = true; film.controls = true; film.focus({ preventScroll: true }); film.play().catch(() => {}); };
  play.addEventListener('click', begin); film.addEventListener('click', () => { if (!film.controls) begin(); });

  // Scrolling: every value comes from where things are, so it works in both directions.
  const rise = all('[data-rise]'), apps = $('.apps'), app = all('.apps ol li'), kinds = all('.kind'); const washes = all('.washes i'); let nowApp = -1, nowKind = -1, due = false;
  function scrolled() {
    due = false; const H = innerHeight;
    for (const el of rise) { const box = el.parentElement.getBoundingClientRect(); const p = calm.matches ? 1 : (1 - Math.pow(1 - cl((H * 1.05 - box.top) / (H * 0.8)), 2)).toFixed(4); if (el.p !== p) { el.p = p; el.style.setProperty('--p', p); } }
    const a = apps.getBoundingClientRect(), i = Math.min(app.length - 1, Math.floor(cl(-a.top / (a.height - H)) * app.length));
    if (i !== nowApp) { nowApp = i; app.forEach((li, n) => { li.classList.toggle('on', n === i); }); const hue = app[i].dataset.hue; wash(hue); stage.app(i, hue); }
    let best = 0, near = 1e9; kinds.forEach((el, n) => { const r = el.getBoundingClientRect(), d = Math.abs(r.top + r.height / 2 - H * 0.5); if (d < near) { near = d; best = n; } }); kind(best);
  }
  // The next colour is painted once on the hidden layer, which then fades in.
  function wash(hue) { const next = washes.find((w) => !w.classList.contains('on')); next.style.setProperty('--hue', hue); washes.forEach((w) => w.classList.toggle('on', w === next)); }
  function kind(i) { if (i === nowKind) return; nowKind = i; kinds.forEach((el, n) => el.classList.toggle('on', n === i)); stage.kind(i); }
  const ask = () => { if (!due) { due = true; requestAnimationFrame(scrolled); } };
  addEventListener('scroll', ask, { passive: true }); addEventListener('resize', ask); scrolled(); stage.onkind = (i) => go(kinds[i]);

  // Make it yours: the slices and the colour of every ring on the page.
  const count = $('#count'), paints = all('.paints button'); let accent = '#fcba3c';
  const dial = () => { $('#counted').textContent = count.value; count.style.setProperty('--at', (count.value - count.min) / (count.max - count.min) * 100 + '%'); stage.yours(+count.value, accent); };
  count.addEventListener('input', dial); $('.dial').addEventListener('submit', (e) => e.preventDefault());
  paints.forEach((b) => b.addEventListener('click', () => { accent = b.value; paints.forEach((o) => o.setAttribute('aria-pressed', o === b)); root.style.setProperty('--accent', accent); root.style.setProperty('--accent-ink', Ring.inkOn(accent)); Ring.dark.accent = accent; dial(); stage.burst(); dispatchEvent(new Event('ringcolour')); }));
  count.value = 8; dial();

  // The real gesture, anywhere on this page: hold the middle button, point, let go.
  const cv = $('#anywhere'), cx = cv.getContext('2d'), font = getComputedStyle(document.body).fontFamily;
  const PLACES = [['Top', 'home', '#top'], ['Film', 'play', '#film'], ['Try it', 'ring', '#try'], ['App rings', 'windows', '#apps'], ['Slices', 'layers', '#holds'], ['Make it yours', 'palette', '#setup'], ['Questions', 'help', '#questions'], ['Download', 'download', '#download']].map(([name, icon, to]) => ({ name, icon, to }));
  let timer = 0, open = 0, held = false, x = 0, y = 0, px = 0, py = 0, hot = -1, heat = [], before = 0, raf = 0, W = 0, H = 0, chosen = false;
  function show() { held = true; cv.hidden = false; open = calm.matches ? 1 : 0; hot = -1; heat = []; const d = Math.min(2, devicePixelRatio || 1), r = Ring.metrics(PLACES.length).ro + 12; W = innerWidth; H = innerHeight; cv.width = W * d; cv.height = H * d; cx.setTransform(d, 0, 0, d, 0, 0); x = Math.max(r, Math.min(W - r, px)); y = Math.max(r, Math.min(H - r, py)); before = performance.now(); if (!raf) raf = requestAnimationFrame(draw); }
  function draw(now) {
    raf = 0; const dt = Math.min(50, now - before); before = now; const step = calm.matches ? 1 : 1 - Math.exp(-dt / 45); open += ((held ? 1 : 0) - open) * step; if (held) hot = Ring.hit(px - x, py - y, PLACES.length, true);
    cx.clearRect(0, 0, W, H); if (!held && open < 0.02) { cv.hidden = true; return; } PLACES.forEach((_, i) => (heat[i] = (heat[i] || 0) + ((i === hot ? 1 : 0) - (heat[i] || 0)) * step));
    Ring.draw(cx, { x, y, items: PLACES, heat, hot, open, font }); raf = requestAnimationFrame(draw);
  }
  const stop = () => { clearTimeout(timer); timer = 0; held = false; };
  addEventListener('pointerdown', (e) => { if (e.button !== 1 || e.pointerType !== 'mouse' || e.target.id === 'ring') return; px = e.clientX; py = e.clientY; chosen = false; clearTimeout(timer); timer = setTimeout(show, 160); });
  addEventListener('mousedown', (e) => { if (e.button === 1) e.preventDefault(); }); // or the browser starts its own middle-button scrolling
  addEventListener('pointermove', (e) => { if (timer || held) { px = e.clientX; py = e.clientY; } }, { passive: true });
  addEventListener('pointerup', (e) => { if (e.button !== 1) return; if (held) { chosen = true; const it = PLACES[Ring.hit(px - x, py - y, PLACES.length, true)]; if (it) go($(it.to)); } stop(); });
  addEventListener('auxclick', (e) => { if (chosen) { e.preventDefault(); chosen = false; } }, true); // a quick middle click on a link still opens a new tab
  addEventListener('keydown', (e) => { if (e.key === 'Escape') stop(); }); addEventListener('blur', stop); addEventListener('pointercancel', stop);
})();

// The first button offers the version for this computer, and the Linux command can be copied.
(() => {
  const get = document.getElementById('get'), copy = document.getElementById('copy');
  if (/Linux|X11/.test(navigator.userAgent) && !/Android|CrOS/.test(navigator.userAgent)) { get.textContent = 'Get it for Linux'; get.href = '#linux'; get.removeAttribute('download'); }
  if (!navigator.clipboard) return;
  copy.hidden = false; let timer = 0;
  copy.addEventListener('click', async () => {
    try { await navigator.clipboard.writeText(document.getElementById('cmd').textContent); copy.textContent = 'Copied'; }
    catch { getSelection().selectAllChildren(document.getElementById('cmd')); copy.textContent = 'Press Ctrl + C'; }
    clearTimeout(timer); timer = setTimeout(() => { copy.textContent = 'Copy'; }, 2000);
  });
})();

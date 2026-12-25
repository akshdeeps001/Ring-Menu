// Shows the ring that is packed into the link after the #, and hands it to the app. Nothing in it is trusted: it only ever becomes plain text.
(() => {
  const $ = (id) => document.getElementById(id), MAX = 256 * 1024, NS = 'http://www.w3.org/2000/svg';
  const fills = { recent: ['Lists your recent files', 'recent'], windows: ['Lists your open windows', 'windows'], main: ['Opens your main ring', 'home'], clipboard: ['Lists what you copied', 'copy'], layouts: ['Puts the window in a half, a corner or full screen', 'grid'],
    setups: ['Brings back a saved window setup', 'grid'], selection: ['Searches, translates or changes the text you selected', 'search'], music: ['Shows what is playing, with controls', 'volume'], timers: ['Starts a timer', 'recent'],
    layout: ['Moves the window in front', 'grid'], select: ['Uses the text you selected', 'search'], action: ['Does something in Windows, such as volume or lock', 'windows'], ring: ['Opens another ring', 'ring'], multi: ['Opens several at once', 'layers'] };
  const cut = (s, max) => String(s ?? '').slice(0, max);
  function about(s) {
    const t = cut(s.target, 5000), at = t.indexOf(':'), kind = t.slice(0, at).toLowerCase(), rest = t.slice(at + 1);
    if (kind === 'keys') return ['Presses ' + rest.trim().split(/\s+/).map((k) => k.replace(/\+(?=.)/g, ' + ')).join(', then '), 'keyboard'];
    if (kind === 'text') return ['Types “' + rest + '”', 'text'];
    if (kind === 'timer') return ['Starts a timer of ' + rest + ' minutes', 'recent'];
    if (Object.hasOwn(fills, kind)) return fills[kind];
    if (/^https?:/i.test(t)) return ['Opens ' + t, 'globe'];
    if (/^shell:appsfolder/i.test(t)) return ['Opens an app', 'windows'];
    return ['Opens ' + t, /^shell:/i.test(t) ? 'folder' : 'windows'];
  }
  async function unpack(code) {
    if (!/^[A-Za-z0-9_-]{4,4000}$/.test(code)) throw new Error('not a ring');
    const bytes = Uint8Array.from(atob(code.replace(/-/g, '+').replace(/_/g, '/')), (c) => c.charCodeAt(0));
    const reader = new Blob([bytes]).stream().pipeThrough(new DecompressionStream('deflate-raw')).getReader(), parts = []; let size = 0;
    for (;;) { const { done, value } = await reader.read(); if (done) break; size += value.length; if (size > MAX) { reader.cancel(); throw new Error('too big'); } parts.push(value); }
    const ring = JSON.parse(await new Blob(parts).text());
    if (!ring || !Array.isArray(ring.shortcuts)) throw new Error('not a ring');
    return ring;
  }
  const item = (tag, cls, inside) => { const e = document.createElementNS(NS, tag); if (cls) e.setAttribute('class', cls); if (inside) inside.append(e); return e; };
  const usable = (list) => (Array.isArray(list) ? list : []).filter((s) => s && typeof s === 'object').slice(0, 12);
  function list(into, shortcuts, depth) {
    return usable(shortcuts).map((s) => {
      const li = document.createElement('li'), b = document.createElement('b'), what = document.createElement('span');
      b.textContent = cut(s.name, 60) || 'No name'; what.textContent = about(s)[0]; li.append(b, what);
      if (depth < 4 && usable(s.items).length) { const ul = document.createElement('ul'); ul.className = 'slices'; list(ul, s.items, depth + 1); li.append(ul); }
      into.append(li); return li;
    });
  }
  function draw(shortcuts, rows, name) {
    const svg = $('ring'), n = shortcuts.length; svg.replaceChildren();
    if (n) shortcuts.forEach((s, i) => {
      const g = item('g', '', svg), m = Ring.mid(i, n), p = item('path', 'slice', g);
      if (n === 1) { p.setAttribute('d', 'M0-236A236 236 0 1 1 0 236A236 236 0 1 1 0-236ZM0-96A96 96 0 1 0 0 96A96 96 0 1 0 0-96Z'); p.setAttribute('fill-rule', 'evenodd'); } else p.setAttribute('d', Ring.slice(0, 0, i, n, 236, 96));
      const mark = item('path', 'mark', g); mark.setAttribute('d', Ring.icons[about(s)[1]]); mark.setAttribute('transform', `translate(${166 * Math.cos(m)} ${166 * Math.sin(m)}) scale(1.7) translate(-12 -12)`);
      const on = (yes) => { g.classList.toggle('on', yes); rows[i].classList.toggle('on', yes); };
      for (const e of [g, rows[i]]) { e.addEventListener('pointerenter', () => on(true)); e.addEventListener('pointerleave', () => on(false)); }
    });
    const lines = []; for (const w of name.split(/\s+/)) { const last = lines.length - 1; if (last >= 0 && (lines[last] + ' ' + w).length <= 14) lines[last] += ' ' + w; else lines.push(cut(w, 14)); }
    lines.slice(0, 3).forEach((l, i, a) => { const t = item('text', '', svg); t.setAttribute('y', 6 + (i - (a.length - 1) / 2) * 23); t.textContent = l; });
  }
  const say = (id, text) => { $(id).textContent = text; $(id).hidden = false; };
  async function open() {
    const code = location.hash.slice(1).replace(/\/+$/, ''); $('slices').replaceChildren(); $('ring').replaceChildren(); for (const id of ['actions', 'help', 'safe']) $(id).hidden = true;
    let ring;
    try { ring = await unpack(code); } catch (e) {
      $('title').textContent = 'This link has no ring in it'; say('lead', 'Part of it may be missing. Copy the whole link again, or ask for the ring as a file.'); draw([], [], ''); return;
    }
    const name = cut(ring.name, 60).trim() || 'A shared ring', shortcuts = usable(ring.shortcuts);
    $('title').textContent = name; document.title = name + ', a ring for Ring Menu';
    say('lead', ring.app ? 'A ring someone shared with you. It opens while its app is in front.' : 'A ring someone shared with you. It becomes a slice on your own ring.');
    draw(shortcuts, list($('slices'), ring.shortcuts, 0), name); $('safe').hidden = $('actions').hidden = false;
    const windows = /Windows/.test(navigator.userAgent); $('add').hidden = !windows; $('add').href = 'ringmenu:' + code; $('copy').hidden = windows;
    if (!windows) say('help', 'Shared rings need Ring Menu on Windows. Send yourself this link and open it on that PC.');
  }
  $('add').addEventListener('click', () => {
    const p = $('help'), a = document.createElement('a'); a.href = '/#download'; a.textContent = 'Get Ring Menu 2.4 or later';
    p.replaceChildren('Nothing opened? ', a, ', start it once, then click the button again.'); p.hidden = false;
  });
  $('copy').addEventListener('click', async () => { try { await navigator.clipboard.writeText(location.href); $('copy').textContent = 'Copied'; } catch (e) { $('copy').textContent = 'Copy it from the address bar'; } });
  addEventListener('hashchange', open); open();
})();

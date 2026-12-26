// The gallery: pointing at a slice says what it is, as in the app, and Add hands the ring to Ring Menu.
(() => {
  const NS = 'http://www.w3.org/2000/svg', help = document.getElementById('help'), windows = /Windows/.test(navigator.userAgent);
  for (const wheel of document.querySelectorAll('.wheel')) {
    const mid = wheel.querySelector('.mid'), own = [...mid.childNodes]; let on = null;
    const say = (name) => {
      const lines = []; for (const w of name.split(/\s+/)) { const i = lines.length - 1; if (i >= 0 && (lines[i] + ' ' + w).length <= 14) lines[i] += ' ' + w; else lines.push(w.slice(0, 14)); }
      mid.replaceChildren(...lines.slice(0, 3).map((t, i, a) => { const s = document.createElementNS(NS, 'tspan'); s.setAttribute('x', 0); s.setAttribute('y', 8 + (i - (a.length - 1) / 2) * 26); s.textContent = t; return s; }));
    };
    const to = (g) => { if (g === on) return; if (on) on.classList.remove('on'); on = g; if (g) { g.classList.add('on'); say(g.dataset.name); } else mid.replaceChildren(...own); };
    wheel.addEventListener('pointermove', (e) => { if (e.pointerType === 'mouse') to(e.target.closest('g')); }); wheel.addEventListener('pointerleave', () => to(null));
  }
  if (!windows) {
    for (const a of document.querySelectorAll('.add')) { a.textContent = 'See what it does'; a.href = a.parentElement.querySelector('.wheel').href; a.removeAttribute('aria-label'); }
    document.getElementById('lead').append(' To add one, open this page on your Windows PC.');
    return;
  }
  document.addEventListener('click', (e) => { if (e.target.closest('.add')) setTimeout(() => { help.hidden = false; }, 1200); });
  document.getElementById('shut').addEventListener('click', () => { help.hidden = true; });
})();

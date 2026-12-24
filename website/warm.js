// The first time a browser meets a new kind of gradient, shadow or tilted picture it stops to work out how to paint it, which would be a hitch in the middle of a scroll.
// So every section is painted once, tiny and all but invisible, while the page is still opening. The first animations wait for that: usually well under a second, never more than 2.5.
window.Warm = (() => {
  const root = document.documentElement, frame = () => new Promise((ok) => requestAnimationFrame(ok)), nap = (t) => new Promise((ok) => setTimeout(ok, t));
  root.classList.add('waiting');
  async function paint() {
    if (document.readyState === 'loading') await new Promise((ok) => document.addEventListener('DOMContentLoaded', ok, { once: true })); // the page's own scripts must not find the copies
    if (document.fonts) await Promise.race([document.fonts.ready, nap(1200)]);
    const box = document.createElement('div'); box.className = 'warm'; box.inert = true; box.setAttribute('aria-hidden', 'true');
    for (const el of document.querySelectorAll('main > section')) {
      const c = el.cloneNode(true); c.removeAttribute('id');
      for (const x of c.querySelectorAll('[id], [data-spot], [data-rise], [for], [name]')) for (const k of ['id', 'data-spot', 'data-rise', 'for', 'name']) x.removeAttribute(k);
      for (const v of c.querySelectorAll('video')) { const i = new Image(); i.src = v.poster; i.className = 'still'; v.replaceWith(i); }
      for (const x of c.querySelectorAll('canvas, script')) x.remove();
      for (const x of c.querySelectorAll('[hidden]')) x.hidden = false;
      c.style.setProperty('--p', 0.5); const cell = document.createElement('div'); cell.append(c); box.append(cell);
    }
    document.body.append(box); await frame(); await frame();
    let calm = 0; const end = performance.now() + 700; while (calm < 4 && performance.now() < end) { const a = performance.now(); await frame(); calm = performance.now() - a < 22 ? calm + 1 : 0; }
    box.remove(); await frame();
  }
  return Promise.race([paint().catch(() => {}), nap(2500)]).then(() => { document.querySelectorAll('.warm').forEach((x) => x.remove()); root.classList.remove('waiting'); });
})();

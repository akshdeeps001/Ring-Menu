// node tools/build-rings.mjs   writes website/rings/index.html, the gallery, from tools/rings.mjs and the app's own ready-made rings.
import fs from 'node:fs'; import zlib from 'node:zlib'; import path from 'node:path'; import { fileURLToPath } from 'node:url'; import '../website/ring.js'; import '../website/look.js'; import { groups, shared, included } from './rings.mjs';
const { Ring: R, Look: L } = globalThis, root = fileURLToPath(new URL('..', import.meta.url));
const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
export const code = (r) => zlib.deflateRawSync(Buffer.from(JSON.stringify(shared(r))), { level: 9 }).toString('base64url');
const f = (x) => +x.toFixed(1), tidy = (d) => d.replace(/\d+\.\d+/g, (x) => String(+(+x).toFixed(1)));

function wheel(r) {
  const s = shared(r).shortcuts, n = s.length;
  const slices = s.map((x, i) => {
    const m = R.mid(i, n), X = f(166 * Math.cos(m)), Y = f(166 * Math.sin(m)), face = L.face(x), size = n > 10 ? 1.35 : 1.6;
    const mark = face.letters ? `<text x="${X}" y="${f(Y + 9)}">${esc(face.letters)}</text>` : `<path class="mark" transform="translate(${f(X - 12 * size)} ${f(Y - 12 * size)}) scale(${size})" d="${face.path}"/>`;
    return `<g data-name="${esc(x.name)}"><path class="slice" d="${tidy(R.slice(0, 0, i, n, 236, 98, 14, 9))}"/>${mark}</g>`;
  }).join('');
  const l = L.lines(r.name); return `<svg viewBox="-250 -250 500 500" aria-hidden="true">${slices}<text class="mid">${l.map((t, i) => `<tspan x="0" y="${f(8 + (i - (l.length - 1) / 2) * 26)}">${esc(t)}</tspan>`).join('')}</text></svg>`;
}
const one = (r) => { const c = code(r), names = shared(r).shortcuts.map((s) => s.name).join(', '); return `<li id="${r.id}">
        <a class="wheel" href="/add/#${c}" aria-label="${esc(r.name)}: see what every slice does">${wheel(r)}</a>
        <h3>${esc(r.name)}</h3>
        <p>${esc(r.says || names + '.')}</p>
        <a class="add" href="ringmenu:${c}" aria-label="Add ${esc(r.name)} to Ring Menu">Add</a>
      </li>`; };

export function build() {
  const inside = included(root), all = [...groups, ['app', 'Already in the app', inside]], fresh = groups.reduce((a, g) => a + g[2].length, 0);
  return `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Rings to add to Ring Menu</title>
<meta name="description" content="${fresh + inside.length} rings of shortcuts for YouTube, Google Docs, DaVinci Resolve, Photoshop, coding, studying and more. See what a ring does, then add it with one click.">
<meta property="og:title" content="Rings to add to Ring Menu">
<meta property="og:description" content="${fresh + inside.length} rings of shortcuts for studying, creating, coding and more. Add one with a click.">
<meta property="og:image" content="https://ring-menu.vercel.app/media/share.jpg">
<meta name="twitter:card" content="summary_large_image">
<meta name="theme-color" content="#08090b">
<link rel="icon" href="/media/icon.svg" type="image/svg+xml">
<link rel="preconnect" href="https://fonts.googleapis.com">
<link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Host+Grotesk:wght@400;500;600;700&display=swap">
<link rel="stylesheet" href="/site.css">
<link rel="stylesheet" href="/rings/rings.css">
<script>window.va = window.va || function () { (window.vaq = window.vaq || []).push(arguments); };</script>
<script defer src="/_vercel/insights/script.js"></script>
</head>
<body class="gallery">
<header class="bar"><a class="wordmark" href="/"><img src="/media/icon.svg" width="30" height="30" alt="">Ring Menu</a><a href="/#download">Download</a></header>
<main class="wrap">
  <h1>Pick a ring, add it in one click</h1>
  <p class="lead" id="lead">Ring Menu shows you everything a ring does before it adds it. Made a good one? <a href="/feedback/#kind=ring">Send it in</a>.</p>
  <nav aria-label="Kinds of ring">${all.map(([id, name]) => `<a href="#${id}">${name}</a>`).join('')}</nav>
  ${all.map(([id, name, rings]) => `<section id="${id}">
    <h2>${name}</h2>${id === 'app' ? '\n    <p class="lead">These come with Ring Menu. Click + App ring in its window to add the ones for apps you have.</p>' : ''}
    <ul>
      ${rings.map(one).join('\n      ')}
    </ul>
  </section>`).join('\n  ')}
</main>
<footer><p class="wrap">Not made by or connected with the companies named here. App names are trademarks of their owners. <a href="/feedback/">Send feedback</a></p></footer>
<p class="help" id="help" role="status" hidden>Nothing opened? <a href="/#download">Get Ring Menu 2.4 or later</a>, start it once, then click Add again. <button type="button" id="shut">Close</button></p>
<script src="/rings/rings.js"></script>
</body>
</html>
`;
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const html = build(); fs.writeFileSync(root + '/website/rings/index.html', html);
  const long = [...html.matchAll(/ringmenu:([\w-]+)/g)].map((m) => m[1].length).sort((a, b) => b - a)[0];
  console.log('rings', [...html.matchAll(/class="wheel"/g)].length, 'longest link', long, 'KB', Math.round(html.length / 1024), 'zipped', Math.round(zlib.gzipSync(html).length / 1024)); if (long > 1900) throw new Error('a ring is too big for a link');
}

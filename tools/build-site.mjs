// node tools/build-site.mjs   writes website/index.html. Run it again whenever the exe changes: the page prints its size and SHA-256.
import fs from 'node:fs'; import '../website/ring.js'; import crypto from 'node:crypto'; import { fileURLToPath } from 'node:url';
const R = globalThis.Ring, root = fileURLToPath(new URL('../website/', import.meta.url)), SITE = 'https://ring-menu.vercel.app/', exe = fs.readFileSync(root + 'download/RingMenu.exe'), sha = crypto.createHash('sha256').update(exe).digest('hex'), kb = Math.round(exe.length / 1024);
const slots = [['Watch', 'play', '#film'], ['Try it', 'ring', '#try'], ['What it holds', 'layers', '#holds'], [null, 'keyboard'], [null, 'folder'], [null, 'globe'], ['Settings', 'palette', '#setup'], ['Questions', 'help', '#questions']];
const f = (n) => n.toFixed(1), slices = slots.map(([label, icon, to], i) => {
  const a = R.mid(i, 8), x = 490 * Math.cos(a), y = 490 * Math.sin(a), d = R.slice(0, 0, i, 8, 600, 380, 14, 12), ty = label ? y - 14 : y;
  const inner = `<path class="edge" d="${d}"/><path class="face" d="${d}"/><g class="ico"><path class="icon" transform="translate(${f(x - 27.6)} ${f(ty - 27.6)}) scale(2.3)" d="${R.icons[icon]}"/></g>` + (label ? `<text x="${f(x)}" y="${f(ty + 58)}">${label}</text>` : '');
  const style = `style="--px:${f(12 * Math.cos(a))}px;--py:${f(12 * Math.sin(a))}px"`;
  return label ? `<a class="slice${i === 1 ? ' lit' : ''}" href="${to}" aria-label="${label}" ${style}>${inner}</a>` : `<g class="slice" aria-hidden="true" ${style}>${inner}</g>`;
}).join('\n        ');
const mark = (s) => `<svg viewBox="-160 -160 320 320" width="${s}" height="${s}" aria-hidden="true">${Array.from({ length: 8 }, (_, i) => `<path d="${R.slice(0, 0, i, 8, 150, 66, 8, 18)}" fill="${i === 1 ? 'var(--color-accent)' : 'var(--color-muted)'}" stroke="${i === 1 ? 'var(--color-accent)' : 'var(--color-muted)'}" stroke-width="16" stroke-linejoin="round"/>`).join('')}</svg>`;
const holds = [['App, file or folder', 'windows', 'Drop it on the ring, or pick it from a list.'], ['Website', 'globe', 'Paste an address. The site’s icon comes with it.'], ['Another ring', 'ring', 'Rest on the slice and a second ring opens around your pointer.'], ['Several things at once', 'layers', 'One slice for everything you open each morning.'], ['Key press', 'keyboard', 'Ctrl + Shift + T, or any other combination.'], ['Typed text', 'text', 'An address or a reply, typed where you were writing.'], ['Open windows, recent files', 'recent', 'Rings that fill themselves.']];
const icon = (n) => `<svg viewBox="0 0 24 24" aria-hidden="true"><path d="${R.icons[n]}"/></svg>`;
const qa = [['Will middle click still work?', 'Yes. Quick middle clicks and drags still reach your other apps. Only holding the button still opens the ring, and you can switch to a side button, Ctrl + right-click, or the keyboard.'],
  ['What leaves my PC?', 'Your rings and settings stay in a file on your PC. The app goes online for one thing: fetching the icon of a website you add.'],
  ['How do I remove it?', 'Turn off Start with Windows in Settings, quit from the tray icon and delete RingMenu.exe. Your settings are in %LOCALAPPDATA%\\RingMenu; delete that folder too.'],
  ['Anything it can’t do?', 'It can’t press keys in apps that run as administrator. Typed text is saved unencrypted, so keep passwords out of it.']];
const html = `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Ring Menu: your shortcuts, at your pointer</title>
<meta name="description" content="A free Windows app. Hold the middle mouse button and a ring of your shortcuts opens at the pointer. Point, let go, done.">
<meta property="og:title" content="Ring Menu">
<meta property="og:description" content="Hold the middle mouse button and a ring of your shortcuts opens at the pointer. Free for Windows.">
<meta property="og:type" content="website">
<meta property="og:image" content="${SITE}media/share.jpg">
<meta name="twitter:card" content="summary_large_image">
<meta name="theme-color" content="#0f1215">
<link rel="icon" href="media/icon.svg" type="image/svg+xml">
<link rel="preconnect" href="https://fonts.googleapis.com">
<link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Host+Grotesk:wght@400;500&family=Atkinson+Hyperlegible+Mono:wght@400;500&display=swap">
<link rel="stylesheet" href="site.css">
</head>
<body>
<header class="hero" id="top">
  <div class="bar"><a class="wordmark" href="#top">${mark(28)}Ring Menu</a><a href="#download">Download</a></div>
  <div class="pitch">
    <h1>Open anything, right at your pointer</h1>
    <p class="lead">Hold the middle mouse button, point at a shortcut, let go.</p>
    <div class="actions"><a class="btn btn--primary" href="download/RingMenu.exe" download>Download for Windows</a><a class="btn" href="#film">Watch the film</a></div>
  </div>
  <nav class="wheel" aria-label="On this page">
    <svg viewBox="-640 -640 1280 1280">
        ${slices}
    </svg>
  </nav>
</header>

<main>
<section class="film" id="film">
  <div class="container">
    <div class="head"><h2>See it in 36 seconds</h2></div>
    <figure>
      <video controls playsinline preload="metadata" poster="media/poster.jpg" width="2560" height="1440" aria-label="Ring Menu launch film"><source src="media/ring-menu-launch.mp4" type="video/mp4" media="(min-width: 1200px)"><source src="media/ring-menu-launch-1080.mp4" type="video/mp4"><a href="media/ring-menu-launch.mp4">Download the film</a></video>
      <figcaption>Animated for the launch, with sound. No spoken words.</figcaption>
    </figure>
  </div>
</section>

<section class="try" id="try">
  <div class="container">
    <div class="head">
      <h2>Try the ring here</h2>
      <p class="lead">Press and hold anywhere in the panel. Scroll while holding for volume.</p>
      <div class="switch" role="group" aria-label="Which ring to try">
        <button type="button" value="mine" aria-pressed="true" data-say="Your main ring. Hold, then rest on Work to open a second one.">My ring</button>
        <button type="button" value="browser" aria-pressed="false" data-say="The ring you get while a browser is in front.">Browser</button>
        <button type="button" value="autocad" aria-pressed="false" data-say="The ring you get while AutoCAD is in front.">AutoCAD</button>
      </div>
    </div>
    <div class="pad">
      <canvas id="ring" tabindex="0" role="application" aria-label="Try the ring. Press Enter to open it, arrow keys to move, Enter to choose, Escape to close."></canvas>
      <output id="said">Your main ring. Hold, then rest on Work to open a second one.</output>
      <noscript>This demo needs JavaScript. The film above shows the same thing.</noscript>
    </div>
  </div>
</section>

<section class="holds" id="holds">
  <div class="container">
    <div class="head"><h2>Twelve slices, seven kinds of shortcut</h2><p class="lead">Ready-made rings come with it for browsers, Office, AutoCAD, Premiere Pro, VS Code and more.</p></div>
    <ul class="index">
      ${holds.map(([t, i, d]) => `<li>${icon(i)}<h3>${t}</h3><p>${d}</p></li>`).join('\n      ')}
    </ul>
  </div>
</section>

<section class="setup" id="setup">
  <div class="container">
    <div class="head"><h2>Drag, drop, pick a colour</h2><p class="lead">Every ring and setting lives in one window.</p></div>
    <figure class="shot"><img src="media/settings.png" width="1482" height="990" loading="lazy" alt="The Ring Menu window. A ring of eight shortcuts on the left; on the right, settings for the mouse button, keyboard shortcut, theme, ring size and highlight colour."><figcaption>The app’s own window, on Windows 11.</figcaption></figure>
  </div>
</section>

<section class="questions" id="questions">
  <div class="container">
    <h2>Before you install</h2>
    <div>
      ${qa.map(([q, a], i) => `<details${i ? '' : ' open'}><summary>${q}${icon('plus')}</summary><p>${a}</p></details>`).join('\n      ')}
    </div>
  </div>
</section>

<section class="get" id="download">
  <div class="container">
    <div>
      <h2>One small file, nothing to install</h2>
      <p class="lead">Run it and the ring is ready. It waits in the system tray.</p>
      <a class="btn btn--primary" href="download/RingMenu.exe" download>Download RingMenu.exe</a>
    </div>
    <dl class="facts">
      <div><dt>Price</dt><dd>Free</dd></div>
      <div><dt>Runs on</dt><dd>Windows 11, and Windows 10 with .NET Framework 4.8</dd></div>
      <div><dt>Size</dt><dd class="measured">${kb} KB</dd></div>
      <div><dt>First start</dt><dd>The app isn’t code-signed yet, so Windows may show a “Windows protected your PC” notice. Check that the SHA-256 below matches your file before you choose to run it.</dd></div>
      <div><dt>SHA-256</dt><dd class="measured">${sha}</dd></div>
    </dl>
  </div>
</section>
</main>

<footer><div class="container"><strong>Ring Menu</strong><p>An independent app for Windows, not made by or connected with Microsoft or Autodesk. Windows and AutoCAD are trademarks of their owners.</p></div></footer>
<script src="ring.js"></script>
<script src="site.js"></script>
</body>
</html>
`;
fs.writeFileSync(root + 'index.html', html);
fs.mkdirSync(root + 'media', { recursive: true });
fs.writeFileSync(root + 'media/icon.svg', mark(64).replace('<svg ', '<svg xmlns="http://www.w3.org/2000/svg" ').replaceAll('var(--color-accent)', '#fcba3c').replaceAll('var(--color-muted)', '#7d8490'));
console.log('words', html.replace(/<(script|style|svg)[\s\S]*?<\/\1>/g, ' ').replace(/<[^>]+>/g, ' ').split(/\s+/).length);

// node tools/build-site.mjs   writes website/index.html. Run it again whenever the exe changes: the page prints its size and SHA-256.
import fs from 'node:fs'; import '../website/ring.js'; import { groups } from './rings.mjs'; import crypto from 'node:crypto'; import { fileURLToPath } from 'node:url';
const shot = fs.readFileSync(new URL('../website/media/settings.png', import.meta.url)), version = JSON.parse(fs.readFileSync(new URL('../website/update.json', import.meta.url), 'utf8')).version;
const linux = JSON.parse(fs.readFileSync(new URL('../website/update-linux.json', import.meta.url), 'utf8')); // tools/release-linux.mjs writes it
const R = globalThis.Ring, root = fileURLToPath(new URL('../website/', import.meta.url)), SITE = 'https://ring-menu.vercel.app/', GET = 'https://github.com/akshdeeps001/Ring-Menu/releases/latest/download/RingMenu.exe', // GitHub counts these; installed copies update from the site
   exe = fs.readFileSync(root + 'download/RingMenu.exe'), sha = crypto.createHash('sha256').update(exe).digest('hex'), kb = Math.round(exe.length / 1024);
const mark = (s) => `<svg viewBox="-160 -160 320 320" width="${s}" height="${s}" aria-hidden="true">${Array.from({ length: 8 }, (_, i) => `<path d="${R.slice(0, 0, i, 8, 150, 66, 8, 18)}" fill="${i === 1 ? 'var(--accent)' : '#7d8490'}" stroke="${i === 1 ? 'var(--accent)' : '#7d8490'}" stroke-width="16" stroke-linejoin="round"/>`).join('')}</svg>`;
const holds = [['App, file or folder', 'windows', 'Drop it on the ring, or pick it from a list.'], ['Website', 'globe', 'Paste an address. The site’s icon comes with it.'], ['Another ring', 'ring', 'Rest on the slice and a second ring opens around your pointer.'], ['Several things at once', 'layers', 'One slice for everything you open each morning.'], ['Key press', 'keyboard', 'Ctrl + Shift + T, or any other combination.'], ['Typed text', 'text', 'An address or a reply, typed where you were writing.'], ['Rings that fill themselves', 'recent', 'Open windows and recent files. On Windows also what you copied, the song that’s playing, timers and window layouts.']];
const icon = (n) => `<svg viewBox="0 0 24 24" aria-hidden="true"><path d="${R.icons[n]}"/></svg>`;
const qa = [['Will middle click still work?', 'Yes. Quick middle clicks and drags still reach your other apps. Only holding the button still opens the ring, and you can switch to a side button, Ctrl + right-click, or the keyboard.'],
  ['What leaves my PC?', 'Nothing, unless you ask for it. Your rings stay in a file on your PC, and what you copy is only kept in memory until the app closes. The app goes online to fetch the icon of a website you add and to ask this site once a day for a new version, which you can turn off. Searching or translating selected text opens the search or translation site with that text.'],
  ['How do I get updates?', 'They install themselves while you’re away from the PC, and your rings stay as they are. If you’d rather decide each time, choose Tell me first in Settings.'],
  ['Can I share a ring, or move to a new PC?', 'Yes, on Windows. Share gives you a link or a file, and your friend sees everything in the ring before adding it. For a new PC, save a backup in Settings, or pick a folder that OneDrive or Google Drive keeps in sync.'],
  ['How do I remove it?', 'Turn off Start with Windows in Settings, quit from the tray icon and delete RingMenu.exe. Your settings are in %LOCALAPPDATA%\\RingMenu; delete that folder too. On Linux, run <code>~/.local/bin/ring-menu --uninstall</code>; your settings stay in ~/.config/ring-menu.'],
  ['Anything it can’t do?', 'On Windows, it can’t press keys in apps that run as administrator. In a Linux session on Wayland, the ring opens with the keyboard only and can’t press keys in other apps. Typed text is saved unencrypted, so keep passwords out of it.']];
// Letters that can turn up one by one; screen readers get the plain words.
const letters = (text) => { let i = 0; return text.split(' ').map((w) => `<span class="word">${[...w].map((c) => `<span class="ltr" style="--i:${i++}">${c}</span>`).join('')}</span>`).join(' '); };
const spot = (name, inside = '') => `<div class="spot" data-spot="${name}" aria-hidden="true">${inside}</div>`;
// The six apps the page stops at. Order, colours and slices match stage.js; the keys are the ones the app's ready-made rings press.
const apps = [['Browsers', '#ffb52e', 'Find on page', ['Ctrl', 'F']], ['Excel', '#1fbf6b', 'Sum', ['Alt', '=']], ['AutoCAD', '#ff4b3e', 'Circle', ['CIRCLE', 'Enter']], ['VS Code', '#2aa8ff', 'Terminal', ['Ctrl', '`']], ['After Effects', '#a07bff', 'Easy ease', ['F9']], ['Premiere Pro', '#e06bff', 'Cut here', ['Ctrl', 'K']]];
const ready = [...fs.readFileSync(new URL('../RingMenu/src/ReadyRings.cs', import.meta.url), 'utf8').matchAll(/^\s+R\("([^"]*)"/gm)].map((m) => m[1]);
const more = groups.reduce((n, g) => n + g[2].length, 0);
const belt = (hide) => `<ul${hide ? ' aria-hidden="true"' : ''}>${ready.map((n) => `<li>${n}</li>`).join('')}</ul>`;
const paints = [['Gold', '#fcba3c'], ['Red', '#E5484D'], ['Orange', '#F76B15'], ['Green', '#30A46C'], ['Teal', '#0E9AA7'], ['Blue', '#3E63DD'], ['Purple', '#8E4EC6'], ['Pink', '#D6409F']];
const html = `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Ring Menu: your shortcuts, at your pointer</title>
<meta name="description" content="A free app for Windows and Linux. Hold the middle mouse button and a ring of your shortcuts opens at the pointer. Point, let go, done.">
<meta property="og:title" content="Ring Menu">
<meta property="og:description" content="Hold the middle mouse button and a ring of your shortcuts opens at the pointer. Free for Windows and Linux.">
<meta property="og:type" content="website">
<meta property="og:image" content="${SITE}media/share.jpg">
<meta name="twitter:card" content="summary_large_image">
<meta name="theme-color" content="#08090b">
<link rel="icon" href="media/icon.svg" type="image/svg+xml">
<link rel="preconnect" href="https://fonts.googleapis.com">
<link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Host+Grotesk:wght@400;500;600;700&family=Atkinson+Hyperlegible+Mono&display=swap">
<link rel="stylesheet" href="site.css">
<script>document.documentElement.classList.add('js')</script>
<script>
  window.va = window.va || function () { (window.vaq = window.vaq || []).push(arguments); };
</script>
<script defer src="/_vercel/insights/script.js"></script>
</head>
<body>
<canvas id="stage" aria-hidden="true"></canvas>
<header class="scene hero" id="top">
  <div class="bar"><a class="wordmark" href="#top">${mark(30)}Ring Menu</a><nav><a href="rings/">Rings</a><a href="#download">Download</a></nav></div>
  <div class="wrap">
    <div>
      <h1 aria-label="Open anything, right at your pointer"><span aria-hidden="true">${letters('Open anything, right at your pointer')}</span></h1>
      <p class="lead">Hold the middle mouse button, point at a shortcut, let go. Free for Windows and Linux.</p>
      <div class="actions"><a class="key key--main" id="get" href="${GET}">Download for Windows</a><a class="key" href="#film">Watch the film</a></div>
      <p class="downloads" id="downloads"></p>
    </div>
    ${spot('hero', `<noscript>${mark(420)}</noscript>`)}
  </div>
  <p class="hint"><svg viewBox="0 0 22 34" aria-hidden="true"><rect x="1" y="1" width="20" height="32" rx="10"/><rect class="wheel" x="9" y="7" width="4" height="9" rx="2"/></svg>Hold the middle button anywhere on this page</p>
</header>

<main>
<section class="scene film" id="film">
  <div class="wrap">
    <h2>See it in 36 seconds</h2>
    <div class="screen">
      ${spot('film')}
      <div class="tilt" data-rise>
        <video controls playsinline preload="none" poster="media/poster.jpg" width="2560" height="1440" aria-label="Ring Menu launch film. Animated, with sound and no spoken words."><source src="media/ring-menu-launch.mp4" type="video/mp4" media="(min-width: 1200px)"><source src="media/ring-menu-launch-1080.mp4" type="video/mp4"><a href="media/ring-menu-launch.mp4">Download the film</a></video>
        <button type="button" class="key key--main play" hidden>${icon('play')}Play with sound</button>
      </div>
    </div>
  </div>
</section>

<section class="scene try" id="try">
  <div class="pad">
    <canvas id="ring" tabindex="0" role="application" aria-label="Try the ring. Press Enter to open it, arrow keys to move, Enter to choose, Escape to close."></canvas>
    <output id="said">Your main ring. Hold, then rest on Work to open a second one.</output>
    <noscript>This demo needs JavaScript. The film above shows the same thing.</noscript>
  </div>
  <div class="head wrap">
    <div>
      <h2>Try the ring here</h2>
      <p class="lead">Press and hold anywhere. Scroll while holding for volume.</p>
    </div>
    <div class="switch" role="group" aria-label="Which ring to try">
      <button type="button" class="key" value="mine" aria-pressed="true" data-say="Your main ring. Hold, then rest on Work to open a second one.">My ring</button>
      <button type="button" class="key" value="browser" aria-pressed="false" data-say="The ring you get while a browser is in front.">Browser</button>
      <button type="button" class="key" value="autocad" aria-pressed="false" data-say="The ring you get while AutoCAD is in front.">AutoCAD</button>
    </div>
  </div>
</section>

<section class="scene apps" id="apps">
  <div class="washes" aria-hidden="true"><i class="on"></i><i></i></div>
  <div class="pin">
    <div class="wrap">
      <div class="words">
        <h2>The ring changes with the app in front</h2>
        <ol>
          ${apps.map(([name, hue, does, keys], i) => `<li${i ? '' : ' class="on"'} data-hue="${hue}" style="--of:${hue}"><h3 aria-label="${name}"><span aria-hidden="true">${letters(name)}</span></h3><p class="does">${does}<span class="keys">${keys.map((k, n) => `<kbd style="--k:${n}">${k}</kbd>`).join('')}</span></p></li>`).join('\n          ')}
        </ol>
      </div>
      ${spot('apps')}
    </div>
    <div class="names"><p>${ready.length} ready-made rings come with it. <a href="rings/">Browse ${more} more to add</a></p><div class="belt">${belt()}${belt(true)}</div></div>
  </div>
</section>

<section class="scene holds" id="holds">
  <div class="wrap">
    <div class="side">${spot('holds')}</div>
    <div>
      <h2>A slice can be almost anything</h2>
      <ul>
        ${holds.map(([t, i, d], n) => `<li class="kind${n ? '' : ' on'}"><h3>${icon(i)}${t}</h3><p>${d}</p></li>`).join('\n        ')}
      </ul>
    </div>
  </div>
</section>

<section class="scene setup" id="setup">
  <div class="top wrap">
    <div>
      <h2>Make it yours</h2>
      <p class="lead">Drag, drop, pick a colour. Up to twelve slices on every ring.</p>
      <form class="dial">
        <div><label for="count">Slices <output id="counted">8</output></label><input type="range" id="count" min="3" max="12" value="8" style="--at:56%"></div>
        <fieldset><legend>Colour</legend><div class="paints">${paints.map(([n, c], i) => `<button type="button" style="--c:${c}" value="${c}" aria-label="${n}" title="${n}" aria-pressed="${!i}"></button>`).join('')}</div></fieldset>
      </form>
    </div>
    ${spot('yours')}
  </div>
  <div class="wrap">
    <figure class="shot"><img data-rise src="media/settings.png" width="${shot.readUInt32BE(16)}" height="${shot.readUInt32BE(20)}" loading="lazy" alt="The Ring Menu window. A ring of eight shortcuts on the left; on the right, settings for the mouse button, keyboard shortcut, theme, ring size, highlight colour and updates."><figcaption>Every ring and setting lives in this one window.</figcaption></figure>
  </div>
</section>

<section class="scene questions" id="questions">
  <div class="wrap">
    <h2>Before you install</h2>
    <div>
      ${qa.map(([q, a], i) => `<details${i ? '' : ' open'}><summary>${q}${icon('plus')}</summary><p>${a}</p></details>`).join('\n      ')}
    </div>
  </div>
</section>

<section class="scene get" id="download">
  <div class="wrap">
    ${spot('download')}
    <h2>Ring Menu</h2>
    <p class="lead">One small file. Run it and the ring is ready.</p>
    <div class="actions"><a class="key key--main" href="${GET}">Download for Windows</a><a class="key" href="#linux">Get it for Linux</a></div>
    <dl class="facts">
      <div><dt>Price</dt><dd>Free</dd></div>
      <div><dt>Version</dt><dd>${version}, ${kb} KB</dd></div>
      <div class="wide"><dt>Runs on</dt><dd>Windows 11, and Windows 10 with .NET Framework 4.8</dd></div>
      <div class="wide"><dt>First start</dt><dd>The app isn’t code-signed yet, so Windows may show a “Windows protected your PC” notice. Check that the SHA-256 matches your file before you choose to run it.</dd></div>
      <div class="wide"><dt>SHA-256</dt><dd class="sum">${sha}</dd></div>
    </dl>
    <div class="linux" id="linux">
      <h3>On Linux</h3>
      <p>Paste this into a terminal. It checks the download, adds Ring Menu to your app menu and starts it. No root needed.</p>
      <div class="cmd"><code id="cmd">curl -fsSL ${SITE}install.sh | sh</code><button type="button" class="key" id="copy" hidden>Copy</button></div>
      <dl class="facts">
        <div><dt>Version</dt><dd>${linux.version}, ${Math.round(linux.size / 1024)} KB</dd></div>
        <div><dt>The script</dt><dd><a href="install.sh">Read it first</a></dd></div>
        <div class="wide"><dt>Runs on</dt><dd>Tested on Ubuntu, Debian, Fedora and Arch. Other desktops with Python 3.8 and GTK 3 should work too.</dd></div>
        <div class="wide"><dt>X11 sessions</dt><dd>The held mouse button, app rings, key presses and typed text work as they do on Windows.</dd></div>
        <div class="wide"><dt>Wayland sessions</dt><dd>The ring opens with a keyboard shortcut. Wayland keeps apps apart, so the held mouse button, app rings, key presses, typed text and open windows don’t work there.</dd></div>
      </dl>
    </div>
  </div>
</section>
</main>

<footer><p class="wrap">An independent app for Windows and Linux, not made by or connected with Microsoft, Autodesk, Adobe or any other company named here. App names are trademarks of their owners. <a href="feedback/">Send feedback</a></p></footer>
<canvas id="anywhere" aria-hidden="true" hidden></canvas>
<script src="ring.js"></script>
<script src="engine.js"></script>
<script src="warm.js"></script>
<script src="stage.js"></script>
<script src="site.js"></script>
<script src="page.js"></script>
<script src="downloads.js"></script>
</body>
</html>
`;
fs.writeFileSync(root + 'index.html', html);
fs.mkdirSync(root + 'media', { recursive: true });
fs.writeFileSync(root + 'media/icon.svg', mark(64).replace('<svg ', '<svg xmlns="http://www.w3.org/2000/svg" ').replaceAll('var(--accent)', '#fcba3c'));
console.log('words', html.replace(/<(script|style|svg)[\s\S]*?<\/\1>/g, ' ').replace(/<[^>]+>/g, ' ').split(/\s+/).length);

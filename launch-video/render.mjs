// node render.mjs   renders the film to website/media: 2560 x 1440 and 1920 x 1080, both at 60 frames a second (Chrome or Edge must be installed; takes about ten minutes)
// node render.mjs sound | picture | join   does one step on its own, so a change to the sound does not need the picture again; parts are kept in launch-video/parts
import { serve, chrome } from './chrome.mjs'; import fs from 'node:fs'; import path from 'node:path'; import { fileURLToPath } from 'node:url';
const here = path.dirname(fileURLToPath(import.meta.url)), root = path.resolve(here, '..'), media = path.join(root, 'website/media'), tmp = path.join(here, 'parts'), FPS = 60, FRAMES = 36 * FPS, PARTS = 2, step = process.argv[2], does = (x) => !step || step === x;
const OUT = [{ h: 1440, codec: 'avc1.640033', bitrate: 9.5e6, name: 'ring-menu-launch.mp4' }, { h: 1080, codec: 'avc1.64002a', bitrate: 5e6, name: 'ring-menu-launch-1080.mp4' }];
fs.mkdirSync(media, { recursive: true }); fs.mkdirSync(tmp, { recursive: true });
const s = await serve(root, 0, (u, b) => fs.writeFileSync(path.join(/\.(mp4|jpg|png)$/.test(u) ? media : tmp, path.basename(u)), b)), url = `http://127.0.0.1:${s.port}/launch-video/`, t0 = Date.now(), secs = () => Math.round((Date.now() - t0) / 1000) + 's';
const page = async (job) => { const c = await chrome(), tick = setInterval(() => console.log(secs(), c.logs.at(-1) || 'starting'), 60000); try { await c.goto(url); return await c.run(job); } catch (e) { console.log(c.logs.slice(-5).join('\n')); throw e; } finally { clearInterval(tick); await c.close(); } };
const cuts = Array.from({ length: PARTS + 1 }, (_, i) => Math.round(FRAMES * i / PARTS / 120) * 120); cuts[PARTS] = FRAMES;
if (does('sound')) console.log(await page(`(async()=>{ const buf = await renderSound(), a = await encodeSound(buf); await put('a.part', pack(a)); let peak = 0; for (const ch of [0, 1]) for (const x of buf.getChannelData(ch)) peak = Math.max(peak, Math.abs(x)); await still(Film.time(19.75), 'poster.jpg', 'image/jpeg', 0.88); await still(Film.time(72), 'share.jpg', 'image/jpeg', 0.88); return 'sound peak ' + peak.toFixed(2); })()`), secs());
if (does('picture')) await Promise.all(cuts.slice(0, -1).map((a, i) => page(`(async()=>{ await ready; const p = await encodePart(cv, draw, ${a}, ${cuts[i + 1]}, ${FPS}, ${JSON.stringify(OUT)}); for (let k = 0; k < p.length; k++) await put('v${i}-' + k + '.part', pack(p[k])); })()`)));
console.log('picture', secs());
if (does('join')) console.log(await page(`(async()=>{ const get = async (n) => unpack(await (await fetch('parts/' + n + '.part')).arrayBuffer()), a = { ...await get('a'), scale: 48000, delta: 1024, bitrate: 192000 }, out = ${JSON.stringify(OUT)}, said = [];
  for (let k = 0; k < out.length; k++) { const parts = []; for (let i = 0; i < ${PARTS}; i++) parts.push(await get('v' + i + '-' + k)); if (parts.some((p) => String(p.config) !== String(parts[0].config))) throw new Error('parts differ');
    const f = mp4({ samples: parts.flatMap((p) => p.samples), config: parts[0].config, scale: ${FPS * 256}, delta: 256, w: out[k].h * 16 / 9, h: out[k].h }, a); await put(out[k].name, f); said.push(out[k].name + ' ' + (f.size / 1e6).toFixed(1) + ' MB'); }
  return said.join(', '); })()`));
s.server.close(); if (!step) fs.rmSync(tmp, { recursive: true, force: true }); console.log('done in', secs());

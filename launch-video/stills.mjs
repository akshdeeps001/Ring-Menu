// node stills.mjs <outdir> <beat> <beat> ...   a contact sheet of the film; times are in beats (128 a minute)
import { serve, chrome } from './chrome.mjs'; import fs from 'node:fs'; import path from 'node:path'; import { fileURLToPath } from 'node:url';
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..'), [dir, ...beats] = process.argv.slice(2), t0 = Date.now(), name = process.env.SHEET || 'sheet.png', cols = +process.env.COLS || 4;
const s = await serve(root, 0, (u, b) => fs.writeFileSync(path.join(dir, path.basename(u)), b)), c = await chrome();
try { await c.goto(`http://127.0.0.1:${s.port}/launch-video/?h=${process.env.H || 720}`); await c.run(`sheet([${beats.join()}].map(Film.time), ${cols}, '${name}')`); console.log(name, Date.now() - t0, 'ms'); } finally { if (c.logs.length) console.log(c.logs.join('\n').slice(0, 3000)); await c.close(); s.server.close(); }

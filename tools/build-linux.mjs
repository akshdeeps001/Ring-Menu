// node tools/build-linux.mjs   writes linux/ring-menu: the whole Linux app as one file that Python runs. Needs nothing but Node.
import fs from 'node:fs'; import zlib from 'node:zlib'; import path from 'node:path'; import '../website/ring.js'; import { fileURLToPath } from 'node:url';
const root = fileURLToPath(new URL('..', import.meta.url)), src = path.join(root, 'linux', 'ringmenu');
const text = (f) => fs.readFileSync(f, 'utf8').replaceAll('\r\n', '\n');
export const linuxVersion = (dir = src) => /^VERSION = '([\d.]+)'/m.exec(text(path.join(dir, '__init__.py')))[1];

// A plain zip with fixed dates, so the same code always gives the same file.
function zip(files, before) {
  const parts = [before], list = []; let at = before.length;
  for (const [name, data] of files) {
    const n = Buffer.from(name), z = zlib.deflateRawSync(data, { level: 9 }), h = Buffer.alloc(26);
    h.writeUInt16LE(20, 0); h.writeUInt16LE(0x800, 2); h.writeUInt16LE(8, 4); h.writeUInt16LE(0, 6); h.writeUInt16LE(0x21 | (46 << 9), 8);
    h.writeUInt32LE(zlib.crc32(data), 10); h.writeUInt32LE(z.length, 14); h.writeUInt32LE(data.length, 18); h.writeUInt16LE(n.length, 22);
    const c = Buffer.alloc(46); c.writeUInt32LE(0x02014b50, 0); c.writeUInt16LE(20, 4); h.copy(c, 6); c.writeUInt32LE(at, 42);
    const local = Buffer.concat([Buffer.from([0x50, 0x4b, 3, 4]), h, n, z]); parts.push(local); list.push(c, n); at += local.length;
  }
  const dir = Buffer.concat(list), end = Buffer.alloc(22); end.writeUInt32LE(0x06054b50, 0); end.writeUInt16LE(files.length, 8); end.writeUInt16LE(files.length, 10); end.writeUInt32LE(dir.length, 12); end.writeUInt32LE(at, 16);
  return Buffer.concat([...parts, dir, end]);
}

export function build(edit = (name, s) => s) {
  const files = fs.readdirSync(src).filter((f) => f.endsWith('.py')).sort().map((f) => ['ringmenu/' + f, Buffer.from(edit(f, text(path.join(src, f))))]);
  files.push(['ringmenu/data.json', Buffer.from(JSON.stringify({ icons: globalThis.Ring.icons, icon: text(path.join(root, 'website', 'media', 'icon.svg')) }))]);
  files.unshift(['__main__.py', Buffer.from('import sys\n\nfrom ringmenu.start import main\n\nsys.exit(main())\n')]);
  return zip(files, Buffer.from('#!/usr/bin/python3\n'));      // the system's own Python: that is the one with GTK
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const out = path.resolve(process.argv[2] ?? path.join(root, 'linux', 'ring-menu')), b = build((f, s) => process.env.RM_VERSION && f === '__init__.py' ? s.replace(/^VERSION = .*/m, `VERSION = '${process.env.RM_VERSION}'`) : s);
  fs.writeFileSync(out, b, { mode: 0o755 }); console.log(`${out}: version ${process.env.RM_VERSION ?? linuxVersion()}, ${(b.length / 1024).toFixed(0)} KB`);
}

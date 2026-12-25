// node tools/release-linux.mjs "What is new" "Another change"   after raising VERSION in linux/ringmenu/__init__.py
// Builds the Linux app, copies it to the site with its installer, and writes website/update-linux.json, signed with the same key as the Windows one (see release.mjs).
import fs from 'node:fs'; import path from 'node:path'; import crypto from 'node:crypto'; import { execFileSync } from 'node:child_process'; import { fileURLToPath } from 'node:url';
import { KEY, modulus } from './release.mjs'; import { build, linuxVersion } from './build-linux.mjs';
export const linuxText = (r) => ['RingMenu for Linux', r.version, r.size, r.sha256, ...r.notes].join('\n');
export function releaseLinux(file, version, notes, pem) {
  if (!/^\d+\.\d+(\.\d+)?$/.test(version) || notes.some((n) => /[\r\n]/.test(n) || !n.trim())) throw new Error('a version like 2.4 and one-line notes are needed');
  const r = { version, size: file.length, sha256: crypto.createHash('sha256').update(file).digest('hex'), notes };
  return { ...r, signature: crypto.sign('sha256', Buffer.from(linuxText(r)), pem).toString('base64') };
}
export const installer = (root, sha, version = linuxVersion()) => fs.readFileSync(path.join(root, 'linux', 'install.sh'), 'utf8').replaceAll('\r\n', '\n').replace('@SHA256@', sha).replace('@VERSION@', version);

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const root = fileURLToPath(new URL('..', import.meta.url)), site = path.join(root, 'website'), feed = path.join(site, 'update-linux.json'), notes = process.argv.slice(2);
  if (!notes.length) throw new Error('say what is new: node tools/release-linux.mjs "What is new"');
  const pem = fs.readFileSync(KEY, 'utf8'); if (!fs.readFileSync(path.join(root, 'linux', 'ringmenu', 'updater.py'), 'utf8').includes(modulus(pem))) throw new Error('this key is not the one the app trusts');
  const version = linuxVersion(), before = fs.existsSync(feed) ? JSON.parse(fs.readFileSync(feed, 'utf8')).version : '0.0', n = (v) => v.split('.').concat(0).slice(0, 3).reduce((a, x) => a * 1000 + +x, 0);
  if (n(version) <= n(before)) throw new Error(`the site already has ${before}; raise VERSION in linux/ringmenu/__init__.py above it`);
  const file = build(), r = releaseLinux(file, version, notes, pem);
  fs.writeFileSync(path.join(site, 'download', 'ring-menu'), file); fs.writeFileSync(path.join(site, 'install.sh'), installer(root, r.sha256)); fs.writeFileSync(feed, JSON.stringify(r, null, 2) + '\n');
  execFileSync(process.execPath, [path.join(root, 'tools', 'build-site.mjs')], { stdio: 'inherit' }); console.log('Ready to publish Linux version ' + version + '. Commit and push.');
}

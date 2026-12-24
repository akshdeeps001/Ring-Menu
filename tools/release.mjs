// node tools/release.mjs "What is new" "Another change"   after building RingMenu\RingMenu.exe with a higher AssemblyVersion
// Copies the exe to the site and writes website/update.json, signed, which is what tells installed copies about it. Then commit and push.
// The private key is not in this repository: it is in .ring-menu\signing-key.pem in your user folder. Keep a copy somewhere safe.
// Without it, installed copies can't be updated any more; anyone who gets it can sign updates.
import fs from 'node:fs'; import os from 'node:os'; import path from 'node:path'; import crypto from 'node:crypto'; import { execFileSync } from 'node:child_process'; import { fileURLToPath } from 'node:url';
export const KEY = path.join(os.homedir(), '.ring-menu', 'signing-key.pem');
export const text = (r) => ['RingMenu', r.version, r.size, r.sha256, ...r.notes].join('\n');
export function release(exe, version, notes, pem) {
  if (!/^\d+\.\d+(\.\d+)?$/.test(version) || notes.some((n) => /[\r\n]/.test(n) || !n.trim())) throw new Error('a version like 2.4 and one-line notes are needed');
  const r = { version, size: exe.length, sha256: crypto.createHash('sha256').update(exe).digest('hex'), notes };
  return { ...r, signature: crypto.sign('sha256', Buffer.from(text(r)), pem).toString('base64') };
}
// The number .NET keeps in the exe, as 2.4 or 2.4.1.
export const versionOf = (file) => execFileSync('powershell', ['-NoProfile', '-Command', '$v = [Reflection.AssemblyName]::GetAssemblyName($env:EXE).Version; if ($v.Build -gt 0) { $v.ToString(3) } else { $v.ToString(2) }'], { env: { ...process.env, EXE: file } }).toString().trim();
// The public half, as it stands in RingMenu/src/Updater.cs.
export const modulus = (pem) => Buffer.from(crypto.createPublicKey(pem).export({ format: 'jwk' }).n, 'base64url').toString('base64');

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const root = fileURLToPath(new URL('..', import.meta.url)), exe = path.join(root, 'RingMenu', 'RingMenu.exe'), feed = path.join(root, 'website', 'update.json'), notes = process.argv.slice(2);
  if (!notes.length) throw new Error('say what is new: node tools/release.mjs "What is new"');
  const pem = fs.readFileSync(KEY, 'utf8'); if (!fs.readFileSync(path.join(root, 'RingMenu', 'src', 'Updater.cs'), 'utf8').includes(modulus(pem))) throw new Error('this key is not the one the app trusts');
  const version = versionOf(exe), before = fs.existsSync(feed) ? JSON.parse(fs.readFileSync(feed, 'utf8')).version : '0.0', n = (v) => v.split('.').concat(0).slice(0, 3).reduce((a, x) => a * 1000 + +x, 0);
  if (n(version) <= n(before)) throw new Error(`the site already has ${before}; raise AssemblyVersion in App.cs above it and build again`);
  const bytes = fs.readFileSync(exe); fs.writeFileSync(path.join(root, 'website', 'download', 'RingMenu.exe'), bytes); fs.writeFileSync(feed, JSON.stringify(release(bytes, version, notes, pem), null, 2) + '\n');
  execFileSync(process.execPath, [path.join(root, 'tools', 'build-site.mjs')], { stdio: 'inherit' }); console.log('Ready to publish version ' + version + '. Commit and push.');
}

// Small helpers: a static server and a headless Chrome driven over its DevTools port. No packages needed.
import http from 'node:http'; import fs from 'node:fs'; import path from 'node:path'; import os from 'node:os'; import { spawn } from 'node:child_process';
const types = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.mjs': 'text/javascript', '.css': 'text/css', '.png': 'image/png', '.jpg': 'image/jpeg', '.svg': 'image/svg+xml', '.mp4': 'video/mp4', '.ico': 'image/x-icon', '.exe': 'application/octet-stream', '.vtt': 'text/vtt' };
export function serve(root, port = 0, onPut) {
  root = path.resolve(root);
  const server = http.createServer((q, s) => {
    const url = decodeURIComponent(new URL(q.url, 'http://x').pathname);
    if (q.method === 'PUT' && onPut) { const c = []; q.on('data', (d) => c.push(d)); q.on('end', () => { onPut(url, Buffer.concat(c)); s.end('ok'); }); return; }
    let f = path.join(root, url); if (url.endsWith('/')) f = path.join(f, 'index.html');
    if (!f.startsWith(root) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { s.statusCode = 404; return s.end('not found'); }
    const size = fs.statSync(f).size, h = { 'content-type': types[path.extname(f)] || 'application/octet-stream', 'accept-ranges': 'bytes', 'cache-control': 'no-store' }, r = /bytes=(\d*)-(\d*)/.exec(q.headers.range || '');
    if (r) { const a = r[1] ? +r[1] : size - +r[2], b = r[1] && r[2] ? Math.min(+r[2], size - 1) : size - 1; s.writeHead(206, { ...h, 'content-range': `bytes ${a}-${b}/${size}`, 'content-length': b - a + 1 }); return fs.createReadStream(f, { start: a, end: b }).pipe(s); }
    s.writeHead(200, { ...h, 'content-length': size }); fs.createReadStream(f).pipe(s);
  });
  return new Promise((ok) => server.listen(port, '127.0.0.1', () => ok({ server, port: server.address().port })));
}
export async function chrome(width = 1920, height = 1080) {
  const exe = ['C:/Program Files/Google/Chrome/Application/chrome.exe', 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find((f) => fs.existsSync(f));
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'ringvid-'));
  const p = spawn(exe, ['--headless=new', '--remote-debugging-port=0', `--user-data-dir=${dir}`, `--window-size=${width},${height}`, '--no-first-run', '--hide-scrollbars', '--mute-audio', 'about:blank'], { stdio: ['ignore', 'ignore', 'pipe'] });
  const port = await new Promise((ok, no) => { let b = ''; p.stderr.on('data', (d) => { b += d; const m = /127\.0\.0\.1:(\d+)/.exec(b); if (m) ok(m[1]); }); setTimeout(() => no(new Error('browser did not start')), 15000); });
  const page = (await (await fetch(`http://127.0.0.1:${port}/json`)).json()).find((x) => x.type === 'page');
  const ws = new WebSocket(page.webSocketDebuggerUrl); await new Promise((ok) => (ws.onopen = ok));
  let id = 0; const wait = new Map(), logs = [], on = {};
  ws.onmessage = (e) => { const m = JSON.parse(e.data); if (m.id) { const w = wait.get(m.id); wait.delete(m.id); m.error ? w[1](new Error(m.error.message)) : w[0](m.result); } else { if (m.method === 'Runtime.exceptionThrown') logs.push('EXC ' + (m.params.exceptionDetails.exception?.description || m.params.exceptionDetails.text)); if (m.method === 'Runtime.consoleAPICalled') logs.push(m.params.args.map((a) => a.value ?? a.description).join(' ')); on[m.method]?.(m.params); } };
  const send = (method, params = {}) => new Promise((ok, no) => { wait.set(++id, [ok, no]); ws.send(JSON.stringify({ id, method, params })); });
  await send('Runtime.enable'); await send('Page.enable');
  const run = async (expression) => { const r = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }); if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description || r.exceptionDetails.text); return r.result.value; };
  const goto = async (url) => { const loaded = new Promise((ok) => (on['Page.loadEventFired'] = ok)); await send('Page.navigate', { url }); await loaded; };
  const close = async () => { try { await send('Browser.close'); } catch {} p.kill(); await new Promise((r) => setTimeout(r, 400)); try { fs.rmSync(dir, { recursive: true, force: true }); } catch {} };
  return { send, run, goto, close, logs };
}

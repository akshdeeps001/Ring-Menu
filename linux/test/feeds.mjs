// node linux/test/feeds.mjs OUT   makes a throwaway key and local "sites" with updates signed by it, for test.py
import fs from 'node:fs'; import path from 'node:path'; import crypto from 'node:crypto'; import { build } from '../../tools/build-linux.mjs'; import { releaseLinux, installer } from '../../tools/release-linux.mjs'; import { fileURLToPath } from 'node:url';
const out = process.argv[2], root = fileURLToPath(new URL('../..', import.meta.url));
const pair = () => crypto.generateKeyPairSync('rsa', { modulusLength: 3072 }).privateKey, key = pair(), n = Buffer.from(crypto.createPublicKey(key).export({ format: 'jwk' }).n, 'base64url').toString('base64');
const make = (version, broken) => build((f, s) => f === '__init__.py' ? s.replace(/^VERSION = .*/m, `VERSION = '${version}'`).replace(/^SITE = .*/m, "import os\nSITE = os.environ.get('TEST_SITE', 'http://127.0.0.1:1/')")
  : f === 'updater.py' ? s.replace(/b64decode\('[^']+'\)/, `b64decode('${n}')`) : broken && f === 'app.py' ? 'raise SystemExit(5)\n' : s);
const put = (name, data) => { fs.mkdirSync(path.dirname(path.join(out, name)), { recursive: true }); fs.writeFileSync(path.join(out, name), data, { mode: 0o755 }); };
const site = (name, app, feed) => { put(name + '/download/ring-menu', app); put(name + '/update-linux.json', JSON.stringify(feed)); };
const v1 = make('1.0'), v2 = make('9.1'), bad = make('9.2', true), good = releaseLinux(v2, '9.1', ['Faster', 'Notes with ünïcode'], key);
put('v1/ring-menu', v1); site('good', v2, good); site('broken', bad, releaseLinux(bad, '9.2', ['Broken'], key)); site('forged', v2, releaseLinux(v2, '9.1', ['Forged'], pair()));
site('edited', v2, { ...good, notes: ['Edited'] }); site('swapped', bad, good); site('same', v1, releaseLinux(v1, '1.0', ['Same'], key));
const real = build(); put('install/download/ring-menu', real); put('install/install.sh', installer(root, crypto.createHash('sha256').update(real).digest('hex'))); put('install-bad/download/ring-menu', v2); put('install-bad/install.sh', installer(root, crypto.createHash('sha256').update(real).digest('hex')));
put('app/ring-menu', real);

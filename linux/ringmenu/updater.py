"""Looks for a newer version once a day, then installs it while nobody is using the ring, or says that it is there."""
import base64
import hashlib
import json
import os
import re
import select
import shutil
import ssl
import subprocess
import threading
import time
import urllib.error
import urllib.request
import zipfile

from gi.repository import GLib

from . import SITE, VERSION
from .model import program

KEY = int.from_bytes(base64.b64decode('tRqX9N6bRtZkRzWBpAXEAPG/zr36mRTNOsNoJ7l8Mnz3Z2nfEXMUyHVbhpM/ePp/6XD5qTsqKUr2z+WsZ7Ufp1cCIbEV0vNsCuyBDGlEk4p9yN/nXAb/+QayylrjKLtVzehBrLe0031MGqLtwKu9fWWbToTZfVEfXvZNBhTHh9ghQdrs78aKOQgsg2aiWOLfPL9Xt7Bcu3zQyOFAdcrYQJtbt71nBUPFluO3ddS2JIkpJWsj4AQ8u/fcv7coIT+yCakf7lxBkvkyhoupKlrHUYRh58j6t0xaSbo5mhsare2EbrC1ODRYq+bsRq2hx+JmKaH5VgochNkUtdMtUI/UNLd1BV/K39gVcirw2QFFek9yZ9S+J35KqyJlC0P+JiwFWm7bv4DKvd32AVbehoBn7iQ3/rxLhnHiBX37Vw1glwSIjU73Y2pa+IVwXTi/rvPzcOLgfcMs0M5IhSlBbo7FARFzEWFmOBIDvYgEOOvrZQIyrQuDVBixp747uI2cGg5d'), 'big')
NEWS, FAILED, READY = 'RINGMENU_UPDATED', 'RINGMENU_UPDATE_FAILED', 'RINGMENU_READY_FD'
MAX = 8 * 1024 * 1024


def number(v):
    return tuple(int(x) for x in (v.split('.') + ['0', '0'])[:3])


def signed_by_us(data, signature, key=KEY):
    """RSA with SHA-256, PKCS #1 v1.5. The whole block is compared, so nothing can hide in the padding."""
    size = (key.bit_length() + 7) // 8
    s = base64.b64decode(signature or '', validate=True)
    if len(s) != size or int.from_bytes(s, 'big') >= key:
        return False
    kind = bytes.fromhex('3031300d060960864801650304020105000420')
    tail = kind + hashlib.sha256(data).digest()
    return pow(int.from_bytes(s, 'big'), 65537, key).to_bytes(size, 'big') == b'\0\1' + b'\xff' * (size - len(tail) - 3) + b'\0' + tail


class Release:
    def __init__(self, raw, key=KEY):
        """Only the holder of the private key can make a release this accepts, whatever happens to the site."""
        d = json.loads(raw.decode('utf-8'))
        self.version, self.size, self.sha256, self.notes = d['version'], d['size'], d['sha256'], d.get('notes') or []
        if not signed_by_us('\n'.join(['RingMenu for Linux', self.version, str(self.size), self.sha256] + self.notes).encode('utf-8'), d.get('signature'), key):
            raise ValueError("The update isn't signed by Ring Menu's maker.")
        self.number = number(self.version)

    news = property(lambda s: '\n'.join(s.notes))


def download(url, limit):
    with urllib.request.urlopen(urllib.request.Request(url, headers={'User-Agent': 'RingMenu'}), timeout=15, context=ssl.create_default_context()) as r:
        data = r.read(limit + 1)
    if len(data) > limit:
        raise ValueError('The file is too large.')
    return data


def version_in(path):
    with zipfile.ZipFile(path) as z:
        return re.search(r"^VERSION = '([\d.]+)'", z.read('ringmenu/__init__.py').decode('utf-8'), re.M).group(1)


def remove(path):
    try:
        os.remove(path)
    except OSError:
        pass


class Updater:
    site = SITE

    def __init__(self, core):
        self.core, self.exe = core, program()
        self.fresh, self.old = self.exe + '.new', self.exe + '.old'
        self.found, self.status, self.changed = None, '', []          # changed: who wants to know
        self.busy = self.downloaded = self.wanted = False
        self.told, self.next = None, time.time() + 15

    def start(self):
        GLib.timeout_add_seconds(20, self._tick)

    def _say(self, status):
        self.status = status
        for f in list(self.changed):
            f()

    def _tick(self):
        if not self.busy:
            mode = self.core.config.updates
            if mode == 'auto' and self.downloaded and self.core.quiet() and self.core.idle() >= 30:
                self._install()
            elif mode != 'off' and time.time() >= self.next:
                self.check(False)
        return True

    @staticmethod
    def _work(job, done):
        def run():
            result = problem = None
            try:
                result = job()
            except Exception as e:        # anything odd in what the site sent must only end this check
                problem = e
            GLib.idle_add(done, result, problem)
        threading.Thread(target=run, daemon=True).start()

    def check(self, by_hand):
        if self.busy:
            return
        self.busy, self.next = True, time.time() + 24 * 3600
        if by_hand:
            self._say('Checking for updates')
        self._work(lambda: Release(download(self.site + 'update-linux.json', 64 * 1024)), lambda r, problem: self._checked(r, problem, by_hand))

    def _checked(self, r, problem, by_hand):
        self.busy = False
        if problem:
            self.next = time.time() + 3600
            if by_hand:
                self._say("Couldn't reach the update site. Check your connection and try again." if isinstance(problem, OSError) else "The update couldn't be checked. " + str(problem))
            return
        if r.number <= number(VERSION):
            if not self.downloaded:
                self.found = None
            self._say('You have the newest version.' if by_hand else '')
            return
        if not by_hand and r.version == self.core.config.skip_update:      # it wouldn't start here last time
            return
        if not self.found or self.found.version != r.version:
            self.downloaded = False
        self.found = r
        self._say('Version ' + r.version + ' is ready.')
        if self.core.config.updates == 'auto' and self.can_replace():
            if not self.downloaded:
                self._fetch(False)
        elif not by_hand and self.told != r.version:
            self.told = r.version
            self.core.notices.show('Version ' + r.version + " is ready. Click to see what's new.", self.core.show_settings)

    def _fetch(self, now):
        self.wanted |= now
        if self.busy:
            return
        self.busy, r = True, self.found
        if now:
            self._say('Downloading version ' + r.version)

        def job():
            data = download(self.site + 'download/ring-menu', MAX)
            if len(data) != r.size or hashlib.sha256(data).hexdigest() != r.sha256.lower():
                raise ValueError("The download doesn't match the signed version.")
            with open(self.fresh, 'wb') as f:
                f.write(data)
            os.chmod(self.fresh, 0o755)
            if number(version_in(self.fresh)) != r.number:
                raise ValueError('The download is a different version.')

        def done(_, problem):
            now, self.busy, self.wanted = self.wanted, False, False
            if problem:
                remove(self.fresh)
                self.next = time.time() + 3600
                self._say("The update didn't download. " + str(problem))
                return
            self.downloaded = True
            if now:
                self._install()
            else:
                self._say('Version ' + r.version + ' is ready.')
        self._work(job, done)

    def update_now(self):
        """The user asked for it: fetch it if needed, then restart into it."""
        if not self.found:
            return
        if not self.can_replace():
            self.core.open_site()
            return
        self.core.config.skip_update = None
        if self.downloaded:
            self._install()
        else:
            self._fetch(True)

    def can_replace(self):
        return os.path.isfile(self.exe) and os.access(os.path.dirname(self.exe), os.W_OK)

    def _install(self):
        try:
            shutil.copy2(self.exe, self.old)
            os.replace(self.fresh, self.exe)       # one step, so there is always a working program at that path
        except OSError as e:
            self.downloaded, self.next = False, time.time() + 3600
            self._say("The update couldn't be installed. " + (e.strerror or str(e)))
            return
        self.core.restart_into = self.found
        self.core.quit()

    def hand_over(self, r):
        """Runs in the old version after it has let go of the mouse, the hotkey and the tray. If the new one doesn't come up, the old one returns."""
        started, p = False, None
        read, write = os.pipe()
        try:
            p = self._run({NEWS: r.news or '-', READY: str(write)}, (write,))
            os.close(write)
            started = bool(select.select([read], [], [], 20)[0]) and os.read(read, 1) == b'1'
        except OSError:
            pass
        if started:
            return
        if p and p.poll() is None:
            p.kill()
            p.wait()
        os.replace(self.old, self.exe)
        self._run({FAILED: r.version})

    def _run(self, env, fds=()):
        return subprocess.Popen([self.exe, '--background'], env=dict(os.environ, **env), pass_fds=fds, stdin=subprocess.DEVNULL, start_new_session=True)

    def arrived(self):
        """Called once everything works: tells the old version it can go, and the user what happened."""
        news, failed, fd = (os.environ.pop(k, None) for k in (NEWS, FAILED, READY))      # not for the apps the ring opens
        if news is not None:
            try:
                os.write(int(fd), b'1')
                os.close(int(fd))
            except (OSError, TypeError, ValueError):
                pass
            self.core.notices.show('Updated to version ' + VERSION + '.' + ('' if news == '-' else '\n' + news))
        elif failed is not None:
            self.core.config.skip_update = failed
            self.core.save()
            self.core.notices.show('Version ' + failed + " didn't start on this PC, so version " + VERSION + ' is back.')

        def tidy():
            remove(self.old)
            if not self.busy and not self.downloaded:
                remove(self.fresh)
        GLib.timeout_add_seconds(5, tidy)


def taking_over():
    return NEWS in os.environ or FAILED in os.environ

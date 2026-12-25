"""Drives the real app with real mouse and key events on an X11 screen:   python3 linux/test/test.py SITES OUT"""
import http.server
import json
import math
import os
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import threading
import time
import traceback

SITES, OUT = (os.path.abspath(p) for p in sys.argv[1:3])
HERE = os.path.dirname(os.path.abspath(__file__))
APP = os.path.join(SITES, 'app', 'ring-menu')
os.makedirs(OUT, exist_ok=True)
CX, CY = 640, 400
failed, passed = [], []


def sh(*a, **k):
    return subprocess.run(a, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=20, **k).stdout.decode('utf-8', 'replace')


def x(*a):
    return sh('xdotool', *[str(v) for v in a])


def wait(f, t=4.0):
    end = time.monotonic() + t
    while True:
        try:
            r = f()
        except Exception:
            r = None
        if r or time.monotonic() > end:
            return r
        time.sleep(0.03)


def check(name, ok, more=''):
    (passed if ok else failed).append(name)
    print(('ok    ' if ok else 'FAIL  ') + name + ('' if ok else '   ' + str(more)[:900]), flush=True)
    if not ok:
        shot('fail-%d' % len(failed))
    return ok


def shot(name):
    sh('import', '-window', 'root', os.path.join(OUT, name + '.png'))


def read(p):
    with open(p, encoding='utf-8') as f:
        return f.read()


class Run:
    """One running copy of the app with a home folder of its own."""

    def __init__(self, config=None, app=APP, args=('--background',), env=None, raw=None):
        self.home = tempfile.mkdtemp()
        self.conf = os.path.join(self.home, '.config', 'ring-menu', 'shortcuts.json')
        self.env = dict(os.environ, HOME=self.home, XDG_CONFIG_HOME=self.home + '/.config', XDG_DATA_HOME=self.home + '/.local/share', **(env or {}))
        if config is not None or raw:
            os.makedirs(os.path.dirname(self.conf))
            with open(self.conf, 'w') as f:
                f.write(raw or json.dumps(config))
        self.app = os.path.join(self.home, 'ring-menu')
        shutil.copy2(app, self.app)
        self.log = os.path.join(self.home, 'log')
        self.start(*args)

    def start(self, *args):
        self.p = subprocess.Popen([self.app, *args], env=self.env, stdout=open(self.log, 'ab'), stderr=subprocess.STDOUT)
        wait(lambda: self.owner(), 10)
        time.sleep(0.6)

    def owner(self):
        return 'true' in sh('gdbus', 'call', '--session', '--dest', 'org.freedesktop.DBus', '--object-path', '/org/freedesktop/DBus', '--method', 'org.freedesktop.DBus.NameHasOwner', 'io.github.akshdeeps001.RingMenu')

    def saved(self):
        return json.loads(read(self.conf))

    def stop(self):
        sh(self.app, '--quit', env=self.env)
        wait(lambda: not self.owner(), 5) 
        if self.p.poll() is None:
            try:
                self.p.wait(5)
            except subprocess.TimeoutExpired:
                self.p.kill()
        out = read(self.log)
        bad = [l for l in out.splitlines() if re.search(r'Traceback|Error|CRITICAL|WARNING', l) and 'Glycin' not in l]
        if bad:
            check('no errors in the log', False, out[-1500:])
        shutil.rmtree(self.home, ignore_errors=True)


def ring():
    ids = x('search', '--onlyvisible', '--name', '^Ring Menu ring$').split()
    return ids[0] if ids else None


def opened():
    return wait(ring, 2)


def closed():
    return wait(lambda: not ring(), 2)


def at(i, n, r=105):
    a = i / n * math.tau - math.tau / 4
    return round(CX + math.cos(a) * r), round(CY + math.sin(a) * r)


def move(px, py):
    x('mousemove', px, py)


def slide(px, py, steps=6):
    loc = dict(l.split('=') for l in x('getmouselocation', '--shell').split())
    ax, ay = lx, ly = int(loc['X']), int(loc['Y'])
    for s in range(1, steps + 1):
        nx, ny = ax + (px - ax) * s // steps, ay + (py - ay) * s // steps
        x('mousemove_relative', '--', nx - lx, ny - ly)            # moves as a mouse does; plain mousemove jumps
        lx, ly = nx, ny
        time.sleep(0.012)


class Target:
    def __init__(self, name='target-one'):
        self.file = tempfile.mktemp()
        open(self.file, 'w').close()
        self.p = subprocess.Popen([sys.executable, os.path.join(HERE, 'target.py'), name, self.file])
        self.id = wait(lambda: x('search', '--onlyvisible', '--name', 'Target ' + name).split()[0], 8)
        x('windowmove', self.id, 430, 240)
        self.front()

    def front(self):
        x('windowactivate', '--sync', self.id)
        x('windowfocus', '--sync', self.id)
        time.sleep(0.25)

    def text(self):
        return read(self.file)

    def clear(self):
        open(self.file, 'w').close()

    def stop(self):
        self.p.terminate()
        self.p.wait(5)


def marker(home_dir, name):
    f = os.path.join(home_dir, name + '.sh')
    with open(f, 'w') as h:
        h.write('#!/bin/sh\necho "$@" >> "%s"\n' % os.path.join(home_dir, name))
    os.chmod(f, 0o755)
    return f, os.path.join(home_dir, name)


def config(items, **k):
    return dict({'hotkey': 'Alt+Q', 'mouse': 'middle', 'theme': 'dark', 'size': 'medium', 'shortcuts': items, 'updates': 'off'}, **k)


# ---- The tests ----

def test_first_run():
    r = Run(args=())
    wait(lambda: os.path.exists(r.conf), 10)
    c = r.saved()
    names = [s['name'] for s in c['shortcuts']]
    check('first run makes a ring', 'Downloads' in names and 'Recent files' in names and 'Open windows' in names, names)
    check('first run opens the editor', wait(lambda: x('search', '--onlyvisible', '--name', '^Ring Menu$').split()))
    time.sleep(0.8)
    shot('editor-first')
    check('it is in the app menu', os.path.exists(r.home + '/.local/share/applications/io.github.akshdeeps001.RingMenu.desktop') and os.path.exists(r.home + '/.local/share/icons/hicolor/scalable/apps/io.github.akshdeeps001.RingMenu.svg'))
    t = time.monotonic()
    second = subprocess.run([r.app], env=r.env, timeout=10)
    check('a second copy hands over and ends', second.returncode == 0 and r.p.poll() is None, time.monotonic() - t)
    r.stop()
    check('quit ends it', r.p.poll() is not None)


def test_mouse():
    d = tempfile.mkdtemp()
    s = [marker(d, 'm%d' % i) for i in range(4)]
    r = Run(config([{'name': 'M%d' % i, 'target': s[i][0], 'args': '"a b" %d' % i} for i in range(4)]))
    t = Target()
    move(CX, CY)
    x('mousedown', 2)
    time.sleep(0.12)
    check('nothing opens before the button was held', not ring())
    check('holding the middle button opens the ring', opened())
    slide(*at(1, 4))
    time.sleep(0.3)
    shot('ring-held')
    x('mouseup', 2)
    check('letting go on a slice opens it', wait(lambda: read(s[1][1]).strip() == 'a b 1'), os.listdir(d))
    check('and closes the ring', closed())
    check('the held press never reaches the app', 'press 2' not in t.text(), t.text())
    t.clear()
    move(CX, CY)
    x('click', 2)
    check('a quick middle click still works', wait(lambda: 'press 2 640 400' in t.text() and 'release 2' in t.text()), t.text())
    check('without a ring', not ring())
    t.clear()
    x('mousedown', 2)
    slide(CX + 60, CY + 30)
    time.sleep(0.3)
    check('a middle drag goes to the app', not ring() and 'press 2' in t.text(), t.text())
    x('mouseup', 2)
    check('and ends there', wait(lambda: 'release 2' in t.text()), t.text())
    t.clear()
    x('click', 1)
    x('click', 3)
    check('other buttons are untouched', wait(lambda: 'press 1' in t.text() and 'press 3' in t.text()), t.text())
    for _ in range(10):
        x('click', 2)
    check('ten quick clicks all arrive', wait(lambda: t.text().count('release 2') == 10), t.text())
    move(CX, CY)
    x('mousedown', 2)
    opened()
    x('mouseup', 2)
    time.sleep(0.2)
    check('letting go without pointing keeps the ring', ring())
    move(*at(2, 4))
    time.sleep(0.1)
    x('click', 1)
    check('then a click chooses', wait(lambda: read(s[2][1]).strip() == 'a b 2') and closed())
    move(CX, CY)
    x('mousedown', 2)
    opened()
    x('mouseup', 2)
    time.sleep(0.2)
    x('click', 1)
    check('a click in the middle closes', closed())
    # near a corner the ring stays on the screen
    move(4, 4)
    x('mousedown', 2)
    opened()
    time.sleep(0.25)
    shot('ring-corner')
    g = x('getwindowgeometry', ring())
    x('mouseup', 2)
    time.sleep(0.1)
    x('key', 'Escape')
    check('Esc closes', closed(), g)
    t.stop()
    r.stop()


def test_side_buttons():
    for mode, down, up in (('back', ['mousedown', 8], ['mouseup', 8]), ('ctrl-right', ['keydown', 'ctrl', 'mousedown', 3], ['mouseup', 3, 'keyup', 'ctrl'])):
        r = Run(config([{'name': 'A', 'target': 'main:'}, {'name': 'B', 'target': 'main:'}], mouse=mode))
        move(CX, CY)
        x(*down)
        check(mode + ' opens the ring', opened())
        x(*up)
        time.sleep(0.15)
        x('key', 'Escape')
        check(mode + ': Esc closes', closed())
        r.stop()


def test_hotkey():
    d = tempfile.mkdtemp()
    a, b = marker(d, 'a'), marker(d, 'b')
    r = Run(config([{'name': 'A', 'target': a[0]}, {'name': 'B', 'target': b[0]}, {'name': 'In', 'target': 'ring:', 'items': [{'name': 'Deep', 'target': a[0], 'args': 'deep'}, {'name': 'X', 'target': b[0]}]}]))
    move(CX, CY)
    x('key', 'alt+q')
    check('the hotkey opens the ring', opened())
    time.sleep(0.2)
    x('key', '2')
    check('2 chooses the second slice', wait(lambda: os.path.exists(b[1])) and closed())
    x('key', 'alt+q')
    opened()
    time.sleep(0.2)
    x('key', 'alt+q')
    check('the hotkey closes it too', closed())
    x('key', 'alt+q')
    opened()
    time.sleep(0.2)
    x('key', '3')
    time.sleep(0.2)
    shot('ring-inside')
    x('key', 'Right')
    x('key', 'Return')
    check('keys work in a ring inside', wait(lambda: read(a[1]).strip() == 'deep') and closed())
    x('keydown', 'alt', 'keydown', 'q')
    opened()
    slide(*at(2, 3))
    time.sleep(0.7)
    slide(*at(2, 3, 220))
    loc = dict(l.split('=') for l in x('getmouselocation', '--shell').split())
    time.sleep(0.1)
    check('resting on a ring opens it while holding', ring())
    shot('ring-dwell')
    x('keyup', 'q', 'keyup', 'alt')
    closed()
    x('key', 'Escape')
    x('key', 'Num_Lock')
    x('key', 'alt+q')
    check('Num Lock does not matter', opened())
    x('key', 'Escape')
    x('key', 'Num_Lock')
    closed()
    subprocess.run([r.app, '--open'], env=r.env, timeout=10)
    check('--open opens it in the running copy', opened())
    x('key', 'Escape')
    closed()
    r.stop()


def test_keys_and_text():
    text = 'Hello, Wörld € 5 → "x"\nline two'
    ring_items = [{'name': 'Keys', 'target': 'keys:Ctrl+Shift+T'}, {'name': 'Text', 'target': 'text:' + text}, {'name': 'Two', 'target': 'keys:Ctrl+OemQuestion Alt+F5'}, {'name': 'Main', 'target': 'main:'}]
    r = Run(config([{'name': 'Plain', 'target': 'keys:Ctrl+B'}, {'name': 'P2', 'target': 'recent:'}], appRings=[{'name': 'One', 'app': 'something;target-one', 'shortcuts': ring_items}]))
    t = Target()
    move(CX, CY)
    x('key', 'alt+q')
    opened()
    time.sleep(0.25)
    shot('ring-app')
    x('key', '1')
    check('an app ring opens in its app, and presses keys in it', wait(lambda: re.search(r'key [Tt] 5\b', t.text())), t.text())
    closed()
    t.clear()
    x('key', 'alt+q')
    opened()
    time.sleep(0.2)
    x('key', '3')
    check('two presses in a row', wait(lambda: 'key slash 4' in t.text() and 'key F5 8' in t.text()), t.text())
    closed()
    t.clear()
    x('key', 'alt+q')
    opened()
    time.sleep(0.2)
    x('key', '2')
    check('text is typed, letters outside the layout too', wait(lambda: repr(text) in t.text(), 6), t.text()[-300:])
    u = Target('target-two')
    x('key', 'alt+q')
    opened()
    time.sleep(0.2)
    x('key', '1')
    check('other apps get the main ring', wait(lambda: re.search(r'key [bB] 4\b', u.text())), u.text())
    closed()
    u.stop()
    t.stop()
    r.stop()


def test_windows_and_recent():
    r = Run(config([{'name': 'Windows', 'target': 'windows:'}, {'name': 'Recent', 'target': 'recent:'}, {'name': 'Site', 'target': 'https://example.com'}, {'name': 'Mute', 'target': 'action:mute'}, {'name': 'Gone', 'target': '/no/such/file'}], theme='light'))
    a, b = Target('target-one'), Target('target-two')
    move(CX, CY)
    x('key', 'alt+q')
    opened()
    time.sleep(0.2)
    x('key', '1')
    time.sleep(0.4)
    shot('ring-windows')
    x('key', '2')
    check('choosing a window brings it to the front', wait(lambda: x('getactivewindow').strip() == a.id), (x('getactivewindow'), a.id, b.id))
    closed()
    x('key', 'alt+q')
    opened()
    time.sleep(0.2)
    x('key', '2')
    time.sleep(0.3)
    shot('ring-recent')
    x('key', 'BackSpace')
    time.sleep(0.2)
    check('Backspace goes back', ring())
    x('key', '5')
    closed()
    check('a missing file is reported', wait(lambda: 'Nothing was found at /no/such/file' in notices()), notices())
    a.stop()
    b.stop()
    r.stop()


def notices():
    return read(os.environ['NOTICES']) if os.path.exists(os.environ.get('NOTICES', '')) else ''


def test_volume():
    level = lambda: re.search(r'(\d+)%', sh('pactl', 'get-sink-volume', '@DEFAULT_SINK@')).group(1)
    sh('pactl', 'set-sink-volume', '@DEFAULT_SINK@', '50%')
    r = Run(config([{'name': 'A', 'target': 'main:'}, {'name': 'Mute', 'target': 'action:mute'}, {'name': 'C', 'target': 'main:'}]))
    move(CX, CY)
    x('key', 'alt+q')
    opened()
    time.sleep(0.2)
    x('click', 4)
    x('click', 4)
    check('scrolling over the ring changes the volume', wait(lambda: level() in ('58', '57')), level())
    time.sleep(0.2)
    shot('ring-volume')
    x('click', 5)
    check('and back down', wait(lambda: level() in ('54', '53')), level())
    x('key', '2')
    check('mute works', wait(lambda: 'yes' in sh('pactl', 'get-sink-mute', '@DEFAULT_SINK@')))
    closed()
    x('mousedown', 2)
    opened()
    x('click', 4)
    check('scrolling works while the button is held', wait(lambda: level() in ('58', '57')), level())
    x('mouseup', 2)
    x('key', 'Escape')
    closed()
    r.stop()


def test_settings_file():
    r = Run(raw='{"shortcuts": [oops')
    kept = [f for f in os.listdir(os.path.dirname(r.conf)) if 'unreadable' in f]
    check('an unreadable settings file is kept aside', len(kept) == 1 and read(os.path.join(os.path.dirname(r.conf), kept[0])) == '{"shortcuts": [oops')
    check('and a fresh one is made', len(r.saved()['shortcuts']) > 3)
    r.stop()
    odd = {'hotkey': 5, 'mouse': 'x', 'theme': [], 'accent': 'red', 'shortcuts': [None, 3, {'name': 7}, {'name': 'W', 'target': 'https://example.com', 'color': '#30A46C'}, {'name': 'R', 'target': 'ring:', 'items': 'x'}], 'appRings': [1, {'app': ''}, {'app': 'gimp'}]}
    r = Run(odd)
    x('key', 'alt+q')
    check('odd settings are survived', opened())
    x('key', 'Escape')
    closed()
    r.stop()


def click(px, py, n=1):
    move(px, py)
    time.sleep(0.05)
    x('click', '--repeat', n, '--delay', 60, 1)
    time.sleep(0.25)


def test_editor():
    d = tempfile.mkdtemp()
    r = Run(config([{'name': 'One', 'target': 'https://example.com'}, {'name': 'Two', 'target': 'keys:Ctrl+C', 'icon': 'line:copy', 'color': '#30A46C'}, {'name': 'Three', 'target': 'ring:', 'items': []}, {'name': 'Four', 'target': 'text:hi'}], theme='light'), args=())
    w = wait(lambda: x('search', '--onlyvisible', '--name', '^Ring Menu$').split()[0])
    x('windowsize', '--sync', w, 940, 660)
    x('windowmove', '--sync', w, 150, 80)
    x('windowactivate', '--sync', w)
    time.sleep(0.5)
    g = dict(l.split('=') for l in x('getwindowgeometry', '--shell', w).split() if '=' in l)
    ox, oy = int(g['X']), int(g['Y'])
    shot('editor-add')
    x('type', '--delay', 20, 'youtube.com')
    time.sleep(0.3)
    shot('editor-search')
    x('key', 'Return')
    check('a typed address becomes a slice', wait(lambda: r.saved()['shortcuts'][-1] == {'name': 'Youtube', 'target': 'https://youtube.com'}), r.saved()['shortcuts'])
    time.sleep(0.4)
    shot('editor-edit')
    tree = Tree()
    check('the name field is reachable for screen readers', tree.find('text', 'Name') is not None, tree.dump())
    tree.click('push button', 'Done')
    x('type', '--delay', 20, 'press keys')
    x('key', 'Return')
    time.sleep(0.4)
    tree.focus('text', 'Keys to press')
    x('key', 'ctrl+shift+k')
    check('keys are captured', wait(lambda: r.saved()['shortcuts'][-1]['target'] == 'keys:Ctrl+Shift+K'), r.saved()['shortcuts'][-1])
    shot('editor-keys')
    x('key', 'alt+q')
    check('even the hotkey can be captured', wait(lambda: r.saved()['shortcuts'][-1]['target'] == 'keys:Alt+Q') and not ring(), r.saved()['shortcuts'][-1])
    tree.click('push button', 'Remove')
    check('remove works', wait(lambda: len(r.saved()['shortcuts']) == 5))
    tree.click('push button', 'Settings')
    time.sleep(0.4)
    shot('editor-settings')
    x('windowmove', '--sync', w, 150, 20)
    x('windowsize', '--sync', w, 940, 1000)
    time.sleep(0.4)
    tree.click('radio button', 'Dark')
    tree.click('radio button', 'Large')
    tree.click('radio button', 'Back button')
    check('settings are saved', wait(lambda: (r.saved()['theme'], r.saved()['size'], r.saved()['mouse']) == ('dark', 'large', 'back')), r.saved())
    tree.click('radio button', 'Purple', last=True)
    check('highlight colour', wait(lambda: r.saved().get('accent') == '#8E4EC6'), r.saved())
    time.sleep(0.3)
    shot('editor-settings-dark')
    tree.click('check box', 'Start when I sign in')
    check('start at sign-in', wait(lambda: '--background' in read(r.home + '/.config/autostart/ring-menu.desktop')))
    tree.focus('text', 'Open with the keyboard')
    x('key', 'ctrl+alt+r')
    check('a new hotkey is saved', wait(lambda: r.saved()['hotkey'] == 'Ctrl+Alt+R'), r.saved()['hotkey'])
    time.sleep(0.3)
    t = Target()
    tree.click('push button', '+ App ring')
    time.sleep(0.5)
    shot('editor-app-rings')
    x('windowactivate', '--sync', w)
    x('type', '--delay', 20, 'target')
    time.sleep(0.3)
    x('key', 'Return')
    check('a ring for an open app', wait(lambda: r.saved()['appRings'][0]['app'] == 'target-one'), r.saved().get('appRings'))
    time.sleep(0.4)
    shot('editor-app-ring')
    tree.click('radio button', 'My ring')
    # drag the first slice onto the second
    x('windowactivate', '--sync', w)
    time.sleep(0.4)
    before = [s['name'] for s in r.saved()['shortcuts']]
    a = tree.box('drawing area', 'The ring')
    if a:
        cx, cy, k = a[0] + a[2] / 2, a[1] + a[3] / 2, min(a[2], a[3], 560) / 2 / (138 + 15)
        spot = lambda i: (round(cx + math.cos(i / 5 * math.tau - math.tau / 4) * 98 * k), round(cy + math.sin(i / 5 * math.tau - math.tau / 4) * 98 * k))
        move(*spot(0))
        x('mousedown', 1)
        slide(*spot(1), steps=10)
        time.sleep(0.2)
        x('mouseup', 1)
        after = [before[1], before[0]] + before[2:]
        check('dragging moves a slice', wait(lambda: [s['name'] for s in r.saved()['shortcuts']] == after), r.saved()['shortcuts'])
        click(*spot(2), 2)
        time.sleep(0.4)
        shot('editor-inside')
        check('double-click goes into a ring', tree.find('push button', 'Back') is not None, tree.dump())
    else:
        check('the ring is on screen', False, tree.dump())
    t.stop()
    r.stop()


class Tree:
    """The editor as screen readers see it."""

    def __init__(self):
        import gi
        gi.require_version('Atspi', '2.0')
        from gi.repository import Atspi
        self.A = Atspi

    def every(self):
        def walk(n):
            try:
                if n is None:
                    return
                s = n.get_state_set()
                if n.get_role() not in (self.A.Role.FRAME, self.A.Role.APPLICATION, self.A.Role.DESKTOP_FRAME) and not s.contains(self.A.StateType.SHOWING):
                    return
                yield n
                for i in range(n.get_child_count()):
                    yield from walk(n.get_child_at_index(i))
            except Exception:
                return
        desk = self.A.get_desktop(0)
        for i in range(desk.get_child_count()):
            a = desk.get_child_at_index(i)
            if a and 'target' not in (a.get_name() or '') and ('ing' in (a.get_name() or '')):
                yield from walk(a)

    def _name(self, n):
        name = n.get_name() or ''
        for r in n.get_relation_set() or []:
            if r.get_relation_type() == self.A.RelationType.LABELLED_BY:
                name += ' ' + (r.get_target(0).get_name() or '')
        return name.strip()

    def find(self, role, name, last=False):
        def look():
            f = [n for n in self.every() if n.get_role_name() in (role, role.replace('push ', '')) and self._name(n).startswith(name)]
            return f[-1 if last else 0] if f else None
        return wait(look, 3)

    def box(self, role, name):
        n = self.find(role, name)
        if not n:
            return None
        e = n.get_extents(self.A.CoordType.SCREEN)
        return e.x, e.y, e.width, e.height

    def click(self, role, name, last=False):
        n = self.find(role, name, last)
        if not n:
            check('find ' + role + ' ' + name, False, self.dump())
            return
        n.do_action(0)
        time.sleep(0.15)

    def focus(self, role, name):
        n = self.find(role, name)
        if n:
            n.grab_focus()
            time.sleep(0.2)
        else:
            check('find ' + role + ' ' + name, False, self.dump())

    def dump(self):
        return '; '.join(n.get_role_name() + ':' + self._name(n) for n in self.every())[:800]


def serve(name):
    h = lambda *a: http.server.SimpleHTTPRequestHandler(*a, directory=os.path.join(SITES, name))
    s = http.server.ThreadingHTTPServer(('127.0.0.1', 0), h)
    threading.Thread(target=s.serve_forever, daemon=True).start()
    http.server.SimpleHTTPRequestHandler.log_message = lambda *a: None
    return s, 'http://127.0.0.1:%d/' % s.server_port


def test_updates():
    v1 = os.path.join(SITES, 'v1', 'ring-menu')
    version = lambda r: sh(r.app, '--version', env=r.env).strip()

    def go(site, press=True):
        s, url = serve(site)
        r = Run(config([{'name': 'A', 'target': 'main:'}], updates='ask'), app=v1, args=(), env={'TEST_SITE': url})
        first = r.p.pid
        tree = Tree()
        x('windowsize', '--sync', wait(lambda: x('search', '--onlyvisible', '--name', '^Ring Menu$').split()[0]), 940, 1000)
        tree.click('push button', 'Settings')
        tree.click('push button', 'Check for updates')
        time.sleep(1)
        said = [tree._name(n) for n in tree.every() if n.get_role_name() == 'label' and 'ersion' in (tree._name(n) + ' version')]
        return s, r, tree, ' | '.join(said)
    s, r, tree, said = go('good')
    check('an update is found, with its notes', 'Version 9.1 is ready' in said and 'ünïcode' in said, said)
    shot('editor-update')
    tree.click('push button', 'Update now')
    check('the new version is in place', wait(lambda: version(r) == '9.1', 8), version(r))
    check('the old process ends', wait(lambda: r.p.poll() is not None, 12))
    check('the new one is running', wait(lambda: r.owner(), 8), read(r.log))
    check('it says what is new', wait(lambda: 'Updated to version 9.1' in notices()), notices()[-300:])
    time.sleep(0.5)
    x('key', 'alt+q')
    check('and its ring opens', opened())
    x('key', 'Escape')
    closed()
    check('the old file is tidied away', wait(lambda: not os.path.exists(r.app + '.old'), 9))
    r.stop()
    s.shutdown()

    s, r, tree, said = go('broken')
    tree.click('push button', 'Update now')
    check('a version that does not start is undone', wait(lambda: "didn't start on this PC, so version 1.0 is back" in notices(), 35), notices()[-300:] + read(r.log)[-500:])
    check('the old version is back', version(r) == '1.0' and r.saved().get('skipUpdate') == '9.2' and r.owner(), r.saved())
    x('key', 'alt+q')
    check('and its ring opens again', opened())
    x('key', 'Escape')
    closed()
    r.stop()
    s.shutdown()
    for name, words in (('forged', "isn't signed"), ('edited', "isn't signed"), ('same', 'newest version')):
        s, r, tree, said = go(name)
        check(name + ' is refused' if name != 'same' else 'no update when it is the newest', words in said and 'ready' not in said, said)
        r.stop()
        s.shutdown()
    s, r, tree, said = go('swapped')
    tree.click('push button', 'Update now')
    time.sleep(1.5)
    check('a swapped file is refused', version(r) == '1.0' and r.p.poll() is None and not os.path.exists(r.app + '.new'))
    r.stop()
    s.shutdown()


def test_install():
    home = tempfile.mkdtemp()
    env = dict(os.environ, HOME=home, XDG_CONFIG_HOME=home + '/.config', XDG_DATA_HOME=home + '/.local/share')
    s, url = serve('install-bad')
    out = sh('sh', os.path.join(SITES, 'install-bad', 'install.sh'), env=dict(env, RING_MENU_SITE=url[:-1]))
    check('the installer refuses a changed file', 'Nothing was installed' in out and not os.path.exists(home + '/.local/bin/ring-menu'), out)
    s.shutdown()
    s, url = serve('install')
    out = sh('sh', '-c', 'curl -fsSL %sinstall.sh | sh' % url, env=dict(env, RING_MENU_SITE=url[:-1]))
    exe = home + '/.local/bin/ring-menu'
    check('the installer installs', 'is installed' in out and os.access(exe, os.X_OK) and os.path.exists(home + '/.config/autostart/ring-menu.desktop'), out)
    check('and starts it', wait(lambda: x('search', '--onlyvisible', '--name', '^Ring Menu$').split(), 8))
    check('the menu entry is valid', sh('desktop-file-validate', home + '/.local/share/applications/io.github.akshdeeps001.RingMenu.desktop').strip() == '', sh('desktop-file-validate', home + '/.local/share/applications/io.github.akshdeeps001.RingMenu.desktop'))
    out = sh(exe, '--uninstall', env=env)
    check('uninstall takes it all away', 'removed' in out and not os.path.exists(exe) and not os.path.exists(home + '/.config/autostart/ring-menu.desktop') and os.path.exists(home + '/.config/ring-menu/shortcuts.json'), out)
    check('and ends it', wait(lambda: not x('search', '--onlyvisible', '--name', '^Ring Menu$').split(), 5))
    s.shutdown()


only = sys.argv[3:]
for name, f in list(globals().items()):
    if name.startswith('test_') and (not only or name[5:] in only):
        print('\n' + name[5:].replace('_', ' '), flush=True)
        try:
            f()
        except Exception:
            check(name + ' ran', False, traceback.format_exc()[-900:])
        for k in ('q', 'alt', 'ctrl', 'shift'):
            x('keyup', k)
        for b in (1, 2, 3, 8):
            x('mouseup', b)
        sh('pkill', '-f', '/ring-menu( |$)')
        time.sleep(0.3)
print('\n%d passed, %d failed' % (len(passed), len(failed)))
sys.exit(bool(failed))

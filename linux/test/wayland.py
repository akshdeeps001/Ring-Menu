"""Drives the real app inside a Wayland session:   python3 linux/test/wayland.py sway|gnome APP OUT"""
import json
import os
import re
import subprocess
import sys
import time

KIND, APP, OUT = sys.argv[1], os.path.abspath(sys.argv[2]), os.path.abspath(sys.argv[3])
os.makedirs(OUT, exist_ok=True)
HOME = os.environ['HOME']
CONF = HOME + '/.config/ring-menu/shortcuts.json'
failed = []


def sh(*a, t=15):
    try:
        return subprocess.run(a, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=t).stdout.decode('utf-8', 'replace')
    except (OSError, subprocess.TimeoutExpired) as e:
        return str(e)


def wait(f, t=5.0):
    end = time.monotonic() + t
    while True:
        r = f()
        if r or time.monotonic() > end:
            return r
        time.sleep(0.05)


def check(name, ok, more=''):
    print(('ok    ' if ok else 'FAIL  ') + name + ('' if ok else '   ' + str(more)[:1200]), flush=True)
    if not ok:
        failed.append(name)
        IN.shot('fail-%d' % len(failed))


class Sway:
    def __init__(self):                  # a keyboard that stays connected, as a real one does; the keys below come and go with their own
        self.board = subprocess.Popen(['wtype', '-k', 'Escape', '-s', '95000'])
        time.sleep(0.5)

    def move(self, x, y):
        sh('swaymsg', 'seat', 'seat0', 'cursor', 'set', str(x), str(y))

    def click(self):
        for w in ('press', 'release'):
            sh('swaymsg', 'seat', 'seat0', 'cursor', w, 'button1')

    def key(self, k):
        sh('wtype', '-k', k)

    def shot(self, name):
        sh('grim', os.path.join(OUT, name + '.png'))


class Gnome:
    """GNOME's own remote control service stands in for a mouse and keyboard."""

    def __init__(self):
        from gi.repository import Gio, GLib
        self.V, self.bus = GLib.Variant, Gio.bus_get_sync(Gio.BusType.SESSION, None)
        self.call = lambda name, path, face, method, args=None: self.bus.call_sync(name, path, face, method, args, None, 0, 5000, None).unpack()
        self.path = self.call('org.gnome.Mutter.RemoteDesktop', '/org/gnome/Mutter/RemoteDesktop', 'org.gnome.Mutter.RemoteDesktop', 'CreateSession')[0]
        self.do('Start')

    def do(self, method, args=None):
        self.call('org.gnome.Mutter.RemoteDesktop', self.path, 'org.gnome.Mutter.RemoteDesktop.Session', method, args)

    def move(self, x, y):
        for d in (-5000.0, None):
            self.do('NotifyPointerMotionRelative', self.V('(dd)', (d, d) if d else (float(x), float(y))))
            time.sleep(0.08)

    def click(self):
        for on in (True, False):
            self.do('NotifyPointerButton', self.V('(ib)', (0x110, on)))
            time.sleep(0.05)

    def key(self, k, *mods):
        syms = {'Escape': 0xFF1B, 'alt': 0xFFE9, 'Return': 0xFF0D}
        keys = [syms.get(m) or ord(m) for m in mods + (k,)]
        for s, on in [(s, True) for s in keys] + [(s, False) for s in reversed(keys)]:
            self.do('NotifyKeyboardKeysym', self.V('(ub)', (s, on)))
            time.sleep(0.04)

    def shot(self, name):
        try:
            self.call('org.gnome.Shell.Screenshot', '/org/gnome/Shell/Screenshot', 'org.gnome.Shell.Screenshot', 'Screenshot', self.V('(bbs)', (True, False, os.path.join(OUT, name + '.png'))))
        except Exception as e:
            print('no screenshot: %s' % e)


IN = Sway() if KIND == 'sway' else Gnome()
if KIND == 'gnome':                      # it starts in its overview, and the pointer passes the corner that opens it
    sh('gsettings', 'set', 'org.gnome.desktop.interface', 'enable-hot-corners', 'false')
    sh('gdbus', 'call', '--session', '--dest', 'org.gnome.Shell', '--object-path', '/org/gnome/Shell', '--method', 'org.freedesktop.DBus.Properties.Set', 'org.gnome.Shell', 'OverviewActive', '<false>')
    time.sleep(1)
os.makedirs(os.path.dirname(CONF), exist_ok=True)
mark = HOME + '/marks'
with open(HOME + '/m.sh', 'w') as f:
    f.write('#!/bin/sh\necho "$@" >> %s\n' % mark)
os.chmod(HOME + '/m.sh', 0o755)
marks = lambda: open(mark).read().split() if os.path.exists(mark) else []
with open(CONF, 'w') as f:
    json.dump({'hotkey': 'Alt+Q', 'theme': 'dark', 'updates': 'off', 'shortcuts': [{'name': 'M%d' % i, 'target': HOME + '/m.sh', 'args': 'm%d' % i, 'icon': 'line:play'} for i in range(4)] + [{'name': 'Keys', 'target': 'keys:Ctrl+C'}, {'name': 'In', 'target': 'ring:', 'items': [{'name': 'Deep', 'target': HOME + '/m.sh', 'args': 'deep'}, {'name': 'B', 'target': 'main:'}]}]}, f)
def open_ring():
    """GNOME gives the keyboard to a window its own shortcut opened, not to one a script opened."""
    IN.key('q', 'alt') if KIND == 'gnome' else subprocess.run([APP, '--open'], timeout=15)
    time.sleep(1.2)


log = open(OUT + '/app.log', 'w')
p = subprocess.Popen([APP, '--background'], stdout=log, stderr=subprocess.STDOUT)
time.sleep(4)
check('it runs on Wayland', p.poll() is None, open(OUT + '/app.log').read())
IN.move(500, 350)
time.sleep(0.4)
subprocess.run([APP, '--open'], timeout=15)
time.sleep(1.2)
IN.shot('ring')
if KIND == 'gnome':
    IN.move(500, 245)
    time.sleep(0.4)
    IN.shot('ring-pointed')
    IN.click()
else:                                    # this session has no mouse, so the ring is in the middle of the screen
    IN.key('Right')
    time.sleep(0.3)
    IN.shot('ring-pointed')
    IN.key('Return')
check('the ring opens, at the pointer if there is one, and chooses', wait(lambda: marks() == ['m0']), marks())
time.sleep(0.4)
if KIND == 'gnome':
    for i, (x, y) in enumerate(((350, 300), (900, 500), (420, 520))):
        IN.move(x, y)
        time.sleep(0.3)
        open_ring()
        IN.shot('ring-at-%d' % i)
        IN.move(x + 87, y - 50)
        time.sleep(0.3)
        IN.click()
        check('it opens at the pointer again, at %d, %d' % (x, y), wait(lambda: marks() == ['m0'] + ['m1'] * (i + 1)), marks())
        time.sleep(0.4)
    IN.move(500, 350)
open_ring()
IN.key('3')
check('number keys choose', wait(lambda: marks()[-1:] == ['m2']), marks())
time.sleep(0.4)
open_ring()
IN.key('6')
time.sleep(0.5)
IN.shot('ring-inside')
IN.key('1')
check('a ring inside works', wait(lambda: marks()[-1:] == ['deep']), marks())
n = len(marks())
open_ring()
IN.shot('before-esc')
IN.key('Escape')
time.sleep(0.5)
IN.key('1')
time.sleep(0.5)
check('Esc closes', len(marks()) == n, marks())
if KIND == 'gnome':
    path = 'org.gnome.settings-daemon.plugins.media-keys.custom-keybinding:/org/gnome/settings-daemon/plugins/media-keys/custom-keybindings/ring-menu/'
    check('GNOME has the shortcut', '<Alt>q' in sh('gsettings', 'get', path, 'binding') and 'ring-menu/' in sh('gsettings', 'get', 'org.gnome.settings-daemon.plugins.media-keys', 'custom-keybindings'), sh('gsettings', 'get', path, 'binding'))
    IN.move(700, 400)
    IN.key('q', 'alt')
    time.sleep(1.2)
    IN.shot('ring-hotkey')
    IN.key('2')
    check('Alt + Q opens the ring', wait(lambda: marks()[-1:] == ['m1']), marks())
    IN.key('q', 'alt')
    time.sleep(1)
    IN.key('q', 'alt')
    time.sleep(0.6)
    n = len(marks())
    IN.key('2')
    time.sleep(0.5)
    check('and closes it', len(marks()) == n, marks())
subprocess.run([APP], timeout=15)
time.sleep(1.5)
IN.shot('editor')
sh('gdbus', 'call', '--session', '--dest', 'io.github.akshdeeps001.RingMenu', '--object-path', '/io/github/akshdeeps001/RingMenu', '--method', 'org.freedesktop.Application.ActivateAction', 'settings', '[]', '{}')
time.sleep(0.8)
IN.shot('settings')
IN.key('Escape')
out = open(OUT + '/app.log').read()
check('no errors in the log', not re.search(r'Traceback|CRITICAL|Error', out), out)
print(sh(APP, '--uninstall') if KIND == 'gnome' else sh(APP, '--quit'))
check('quits', wait(lambda: p.poll() is not None), '')
if KIND == 'gnome':
    check('uninstall gives the shortcut back', 'ring-menu/' not in sh('gsettings', 'get', 'org.gnome.settings-daemon.plugins.media-keys', 'custom-keybindings'))
if KIND == 'sway':
    IN.board.kill()
print('%d failed' % len(failed))
sys.exit(bool(failed))

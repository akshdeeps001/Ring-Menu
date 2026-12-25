"""The desktop around us: installed apps, opening things, sound, media keys, notifications and starting at login."""
import os
import re
import shlex
import shutil
import subprocess
import threading

from gi.repository import Gdk, Gio, GLib, Gtk, Pango

from . import ID, art
from .model import Problem, Shortcut, config_folder, expand, program

DESKTOP = (os.environ.get('XDG_CURRENT_DESKTOP') or '').lower()


# ---- Apps ----

def app_info(ref):
    """From "firefox.desktop" or a path to a .desktop file."""
    try:
        return Gio.DesktopAppInfo.new_from_filename(ref) if ref.startswith('/') else Gio.DesktopAppInfo.new(ref)
    except TypeError:        # no such app
        return None


def app_name(ref):
    a = app_info(ref)
    return a.get_display_name() if a else None


def installed():
    """(name, id) of everything the app menu shows."""
    r = {}
    for a in Gio.AppInfo.get_all():
        if a.should_show() and a.get_id() and a.get_id() != ID + '.desktop':
            r.setdefault(a.get_id(), a.get_display_name())
    return sorted(((n, i) for i, n in r.items()), key=lambda x: x[0].casefold())


def first_app(*ids):
    for i in ids:
        a = app_info(i)
        if a:
            return i, a.get_display_name()
    return None


def default_app(kind):
    a = Gio.AppInfo.get_default_for_type(kind, False)
    return (a.get_id(), a.get_display_name()) if a and a.get_id() else None


def file_manager():
    """The one folders open in, unless that is a helper such as a bulk renamer."""
    d = default_app('inode/directory')
    if d and 'FileManager' in (app_info(d[0]).get_categories() or ''):
        return d
    return first_app('org.gnome.Nautilus.desktop', 'org.kde.dolphin.desktop', 'nemo.desktop', 'thunar.desktop', 'caja.desktop', 'pcmanfm.desktop', 'pcmanfm-qt.desktop', 'io.elementary.files.desktop') or d


def run(argv, **kw):
    """Starts a program that lives on without us."""
    subprocess.Popen(argv, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, start_new_session=True, **kw)


def output(*argv):
    try:
        return subprocess.run(argv, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, stdin=subprocess.DEVNULL, timeout=3, env=dict(os.environ, LC_ALL='C')).stdout.decode('utf-8', 'replace')
    except (OSError, subprocess.SubprocessError):
        return ''


def launch(s, desk):
    """Does what a slice says. Raises Problem with a reason the user can read."""
    k = s.kind
    context = Gdk.Display.get_default().get_app_launch_context()
    try:
        if k == 'app':
            a = app_info(s.payload)
            if not a:
                raise Problem("That app isn't installed any more.")
            a.launch([], context)
        elif k == 'action':
            act(s.payload.lower(), desk)
        elif k == 'multi':
            if not s.items:
                raise Problem("There's nothing in it yet.")
            failed = []
            for x in s.items:
                if x.kind in ('open', 'web', 'app', 'action'):
                    try:
                        launch(x, desk)
                    except Problem:
                        failed.append(x.name)
            if failed:
                raise Problem("These didn't open: " + ', '.join(failed) + '.')
        elif k == 'web':
            Gio.AppInfo.launch_default_for_uri(s.target, context)
        elif k == 'window':
            desk.show(int(s.payload))
        elif k == 'open':
            open_path(s, context)
    except GLib.Error as e:
        raise Problem(e.message)
    except (OSError, ValueError) as e:
        raise Problem(getattr(e, 'strerror', None) or str(e))


def open_path(s, context):
    path = expand(s.target)
    if not path:
        raise Problem("This shortcut doesn't point to anything yet.")
    args = shlex.split(s.args or '')
    if os.path.isfile(path) and os.access(path, os.X_OK):
        run([path] + args, cwd=os.path.dirname(path) or None)
    elif os.path.exists(path):
        Gio.AppInfo.launch_default_for_uri(GLib.filename_to_uri(os.path.abspath(path), None), context)
    elif re.match(r'[A-Za-z][\w+.-]*:', path):
        Gio.AppInfo.launch_default_for_uri(path, context)
    else:
        words = shlex.split(path)            # a command such as "xterm -e top"
        if not shutil.which(words[0]):
            raise Problem('Nothing was found at ' + path + '.')
        run(words + args, cwd=os.path.expanduser('~'))


def recent():
    """Files opened last, on this PC only: checking one on a network drive could freeze the ring."""
    r = []
    for i in sorted(Gtk.RecentManager.get_default().get_items(), key=lambda i: i.get_modified() if isinstance(i.get_modified(), (int, float)) else i.get_modified().to_unix(), reverse=True):
        path = GLib.filename_from_uri(i.get_uri())[0] if i.get_uri().startswith('file:///') else None
        if path and '/gvfs/' not in path and os.path.isfile(path):
            r.append(Shortcut(os.path.basename(path), path, icon='thumb:' + path))
            if len(r) == 10:
                break
    return r


# ---- Actions ----

def call(bus, name, path, interface, method, args=None, reply=None, wait=3000):
    return Gio.bus_get_sync(bus, None).call_sync(name, path, interface, method, args, GLib.VariantType(reply) if reply else None, Gio.DBusCallFlags.NONE, wait, None)


SESSION = Gio.BusType.SESSION


def player():
    """The media player to control: the one that is playing, else any that is open."""
    names = [n for n in call(SESSION, 'org.freedesktop.DBus', '/org/freedesktop/DBus', 'org.freedesktop.DBus', 'ListNames').unpack()[0] if n.startswith('org.mpris.MediaPlayer2.')]

    def playing(n):
        try:
            return call(SESSION, n, '/org/mpris/MediaPlayer2', 'org.freedesktop.DBus.Properties', 'Get', GLib.Variant('(ss)', ('org.mpris.MediaPlayer2.Player', 'PlaybackStatus'))).unpack()[0] == 'Playing'
        except GLib.Error:
            return False
    return next((n for n in names if playing(n)), names[0] if names else None)


def act(name, desk):
    if name in ('playpause', 'next', 'previous'):
        p = player()
        if not p:
            raise Problem('No media player is open.')
        call(SESSION, p, '/org/mpris/MediaPlayer2', 'org.mpris.MediaPlayer2.Player', {'playpause': 'PlayPause', 'next': 'Next', 'previous': 'Previous'}[name])
    elif name == 'mute':
        if shutil.which('pactl'):
            run(['pactl', 'set-sink-mute', '@DEFAULT_SINK@', 'toggle'])
        elif shutil.which('wpctl'):
            run(['wpctl', 'set-mute', '@DEFAULT_AUDIO_SINK@', 'toggle'])
        else:
            run(['amixer', 'set', 'Master', 'toggle'])
    elif name == 'screenshot':
        screenshot()
    elif name == 'desktop':
        desk.show_desktop()
    elif name == 'taskview':
        overview()
    elif name == 'lock':
        lock()
    elif name == 'sleep':
        call(Gio.BusType.SYSTEM, 'org.freedesktop.login1', '/org/freedesktop/login1', 'org.freedesktop.login1.Manager', 'Suspend', GLib.Variant('(b)', (True,)))
    else:
        raise Problem("Linux doesn't have this action.")


def screenshot():
    """The desktop's own tool if there is one, else the way every modern desktop offers."""
    for argv in (['spectacle', '-r'], ['xfce4-screenshooter', '-r'], ['mate-screenshot', '-i'], ['flameshot', 'gui'], ['gnome-screenshot', '-i']):
        if shutil.which(argv[0]):
            return run(argv)
    call(SESSION, 'org.freedesktop.portal.Desktop', '/org/freedesktop/portal/desktop', 'org.freedesktop.portal.Screenshot', 'Screenshot', GLib.Variant('(sa{sv})', ('', {'interactive': GLib.Variant('b', True)})))


def overview():
    if 'gnome' in DESKTOP:
        prop = ('org.gnome.Shell', 'OverviewActive')
        on = call(SESSION, 'org.gnome.Shell', '/org/gnome/Shell', 'org.freedesktop.DBus.Properties', 'Get', GLib.Variant('(ss)', prop)).unpack()[0]
        call(SESSION, 'org.gnome.Shell', '/org/gnome/Shell', 'org.freedesktop.DBus.Properties', 'Set', GLib.Variant('(ssv)', prop + (GLib.Variant('b', not on),)))
    elif 'kde' in DESKTOP:
        call(SESSION, 'org.kde.kglobalaccel', '/component/kwin', 'org.kde.kglobalaccel.Component', 'invokeShortcut', GLib.Variant('(s)', ('Overview',)))
    elif 'cinnamon' in DESKTOP:
        call(SESSION, 'org.Cinnamon', '/org/Cinnamon', 'org.Cinnamon', 'ShowExpo')
    else:
        raise Problem("This desktop doesn't have an overview that other apps can open.")


def lock():
    for name, path in (('org.freedesktop.ScreenSaver', '/org/freedesktop/ScreenSaver'), ('org.gnome.ScreenSaver', '/org/gnome/ScreenSaver'), ('org.cinnamon.ScreenSaver', '/org/cinnamon/ScreenSaver'), ('org.mate.ScreenSaver', '/org/mate/ScreenSaver')):
        try:
            return call(SESSION, name, path, name, 'Lock')
        except GLib.Error:
            continue
    for argv in (['xflock4'], ['loginctl', 'lock-session']):
        if shutil.which(argv[0]):
            return run(argv)
    raise Problem('No screen lock was found.')


# ---- Volume ----

class Volume:
    """Changes the volume off the main thread and reports the new level, 0 to 1."""

    def __init__(self, changed):
        self.changed, self.steps, self.busy, self.lock = changed, 0, False, threading.Lock()

    def step(self, n):
        with self.lock:
            self.steps += n
            if self.busy:
                return
            self.busy = True
        threading.Thread(target=self._work, daemon=True).start()

    def _work(self):
        while True:
            with self.lock:
                n, self.steps = self.steps, 0
                if not n:
                    self.busy = False
                    return
            v = self.level()
            if v is not None:
                v = max(0, min(1, v + 0.04 * n))
                self.set(v)
                GLib.idle_add(self.changed, v)

    @staticmethod
    def level():
        if shutil.which('pactl'):
            m = re.search(r'(\d+)%', output('pactl', 'get-sink-volume', '@DEFAULT_SINK@'))
            return int(m.group(1)) / 100 if m else None
        if shutil.which('wpctl'):
            m = re.search(r'([\d.]+)', output('wpctl', 'get-volume', '@DEFAULT_AUDIO_SINK@'))
            return float(m.group(1)) if m else None
        m = re.search(r'\[(\d+)%\]', output('amixer', 'get', 'Master'))
        return int(m.group(1)) / 100 if m else None

    @staticmethod
    def set(v):
        p = '%d%%' % round(v * 100)
        if shutil.which('pactl'):
            output('pactl', 'set-sink-volume', '@DEFAULT_SINK@', p)
        elif shutil.which('wpctl'):
            output('wpctl', 'set-volume', '@DEFAULT_AUDIO_SINK@', p)
        else:
            output('amixer', 'set', 'Master', p)


# ---- Look ----

def _look(key):
    """A setting every newer desktop shares: whether it is dark, and its highlight colour."""
    try:
        v = call(SESSION, 'org.freedesktop.portal.Desktop', '/org/freedesktop/portal/desktop', 'org.freedesktop.portal.Settings', 'Read', GLib.Variant('(ss)', ('org.freedesktop.appearance', key)), wait=700).unpack()[0]
        return v
    except GLib.Error:
        return None


def font():
    return Pango.FontDescription.from_string(Gtk.Settings.get_default().get_property('gtk-font-name') or 'Sans').get_family() or 'Sans'


_prefers = []


def is_dark():
    v = _look('color-scheme')
    if v in (1, 2):
        return v == 1
    s = Gtk.Settings.get_default()
    if not _prefers:                    # as the desktop set it; the editor changes it for its own window
        _prefers.append(bool(s.get_property('gtk-application-prefer-dark-theme')))
    return _prefers[0] or 'dark' in (s.get_property('gtk-theme-name') or '').lower()


def accent():
    v = _look('accent-color')
    return tuple(v) if isinstance(v, tuple) and len(v) == 3 and all(0 <= x <= 1 for x in v) else None


# ---- Notices ----

class Notices:
    def __init__(self):
        self.clicks = {}
        try:
            self.bus = Gio.bus_get_sync(SESSION, None)
            self.bus.signal_subscribe('org.freedesktop.Notifications', 'org.freedesktop.Notifications', 'ActionInvoked', '/org/freedesktop/Notifications', None, Gio.DBusSignalFlags.NONE, self._clicked)
        except GLib.Error:
            self.bus = None

    def show(self, text, click=None):
        try:
            r = call(SESSION, 'org.freedesktop.Notifications', '/org/freedesktop/Notifications', 'org.freedesktop.Notifications', 'Notify',
                     GLib.Variant('(susssasa{sv}i)', ('Ring Menu', 0, ID, 'Ring Menu', GLib.markup_escape_text(text), ['default', 'Open'] if click else [], {}, 6000)))
            if click:
                self.clicks[r.unpack()[0]] = click
        except GLib.Error:
            print('Ring Menu: ' + text, flush=True)      # no notification service: at least the terminal has it

    def _clicked(self, _bus, _sender, _path, _iface, _signal, args):
        click = self.clicks.pop(args.unpack()[0], None)
        if click:
            click()


# ---- Files that make it part of the desktop ----

DATA_HOME = os.environ.get('XDG_DATA_HOME') or os.path.expanduser('~/.local/share')
AUTOSTART = os.path.join(os.environ.get('XDG_CONFIG_HOME') or os.path.expanduser('~/.config'), 'autostart', 'ring-menu.desktop')


APPS, ICON = os.path.join(DATA_HOME, 'applications', ID + '.desktop'), os.path.join(DATA_HOME, 'icons', 'hicolor', 'scalable', 'apps', ID + '.svg')


def write(path, text):
    try:
        with open(path, encoding='utf-8') as f:
            if f.read() == text:
                return False
    except OSError:
        pass
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, 'w', encoding='utf-8') as f:
        f.write(text)
    return True


def install_files():
    """Puts Ring Menu in the app menu, with its icon."""
    try:
        new = write(ICON, art.DATA['icon'])
        write(APPS, desktop_entry())
        if new:
            folder = os.path.join(DATA_HOME, 'icons', 'hicolor')
            os.utime(folder)                       # how desktops notice a new icon
            if os.path.exists(os.path.join(folder, 'icon-theme.cache')) and shutil.which('gtk-update-icon-cache'):
                output('gtk-update-icon-cache', '-q', '-t', '-f', folder)
    except OSError as e:
        print("Ring Menu couldn't be added to the app menu. " + str(e), flush=True)


def install(remove=False):
    if not remove:
        install_files()
        starts_at_login(True)
        return 0
    try:
        call(SESSION, ID, '/' + ID.replace('.', '/'), 'org.freedesktop.Application', 'ActivateAction', GLib.Variant('(sava{sv})', ('quit', [], {})))
    except GLib.Error:
        pass                                       # not running
    desktop_shortcut(None)
    for f in (APPS, ICON, AUTOSTART, program()):
        if os.path.isfile(f):
            os.remove(f)
    print('Ring Menu is removed. Your shortcuts are still in ' + config_folder() + '.')
    return 0


def desktop_entry(extra=''):
    exe = program()
    quoted = '"' + re.sub(r'(["`$\\])', r'\\\1', exe).replace('%', '%%') + '"'
    return '[Desktop Entry]\nType=Application\nName=Ring Menu\nComment=A ring of shortcuts at your mouse pointer\nExec=%s%s\nIcon=%s\nCategories=Utility;\nTerminal=false\nStartupNotify=false\n' % (quoted, extra, ID)


def starts_at_login(value=None):
    if value is None:
        return os.path.exists(AUTOSTART)
    if value:
        os.makedirs(os.path.dirname(AUTOSTART), exist_ok=True)
        with open(AUTOSTART, 'w', encoding='utf-8') as f:
            f.write(desktop_entry(' --background') + 'X-GNOME-Autostart-enabled=true\n')
    elif os.path.exists(AUTOSTART):
        os.remove(AUTOSTART)
    return value


KEYS_SCHEMA = 'org.gnome.settings-daemon.plugins.media-keys'
KEYS_PATH = '/org/gnome/settings-daemon/plugins/media-keys/custom-keybindings/ring-menu/'


def open_command():
    """What a desktop shortcut runs. The first half is quick because it doesn't start Python."""
    return "sh -c 'gdbus call --session --dest %s --object-path /%s --method org.freedesktop.Application.ActivateAction open [] {} || \"%s\" --open'" % (ID, ID.replace('.', '/'), program())


def desktop_shortcut(combo):
    """Asks GNOME to open the ring on a key press, for sessions where apps may not listen themselves. False when this isn't GNOME. None removes it."""
    source = Gio.SettingsSchemaSource.get_default()
    if not source or not source.lookup(KEYS_SCHEMA, True) or not source.lookup(KEYS_SCHEMA + '.custom-keybinding', True) or not any(d in DESKTOP for d in ('gnome', 'unity', 'budgie')):
        return False
    all_keys, mine = Gio.Settings.new(KEYS_SCHEMA), Gio.Settings.new_with_path(KEYS_SCHEMA + '.custom-keybinding', KEYS_PATH)
    listed = [p for p in all_keys.get_strv('custom-keybindings') if p != KEYS_PATH]
    if not combo and len(listed) == len(all_keys.get_strv('custom-keybindings')):
        return True
    if combo:
        mine.set_string('name', 'Ring Menu')
        mine.set_string('command', open_command())
        mine.set_string('binding', ''.join({'Win': '<Super>', 'Ctrl': '<Control>', 'Alt': '<Alt>', 'Shift': '<Shift>'}[m] for m in combo.mods) + combo.sym)
        listed.append(KEYS_PATH)
    else:
        for k in ('name', 'command', 'binding'):
            mine.reset(k)
    all_keys.set_strv('custom-keybindings', listed)
    Gio.Settings.sync()
    return True

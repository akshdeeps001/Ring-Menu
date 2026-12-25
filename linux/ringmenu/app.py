"""Ties everything together: one running copy, the tray, the hotkey, and what happens when a slice is chosen."""
import os
import sys
import time

from gi.repository import Gdk, Gio, GLib, Gtk

from . import ID, SITE, art, system
from .model import BY_SYM, Combo, Config, Problem, Shortcut
from .pictures import Pictures
from .popup import TAP, Popup
from .updater import Updater, taking_over


def combo_of(e):
    """The key press in a key event, read without Shift so that Shift + 1 is 1 and not "!". None for a lone modifier or a key we have no name for."""
    ok, val, *_ = Gdk.Keymap.get_for_display(Gdk.Display.get_default()).translate_keyboard_state(e.hardware_keycode, 0, e.group)
    sym = Gdk.keyval_name(val if ok else e.keyval) or ''
    M = Gdk.ModifierType
    mods = [m for m, bit in (('Win', M.SUPER_MASK | M.MOD4_MASK), ('Ctrl', M.CONTROL_MASK), ('Alt', M.MOD1_MASK), ('Shift', M.SHIFT_MASK)) if e.state & bit]
    return Combo(mods, BY_SYM[sym]) if sym in BY_SYM else None


class NoDesk:
    """Wayland keeps every app to itself: no list of windows, no key presses in other apps."""
    can_press = can_list = False
    active = staticmethod(lambda: 0)
    names_of = staticmethod(lambda w: [])
    windows = staticmethod(lambda: [])
    modifiers_down = staticmethod(lambda: False)
    idle = staticmethod(lambda: None)

    def show_desktop(self):
        raise Problem("Wayland doesn't let apps do this.")


class App(Gtk.Application):
    def __init__(self, show):
        super().__init__(application_id=ID, flags=Gio.ApplicationFlags.FLAGS_NONE)
        self.first_show, self.restart_into = show, None
        self.running = False
        for name, f in (('open', lambda: self.toggle(None, 0)), ('edit', lambda: self.show_editor(None)), ('settings', self.show_settings), ('quit', self.quit)):
            a = Gio.SimpleAction.new(name, None)
            a.connect('activate', lambda _a, _p, f=f: f())
            self.add_action(a)

    def do_activate(self):
        if self.running:
            self.show_editor(None)
            return
        self.running = True
        self.hold()                     # there may be no window for hours
        self.x11 = 'X11' in type(Gdk.Display.get_default()).__name__
        self.config, self.editor = Config(), None
        first, problem = self.config.load()
        self.notices = system.Notices()
        self._watch_look()
        self.pictures = Pictures(self.config.folder, self._picture_ready)
        self.volume = system.Volume(lambda v: self.popup.show_volume(v))
        self._index = None
        self.trigger, self.mouse_works = None, False
        if self.x11:
            from .x11 import Desk, Trigger
            self.desk = Desk()
            self.trigger = Trigger(self._mouse_pressed, lambda n: self._soon(self.popup.scroll, n), self._hotkey_pressed)
            self.mouse_works = self.trigger.set_button(self.config.mouse)
        else:
            self.desk = NoDesk()
        self.popup = Popup(self)
        if os.path.isfile(system.program()):
            system.install_files()
            if system.starts_at_login():
                system.starts_at_login(True)      # if the file was moved, keep the entry pointing at it
        self.updates = Updater(self)
        self._build_tray()
        self.hotkey_active = False
        if self.x11:
            system.desktop_shortcut(None)         # left from a Wayland session, it would hold the key
        self.resume_hotkey()
        if first:
            self.config.items = self._default_ring()
            self.save()
        if problem:
            self.notices.show(problem)
        if self.first_show == 'open':
            self.toggle(None, 0)
        elif self.first_show == 'edit' or first or not self.hotkey_active and self.x11:
            self.show_editor(None)
        if self.x11 and not self.hotkey_active:
            self.notices.show(str(Combo.parse(self.config.hotkey)) + ' is used by another app. Pick another hotkey in Settings.')
        if self.x11 and not self.mouse_works:
            self.notices.show('That mouse button is used by another app. Pick another in Settings.')
        self.updates.arrived()
        self.updates.start()

    @staticmethod
    def _soon(f, *args):
        def run():
            f(*args)
            return False
        GLib.idle_add(run, priority=GLib.PRIORITY_HIGH)

    def _default_ring(self):
        r = []

        def app(found, name=None):
            if found:
                r.append(Shortcut(name or found[1], 'app:' + found[0]))
        app(system.file_manager(), 'Files')
        r.append(Shortcut('Downloads', GLib.get_user_special_dir(GLib.UserDirectory.DIRECTORY_DOWNLOAD) or os.path.expanduser('~/Downloads')))
        app(system.first_app('org.gnome.Ptyxis.desktop', 'org.gnome.Console.desktop', 'org.gnome.Terminal.desktop', 'org.kde.konsole.desktop', 'xfce4-terminal.desktop', 'mate-terminal.desktop', 'org.gnome.Terminator.desktop', 'debian-xterm.desktop', 'xterm.desktop'), 'Terminal')
        app(system.default_app('x-scheme-handler/https'))
        app(system.first_app('org.gnome.TextEditor.desktop', 'org.gnome.gedit.desktop', 'org.kde.kate.desktop', 'org.kde.kwrite.desktop', 'org.x.editor.desktop', 'org.xfce.mousepad.desktop', 'pluma.desktop'))
        app(system.first_app('org.gnome.Calculator.desktop', 'org.kde.kcalc.desktop', 'org.mate.mate-calc.desktop', 'galculator.desktop'), 'Calculator')
        app(system.first_app('org.gnome.Settings.desktop', 'gnome-control-center.desktop', 'systemsettings.desktop', 'cinnamon-settings.desktop', 'xfce-settings-manager.desktop', 'matecc.desktop'), 'Settings')
        if self.desk.can_list:
            r.append(Shortcut('Open windows', 'windows:'))
        return r + [Shortcut('Recent files', 'recent:'), Shortcut('Screenshot', 'action:screenshot'), Shortcut('Play / Pause', 'action:playpause')]

    # ---- Look ----

    def _watch_look(self):
        self.look_changed()
        GLib.timeout_add_seconds(20, lambda: self.look_changed())      # right after signing in, the desktop may not be ready to say yet
        Gtk.Settings.get_default().connect('notify::gtk-theme-name', self.look_changed)
        try:
            self.portal = Gio.bus_get_sync(Gio.BusType.SESSION, None)
            self.portal.signal_subscribe('org.freedesktop.portal.Desktop', 'org.freedesktop.portal.Settings', 'SettingChanged', None, 'org.freedesktop.appearance', Gio.DBusSignalFlags.NONE, self.look_changed)
        except GLib.Error:
            pass

    def look_changed(self, *_):
        self._dark, self._accent = system.is_dark(), system.accent()
        art.FONT = system.font()
        if self.editor:
            self.editor.apply_theme()

    def theme(self):
        c = self.config
        return art.Theme(self._dark if c.theme == 'auto' else c.theme == 'dark', art.rgb(c.accent) if c.accent else self._accent or art.rgb('#3E63DD'))

    def _picture_ready(self, _key):
        self.popup.queue_draw()
        if self.editor:
            self.editor.win.queue_draw()

    # ---- Opening the ring ----

    def toggle(self, held, wait):
        if self.popup.open:
            self.popup.close_ring()
        else:
            self.popup.open_ring(held, wait)

    # The middle button has already been held for a moment by the time this runs, so it needs no further wait.
    def _mouse_pressed(self):
        self._soon(self.toggle, lambda: self.trigger.held, 0 if self.config.mouse == 'middle' and self.trigger.sync else TAP)

    def _hotkey_pressed(self):
        self._soon(self.toggle, lambda: self.trigger.key_held, TAP)

    def set_mouse(self, mode):
        self.config.mouse = mode
        self.mouse_works = bool(self.trigger) and bool(self.trigger.set_button(mode))
        self.save()
        return self.mouse_works

    def _register(self, combo):
        return bool(self.trigger.set_key(combo)) if self.trigger else system.desktop_shortcut(combo)

    def suspend_hotkey(self):
        if self.hotkey_active and self.trigger:
            self.trigger.set_key(None)
            self.hotkey_active = False

    def resume_hotkey(self):
        if not self.hotkey_active:
            self.hotkey_active = self._register(Combo.parse(self.config.hotkey))

    def is_hotkey(self, e):
        c = combo_of(e)
        return bool(c) and c.save() == self.config.hotkey

    def try_hotkey(self, combo):
        self.suspend_hotkey()
        if not self._register(combo):
            return False
        self.hotkey_active = True
        self.config.hotkey = combo.save()
        self.save()
        return True

    # ---- Launching ----

    def launch(self, s, target):
        """Waits for Alt, Ctrl, Shift and Super to come up first, so they don't leak into what is being opened.
        Keys and text are only sent once the window they are meant for is really in front."""
        name, limit = s.name or 'This shortcut', time.monotonic() + 1.5

        def tick():
            late, front = time.monotonic() >= limit, not s.needs_window or (target and self.desk.active() == target)
            held = self.desk.modifiers_down()
            if not late and (held or not front):
                return True
            if not front or (s.needs_window and held):
                self.notices.show(name + " wasn't sent, because the window you were in is no longer in front.")
                return False
            try:
                if s.kind == 'keys':
                    self.desk.press(Combo.parse_all(s.payload))
                elif s.kind == 'text':
                    self.desk.type(s.payload)
                else:
                    system.launch(s, self.desk)
            except Problem as e:
                self.notices.show(name + " didn't work. " + str(e))
            return False
        if s.needs_window and not self.desk.can_press:
            self.notices.show(name + " didn't work. Wayland doesn't let apps press keys in other apps.")
        elif tick():
            GLib.timeout_add(20, tick)

    def icon_for(self, names):
        """The icon of the app a window belongs to."""
        a = self.app_for(names)
        return 'app:' + a if a else None

    def app_for(self, names):
        if self._index is None:
            self._index = {}
            for _, i in system.installed():
                a = system.app_info(i)
                wm = a.get_startup_wm_class() if a else None
                for k in (wm, i[:-8], i[:-8].split('.')[-1], os.path.basename((a.get_executable() if a else None) or '')):
                    if k:
                        self._index.setdefault(k.lower(), i)
        return next((self._index[n] for n in names if n in self._index), None)

    def save(self):
        try:
            self.config.save()
        except OSError as e:
            self.notices.show("Your changes couldn't be saved. " + (e.strerror or str(e)))

    def open_site(self):
        try:
            Gio.AppInfo.launch_default_for_uri(SITE + '#download', None)
        except GLib.Error as e:
            self.notices.show(e.message)

    # ---- Editor ----

    def show_editor(self, select):
        """Opens the editor, on a given shortcut if there is one."""
        if not self.editor:
            from .editor import Editor
            self.editor = Editor(self)
        self.editor.win.present_with_time(Gdk.CURRENT_TIME)
        if select:
            self.editor.reveal(select)

    def show_settings(self):
        self.show_editor(None)
        self.editor.show_settings(True)

    def quiet(self):
        """Nobody is choosing or editing anything right now."""
        return not self.popup.open and not self.editor

    def idle(self):
        """Seconds since the keyboard or mouse was used. Where that can't be known, a quiet ring has to do."""
        i = self.desk.idle()
        if i is None:
            try:
                i = system.call(Gio.BusType.SESSION, 'org.gnome.Mutter.IdleMonitor', '/org/gnome/Mutter/IdleMonitor/Core', 'org.gnome.Mutter.IdleMonitor', 'GetIdletime').unpack()[0] / 1000
            except GLib.Error:
                i = 1e9
        return i

    # ---- Tray ----

    def _build_tray(self):
        menu = Gtk.Menu()

        def item(label, f, kind=Gtk.MenuItem):
            i = kind(label=label)
            i.connect('activate', lambda _: f())
            menu.append(i)
            return i
        item('Edit shortcuts', lambda: self.show_editor(None))
        login = item('Start when I sign in', lambda: login.get_active() != system.starts_at_login() and system.starts_at_login(login.get_active()), Gtk.CheckMenuItem)
        update = item('Check for updates', lambda: (self.show_settings(), self.updates.found or self.updates.check(True)))
        menu.append(Gtk.SeparatorMenuItem())
        item('Quit', self.quit)
        menu.show_all()

        def fresh(*_):
            login.set_active(system.starts_at_login())
            update.set_label('Update to version ' + self.updates.found.version if self.updates.found else 'Check for updates')
        menu.connect('show', fresh)
        fresh()
        self.refresh_tray, self.tray, self.menu = fresh, None, menu
        self.updates.changed.append(fresh)
        import gi
        for name in ('AyatanaAppIndicator3', 'AppIndicator3'):
            try:
                gi.require_version(name, '0.1')
                I = getattr(__import__('gi.repository', fromlist=[name]), name)
            except (ImportError, ValueError, AttributeError):
                continue
            self.tray = I.Indicator.new('ring-menu', ID, I.IndicatorCategory.APPLICATION_STATUS)
            self.tray.set_status(I.IndicatorStatus.ACTIVE)
            self.tray.set_title('Ring Menu')
            self.tray.set_menu(menu)
            return
        if self.x11:
            self.tray = Gtk.StatusIcon.new_from_icon_name(ID)
            self.tray.set_tooltip_text('Ring Menu')
            self.tray.connect('activate', lambda _: self.show_editor(None))
            self.tray.connect('popup-menu', lambda icon, button, t: menu.popup(None, None, Gtk.StatusIcon.position_menu, icon, button, t))

    def quit(self):
        self.popup.close_ring()
        if self.editor:
            self.editor.win.close()
        if self.trigger:                 # the next version may need them before this process is gone
            self.trigger.set_button('off')
            self.trigger.set_key(None)
        super().quit()


def main():
    args = sys.argv[1:]
    if '--version' in args:
        from . import VERSION
        print(VERSION)
        return 0
    if '--install' in args or '--uninstall' in args:
        return system.install(remove='--uninstall' in args)
    if not Gtk.init_check(None)[0] or not Gdk.Display.get_default():
        print('Ring Menu needs a desktop to run on. Start it from your app menu.', file=sys.stderr)
        return 1
    GLib.set_prgname(ID)
    GLib.set_application_name('Ring Menu')
    show = 'open' if '--open' in args else 'quit' if '--quit' in args else 'none' if '--background' in args else 'edit'
    limit = time.monotonic() + 15
    while True:
        app = App(show)
        app.register(None)
        if not app.get_is_remote():
            break
        if not taking_over() or time.monotonic() > limit:     # already running: that one does it
            if show != 'none':
                app.activate_action(show, None)
                Gio.bus_get_sync(Gio.BusType.SESSION, None).flush_sync(None)
            return 0
        time.sleep(0.2)                  # the version before this one is still closing
    if show == 'quit':
        return 0
    code = app.run([sys.argv[0]])
    if app.restart_into:
        app.updates.hand_over(app.restart_into)
    return code

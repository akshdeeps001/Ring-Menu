"""Everything that needs X11 directly: the global mouse button and hotkey, other apps' windows, and pressing keys in them."""
import ctypes as C
import os
import select
import threading
import time
from collections import deque

from .model import MODIFIER_SYMS, Combo, Problem

HOLD, DRAG = 0.2, 8            # seconds, and how far the pointer may move meanwhile
SHIFT, LOCK, CTRL, ALT, NUM, SUPER = 1, 2, 4, 8, 16, 64
MOD_BITS = {'Shift': SHIFT, 'Ctrl': CTRL, 'Alt': ALT, 'Win': SUPER}
LOCKS = (0, LOCK, NUM, LOCK | NUM)     # Caps Lock and Num Lock must not matter
BUTTONS = {'middle': (2, 0), 'back': (8, 0), 'forward': (9, 0), 'ctrl-right': (3, CTRL)}
PRESS, RELEASE, KEY_PRESS, KEY_RELEASE, GENERIC = 4, 5, 2, 3, 35
RAW_RELEASE, RAW_MOTION = 16, 17
ASYNC_POINTER, REPLAY_POINTER = 0, 2

UL, PTR = C.c_ulong, C.c_void_p


class ButtonEvent(C.Structure):       # key events have the same layout
    _fields_ = [('type', C.c_int), ('serial', UL), ('send', C.c_int), ('display', PTR), ('window', UL), ('root', UL), ('sub', UL), ('time', UL),
                ('x', C.c_int), ('y', C.c_int), ('x_root', C.c_int), ('y_root', C.c_int), ('state', C.c_uint), ('button', C.c_uint), ('same', C.c_int)]


class Cookie(C.Structure):
    _fields_ = [('type', C.c_int), ('serial', UL), ('send', C.c_int), ('display', PTR), ('extension', C.c_int), ('evtype', C.c_int), ('cookie', C.c_uint), ('data', PTR)]


class ClientMessage(C.Structure):
    _fields_ = [('type', C.c_int), ('serial', UL), ('send', C.c_int), ('display', PTR), ('window', UL), ('message', UL), ('format', C.c_int), ('data', C.c_long * 5)]


class Event(C.Union):
    _fields_ = [('type', C.c_int), ('button', ButtonEvent), ('cookie', Cookie), ('client', ClientMessage), ('pad', C.c_long * 24)]


class ErrorEvent(C.Structure):
    _fields_ = [('type', C.c_int), ('display', PTR), ('resource', UL), ('serial', UL), ('code', C.c_ubyte), ('request', C.c_ubyte), ('minor', C.c_ubyte)]


class Valuators(C.Structure):
    _fields_ = [('mask_len', C.c_int), ('mask', C.POINTER(C.c_ubyte)), ('values', C.POINTER(C.c_double))]


class RawEvent(C.Structure):
    _fields_ = [('type', C.c_int), ('serial', UL), ('send', C.c_int), ('display', PTR), ('extension', C.c_int), ('evtype', C.c_int), ('time', UL),
                ('device', C.c_int), ('source', C.c_int), ('detail', C.c_int), ('flags', C.c_int), ('valuators', Valuators), ('raw', C.POINTER(C.c_double))]


class EventMask(C.Structure):
    _fields_ = [('device', C.c_int), ('mask_len', C.c_int), ('mask', C.POINTER(C.c_ubyte))]


class AnyClass(C.Structure):
    _fields_ = [('type', C.c_int), ('source', C.c_int)]


class AxisClass(C.Structure):
    _fields_ = [('type', C.c_int), ('source', C.c_int), ('number', C.c_int), ('label', UL), ('min', C.c_double), ('max', C.c_double), ('value', C.c_double), ('resolution', C.c_int), ('mode', C.c_int)]


class DeviceInfo(C.Structure):
    _fields_ = [('id', C.c_int), ('name', C.c_char_p), ('use', C.c_int), ('attachment', C.c_int), ('enabled', C.c_int), ('count', C.c_int), ('classes', C.POINTER(C.POINTER(AnyClass)))]


class KeyboardState(C.Structure):
    _fields_ = [('group', C.c_ubyte), ('locked_group', C.c_ubyte), ('base_group', C.c_ushort), ('latched_group', C.c_ushort), ('mods', C.c_ubyte), ('base_mods', C.c_ubyte),
                ('latched_mods', C.c_ubyte), ('locked_mods', C.c_ubyte), ('compat', C.c_ubyte), ('grab_mods', C.c_ubyte), ('compat_grab', C.c_ubyte), ('lookup', C.c_ubyte), ('compat_lookup', C.c_ubyte), ('buttons', C.c_ushort)]


class IdleInfo(C.Structure):
    _fields_ = [('window', UL), ('state', C.c_int), ('kind', C.c_int), ('since', UL), ('idle', UL), ('mask', UL)]


def _library(name, functions):
    lib = C.CDLL(name)
    for f, (result, *args) in functions.items():
        fn = getattr(lib, f)
        fn.restype, fn.argtypes = result, args
    return lib


I, IP, ULP = C.c_int, C.POINTER(C.c_int), C.POINTER(UL)
HANDLER = C.CFUNCTYPE(I, PTR, C.POINTER(ErrorEvent))
X = _library('libX11.so.6', {
    'XInitThreads': (I,), 'XOpenDisplay': (PTR, C.c_char_p), 'XDefaultRootWindow': (UL, PTR), 'XConnectionNumber': (I, PTR), 'XPending': (I, PTR), 'XNextEvent': (I, PTR, C.POINTER(Event)),
    'XDisplayWidth': (I, PTR, I), 'XSync': (I, PTR, I), 'XFlush': (I, PTR), 'XFree': (I, PTR), 'XSetErrorHandler': (PTR, PTR), 'XInternAtom': (UL, PTR, C.c_char_p, I),
    'XGrabButton': (I, PTR, C.c_uint, C.c_uint, UL, I, C.c_uint, I, I, UL, UL), 'XUngrabButton': (I, PTR, C.c_uint, C.c_uint, UL), 'XUngrabPointer': (I, PTR, UL), 'XAllowEvents': (I, PTR, I, UL),
    'XGrabKey': (I, PTR, I, C.c_uint, UL, I, I, I), 'XUngrabKey': (I, PTR, I, C.c_uint, UL),
    'XQueryPointer': (I, PTR, UL, ULP, ULP, IP, IP, IP, IP, C.POINTER(C.c_uint)), 'XGetEventData': (I, PTR, C.POINTER(Cookie)), 'XFreeEventData': (None, PTR, C.POINTER(Cookie)),
    'XQueryExtension': (I, PTR, C.c_char_p, IP, IP, IP), 'XStringToKeysym': (UL, C.c_char_p), 'XKeysymToKeycode': (C.c_ubyte, PTR, UL),
    'XkbKeycodeToKeysym': (UL, PTR, C.c_ubyte, C.c_uint, C.c_uint), 'XkbGetState': (I, PTR, C.c_uint, C.POINTER(KeyboardState)), 'XkbSetDetectableAutoRepeat': (I, PTR, I, IP),
    'XDisplayKeycodes': (I, PTR, IP, IP), 'XGetKeyboardMapping': (ULP, PTR, C.c_ubyte, I, IP), 'XChangeKeyboardMapping': (I, PTR, I, I, ULP, I),
    'XGetWindowProperty': (I, PTR, UL, UL, C.c_long, C.c_long, I, UL, ULP, IP, ULP, ULP, C.POINTER(PTR)), 'XSendEvent': (I, PTR, UL, I, C.c_long, C.POINTER(Event))})
XI = _library('libXi.so.6', {'XISelectEvents': (I, PTR, UL, C.POINTER(EventMask), I), 'XIQueryVersion': (I, PTR, IP, IP),
                              'XIQueryDevice': (C.POINTER(DeviceInfo), PTR, I, IP), 'XIFreeDeviceInfo': (None, PTR)})
TEST = _library('libXtst.so.6', {'XTestFakeKeyEvent': (I, PTR, C.c_uint, I, UL)})
try:
    SAVER = _library('libXss.so.1', {'XScreenSaverQueryInfo': (I, PTR, UL, C.POINTER(IdleInfo))})
except OSError:
    SAVER = None

_mine, _errors, _previous = set(), {}, None


@HANDLER
def _on_error(display, event):
    # Windows vanish while we ask about them; that must not end the app. Errors on GTK's own connection still go to GTK.
    if display in _mine:
        _errors[display] = event.contents.code
        return 0
    return C.cast(_previous, HANDLER)(display, event) if _previous else 0


def _open():
    global _previous
    d = X.XOpenDisplay(None)
    if not d:
        raise Problem("The screen couldn't be opened.")
    if not _mine:
        _previous = X.XSetErrorHandler(C.cast(_on_error, PTR))
    _mine.add(d)
    return d


class Trigger(threading.Thread):
    """Watches one mouse button and one hotkey everywhere, on its own connection and thread so a busy window never makes the pointer lag.
    The middle button only counts once it has been held still for a moment. Until then X keeps the press back, and quick clicks and drags get the original."""

    def __init__(self, pressed, scrolled, hotkey):
        super().__init__(daemon=True)
        self.pressed, self.scrolled, self.hotkey = pressed, scrolled, hotkey     # all three are called on this thread
        self.held = self.key_held = False
        self.d = _open()
        self.root = X.XDefaultRootWindow(self.d)
        self.jobs, (self.wake_r, self.wake_w) = deque(), os.pipe()
        self.button, self.key, self.waiting, self.moved, self.until = None, None, False, 0.0, 0.0
        op, a, b = C.c_int(), C.c_int(), C.c_int()
        major, minor = C.c_int(2), C.c_int(2)
        self.raw = bool(X.XQueryExtension(self.d, b'XInputExtension', C.byref(op), C.byref(a), C.byref(b))) and XI.XIQueryVersion(self.d, C.byref(major), C.byref(minor)) == 0
        self.xi, self.axes, self.first = op.value, {}, {}
        self.wide = X.XDisplayWidth(self.d, 0)
        X.XkbSetDetectableAutoRepeat(self.d, 1, None)
        self._watch(False)
        self.start()

    def _do(self, job, wait=False):
        done, box = threading.Event(), []

        def run():
            box.append(job())
            done.set()
        self.jobs.append(run)
        os.write(self.wake_w, b'x')
        if wait:
            done.wait(3)
            return box[0] if box else None

    def set_button(self, mode):
        """True when the button is ours; False when another program has it."""
        return self._do(lambda: self._set_button(mode), True)

    def set_key(self, combo):
        """combo is a Combo or None. False when another program has it."""
        return self._do(lambda: self._set_key(combo), True)

    def _checked(self):
        X.XSync(self.d, 0)
        return _errors.pop(self.d, 0) == 0

    def _set_button(self, mode):
        self._checked()
        if self.button:
            for l in LOCKS:
                X.XUngrabButton(self.d, self.button[0], self.button[1] | l, self.root)
        self.button = b = BUTTONS.get(mode)
        self.sync = mode == 'middle' and self.raw
        if b:
            for l in LOCKS:      # button press and release, pointer motion
                X.XGrabButton(self.d, b[0], b[1] | l, self.root, 0, 4 | 8 | 64, 0 if self.sync else 1, 1, 0, 0)
        return self._checked()

    def _set_key(self, combo):
        self._checked()
        if self.key:
            for l in LOCKS:
                X.XUngrabKey(self.d, self.key[0], self.key[1] | l, self.root)
        self.key = None
        if combo:
            code = X.XKeysymToKeycode(self.d, X.XStringToKeysym(combo.sym.encode()))
            if not code:
                return False
            self.key = (code, sum(MOD_BITS[m] for m in combo.mods))
            for l in LOCKS:
                X.XGrabKey(self.d, code, self.key[1] | l, self.root, 0, 1, 1)
            if not self._checked():
                for l in LOCKS:
                    X.XUngrabKey(self.d, code, self.key[1] | l, self.root)
                self.key = None
                self._checked()
                return False
        return self._checked()

    def _watch(self, motion):
        """Raw events still arrive while the press is held back. Motion only when needed, as it would wake us at every move."""
        if not self.raw:
            return
        bits = (C.c_ubyte * 4)()
        for e in (RAW_RELEASE,) + ((RAW_MOTION,) if motion else ()):
            bits[e >> 3] |= 1 << (e & 7)
        m = EventMask(0, 4, C.cast(bits, C.POINTER(C.c_ubyte)))
        XI.XISelectEvents(self.d, self.root, C.byref(m), 1)
        X.XFlush(self.d)

    def run(self):
        e, fd = Event(), X.XConnectionNumber(self.d)
        while True:
            while X.XPending(self.d):
                X.XNextEvent(self.d, C.byref(e))
                self._event(e)
            left = max(0, self.until - time.monotonic()) if self.waiting else None
            if left == 0:
                self._decide(True)
                continue
            if self.wake_r in select.select([fd, self.wake_r], [], [], left)[0]:
                os.read(self.wake_r, 1)
                self.jobs.popleft()()

    def _event(self, e):
        if e.type == GENERIC and e.cookie.extension == self.xi:
            if self.waiting and X.XGetEventData(self.d, C.byref(e.cookie)):
                r = C.cast(e.cookie.data, C.POINTER(RawEvent)).contents
                kind, detail, moved = e.cookie.evtype, r.detail, 0.0
                if kind == RAW_MOTION and r.valuators.mask_len:
                    n = 0
                    for axis in (0, 1):
                        if r.valuators.mask[0] & (1 << axis):
                            moved += self._distance(r.source, axis, r.valuators.values[n])
                            n += 1
                X.XFreeEventData(self.d, C.byref(e.cookie))
                self.moved += moved
                if (kind == RAW_RELEASE and detail == 2) or self.moved > DRAG:
                    self._decide(False)
        elif e.type == PRESS:
            b = e.button.button
            if b in (4, 5):
                self.scrolled(1 if b == 4 else -1)
            elif self.button and b == self.button[0] and not self.held and not self.waiting:
                if self.sync:
                    self.axes, self.first = {}, {}
                    self.waiting, self.moved, self.until = True, 0.0, time.monotonic() + HOLD
                    self._watch(True)
                else:
                    self.held = True
                    self.pressed()
        elif e.type == RELEASE and self.button and e.button.button == self.button[0]:
            self.held = False
        elif e.type == KEY_PRESS and self.key and e.button.button == self.key[0]:
            if not self.key_held:
                self.key_held = True
                self.hotkey()
        elif e.type == KEY_RELEASE and self.key and e.button.button == self.key[0]:
            self.key_held = False

    def _distance(self, device, axis, value):
        """How far a motion went, in pixels. Mice send steps; tablets, touchscreens and virtual machines send positions in units of their own."""
        if device not in self.axes:
            self.axes[device], n = {}, C.c_int()
            info = XI.XIQueryDevice(self.d, device, C.byref(n))
            if info:
                for i in range(info[0].count if n.value else 0):
                    if info[0].classes[i].contents.type == 2:
                        a = C.cast(info[0].classes[i], C.POINTER(AxisClass)).contents
                        if a.mode == 1 and a.max > a.min:
                            self.axes[device][a.number] = self.wide / (a.max - a.min)
                XI.XIFreeDeviceInfo(info)
        scale = self.axes[device].get(axis)
        if scale is None:
            return abs(value)
        last = self.first.get((device, axis), value)
        self.first[device, axis] = value
        return abs(value - last) * scale

    def _decide(self, ours):
        self.waiting = False
        self._watch(False)
        if ours:
            self.held = True
        X.XAllowEvents(self.d, ASYNC_POINTER if ours else REPLAY_POINTER, 0)
        X.XFlush(self.d)
        if ours:
            self.pressed()


class Desk:
    """Other apps' windows and the keyboard. Used on the main thread only."""
    can_press = can_list = True

    def __init__(self):
        self.d = _open()
        self.root = X.XDefaultRootWindow(self.d)
        self.atoms = {}
        self.mod_codes = [c for c in (X.XKeysymToKeycode(self.d, X.XStringToKeysym(s.encode())) for s in MODIFIER_SYMS if 'Lock' not in s) if c]

    def atom(self, name):
        if name not in self.atoms:
            self.atoms[name] = X.XInternAtom(self.d, name.encode(), 0)
        return self.atoms[name]

    def prop(self, win, name):
        """A property as a list of numbers, or bytes."""
        kind, fmt, n, left, data = UL(), C.c_int(), UL(), UL(), PTR()
        if X.XGetWindowProperty(self.d, win, self.atom(name), 0, 4096, 0, 0, C.byref(kind), C.byref(fmt), C.byref(n), C.byref(left), C.byref(data)) or not data.value:
            return None
        try:
            if fmt.value == 32:
                return list(C.cast(data, ULP)[:n.value])
            return C.string_at(data, n.value * fmt.value // 8)
        finally:
            X.XFree(data)

    def active(self):
        p = self.prop(self.root, '_NET_ACTIVE_WINDOW')
        return p[0] if p and p[0] else 0

    def _is(self, win, name, *values):
        p = self.prop(win, name) or []
        return isinstance(p, list) and any(self.atom(v) in p for v in values)

    def names_of(self, win):
        """What an app ring can be for: the window's class and the program's name. Empty for the desktop and panels."""
        if not win or self._is(win, '_NET_WM_WINDOW_TYPE', '_NET_WM_WINDOW_TYPE_DESKTOP', '_NET_WM_WINDOW_TYPE_DOCK'):
            return []
        c = self.prop(win, 'WM_CLASS') or b''
        names = [x.lower() for x in reversed(c.decode('utf-8', 'replace').split('\0')) if x] if isinstance(c, bytes) else []
        pid = self.prop(win, '_NET_WM_PID')
        if pid and isinstance(pid, list):
            try:
                with open('/proc/%d/comm' % pid[0]) as f:
                    names.append(f.read().strip().lower())
            except OSError:
                pass
        return names

    def title(self, win):
        t = self.prop(win, '_NET_WM_NAME') or self.prop(win, 'WM_NAME') or b''
        return t.decode('utf-8', 'replace').rstrip('\0') if isinstance(t, bytes) else ''

    def windows(self):
        """(window, title) of every open window, the one used last first."""
        r = []
        for w in reversed(self.prop(self.root, '_NET_CLIENT_LIST_STACKING') or self.prop(self.root, '_NET_CLIENT_LIST') or []):
            pid = self.prop(w, '_NET_WM_PID') or [0]
            if pid[0] == os.getpid() or self._is(w, '_NET_WM_STATE', '_NET_WM_STATE_SKIP_TASKBAR') or self._is(w, '_NET_WM_WINDOW_TYPE', '_NET_WM_WINDOW_TYPE_DESKTOP', '_NET_WM_WINDOW_TYPE_DOCK'):
                continue
            t = self.title(w)
            if t:
                r.append((w, t))
        return r

    def _ask(self, win, message, *data):
        e = Event()
        e.client.type, e.client.window, e.client.message, e.client.format = 33, win, self.atom(message), 32
        for i, v in enumerate(data):
            e.client.data[i] = v
        X.XSendEvent(self.d, self.root, 0, 0x180000, C.byref(e))     # to the window manager
        X.XSync(self.d, 0)

    def show(self, win):
        self._ask(win, '_NET_ACTIVE_WINDOW', 2, 0, 0)

    def show_desktop(self):
        on = self.prop(self.root, '_NET_SHOWING_DESKTOP') or [0]
        self._ask(self.root, '_NET_SHOWING_DESKTOP', 0 if on[0] else 1)

    def modifiers_down(self):
        w, i, m = UL(), C.c_int(), C.c_uint()
        X.XQueryPointer(self.d, self.root, C.byref(w), C.byref(w), C.byref(i), C.byref(i), C.byref(i), C.byref(i), C.byref(m))
        return bool(m.value & (SHIFT | CTRL | ALT | SUPER))

    def idle(self):
        info = IdleInfo()
        return info.idle / 1000 if SAVER and SAVER.XScreenSaverQueryInfo(self.d, self.root, C.byref(info)) else None

    # ---- Pressing keys ----

    def _key(self, code, down):
        TEST.XTestFakeKeyEvent(self.d, code, 1 if down else 0, 0)

    def _find(self, sym):
        """(key, needs Shift) that gives a symbol in the layout in use, or None."""
        s = KeyboardState()
        X.XkbGetState(self.d, 0x100, C.byref(s))
        lo, hi = C.c_int(), C.c_int()
        X.XDisplayKeycodes(self.d, C.byref(lo), C.byref(hi))
        for level in (0, 1):
            for code in range(lo.value, hi.value + 1):
                if X.XkbKeycodeToKeysym(self.d, code, s.group, level) == sym:
                    return code, level == 1
        return None

    def press(self, combos):
        codes = {'Win': 'Super_L', 'Ctrl': 'Control_L', 'Alt': 'Alt_L', 'Shift': 'Shift_L'}
        for n, c in enumerate(combos):
            sym = X.XStringToKeysym(c.sym.encode())
            found = self._find(sym) or (X.XKeysymToKeycode(self.d, sym), False)
            if not sym or not found[0]:
                raise Problem("Your keyboard layout has no " + str(Combo([], c.key)) + ' key.')
            mods = c.mods + (['Shift'] if found[1] and 'Shift' not in c.mods else [])
            keys = [X.XKeysymToKeycode(self.d, X.XStringToKeysym(codes[m].encode())) for m in mods] + [found[0]]
            if n:
                time.sleep(0.06)          # apps need a moment between two presses
            for k in keys:
                self._key(k, True)
            for k in reversed(keys):
                self._key(k, False)
            X.XSync(self.d, 0)

    def type(self, text):
        shift = X.XKeysymToKeycode(self.d, X.XStringToKeysym(b'Shift_L'))
        spare = None
        for ch in text:
            o = ord(ch)
            sym = 0xFF0D if ch == '\n' else 0xFF09 if ch == '\t' else o if 32 <= o < 127 or 160 <= o < 256 else 0x1000000 + o
            found = self._find(sym)
            if not found:                 # not on this layout: lend it an unused key
                spare = spare or self._spare()
                if not spare:
                    continue
                self._map(spare, sym)
                time.sleep(0.05)          # apps read the new layout first
                found = (spare, False)
            code, up = found
            if up:
                self._key(shift, True)
            self._key(code, True)
            self._key(code, False)
            if up:
                self._key(shift, False)
            X.XSync(self.d, 0)
            time.sleep(0.05 if code == spare else 0.004)
        if spare:
            time.sleep(0.1)
            self._map(spare, 0)

    def _spare(self):
        lo, hi, per = C.c_int(), C.c_int(), C.c_int()
        X.XDisplayKeycodes(self.d, C.byref(lo), C.byref(hi))
        m = X.XGetKeyboardMapping(self.d, lo.value, hi.value - lo.value + 1, C.byref(per))
        try:
            for code in range(hi.value, lo.value, -1):
                at = (code - lo.value) * per.value
                if not any(m[at + i] for i in range(per.value)):
                    return code
        finally:
            X.XFree(m)
        return None

    def _map(self, code, sym):
        X.XChangeKeyboardMapping(self.d, code, 2, (UL * 2)(sym, sym), 1)
        X.XSync(self.d, 0)

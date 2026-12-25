"""The ring at the pointer. Tap the key or button and click a slice, or hold it, point, and let go.
A slice that leads to another ring opens it around the pointer; while holding, resting on it is enough."""
import time

import cairo
from gi.repository import Gdk, GLib, Gtk

from . import art, system
from .model import SIZES, Shortcut

TAP = 0.22        # released sooner than this, it was a tap: the ring stays open
DWELL, VOLUME = 0.35, 1.2
FRAME = 15        # milliseconds


M = Gdk.EventMask
EVENTS = M.BUTTON_PRESS_MASK | M.BUTTON_RELEASE_MASK | M.POINTER_MOTION_MASK | M.SCROLL_MASK | M.SMOOTH_SCROLL_MASK | M.ENTER_NOTIFY_MASK


class Popup(Gtk.Window):
    def __init__(self, core):
        self.x11 = core.x11
        super().__init__(type=Gtk.WindowType.POPUP if self.x11 else Gtk.WindowType.TOPLEVEL)
        self.core = core
        self.set_title('Ring Menu ring')
        self.set_app_paintable(True)
        self.set_decorated(False)
        self.set_resizable(not self.x11)
        self.set_accept_focus(True)
        visual = self.get_screen().get_rgba_visual()
        if visual:
            self.set_visual(visual)
        self.layered = False
        if not self.x11:
            self._cover()
        self.add_events(EVENTS)
        self.ring = art.Ring(core.theme(), core.pictures.get)
        self.open, self.back, self.timer, self.at, self.scrolled = False, [], 0, None, 0.0
        for name, f in (('draw', self._draw), ('button-release-event', self._up), ('scroll-event', self._wheel), ('key-press-event', self._key), ('motion-notify-event', self._motion),
                        ('enter-notify-event', self._motion), ('delete-event', lambda *a: self.close_ring() or True), ('focus-out-event', self._lost)):
            self.connect(name, f)

    # On Wayland an app can't ask where the pointer is, but a see-through window over the whole screen is told as soon as it appears.
    def _cover(self):
        try:
            import gi
            gi.require_version('GtkLayerShell', '0.1')
            from gi.repository import GtkLayerShell as L
            if L.is_supported():
                L.init_for_window(self)
                L.set_layer(self, L.Layer.OVERLAY)
                for e in (L.Edge.LEFT, L.Edge.RIGHT, L.Edge.TOP, L.Edge.BOTTOM):
                    L.set_anchor(self, e, True)
                L.set_exclusive_zone(self, -1)
                L.set_keyboard_mode(self, L.KeyboardMode.EXCLUSIVE)
                self.layered = True
        except (ImportError, ValueError, AttributeError):
            pass
        if not self.layered:
            self.maximize()

    def open_ring(self, held, wait):
        """held() tells whether the key or button is still down, or held is None for a tap. A release before `wait` seconds was a tap."""
        if self.open:
            return
        self.previous = self.core.desk.active()
        self.back, self.held, self.wait = [], held, wait
        self.ring.theme = self.core.theme()
        self._fill(self.core.config.ring_for(self.core.desk.names_of(self.previous)), None)
        self.open, self.opened, self.keys, self.mouse, self.volume_until = True, time.monotonic(), False, False, 0
        self.at, self.last, self.moved = None, None, False
        if self.x11:
            self._place(self._pointer())
        self._fade()
        if not self.x11 and self.get_realized():
            self.unrealize()                   # with the same window as last time, GTK thinks the pointer never left and doesn't say where it is
            if not self.layered:
                self.maximize()
        self.show_all()
        if self.x11:
            self._grab()
        else:
            self.present()
        self.timer = GLib.timeout_add(FRAME, self._tick, priority=GLib.PRIORITY_HIGH)

    def close_ring(self):
        if not self.open:
            return
        self.open = False
        GLib.source_remove(self.timer)
        if self.x11:
            seat = Gdk.Display.get_default().get_default_seat()
            for d in (seat.get_pointer(), seat.get_keyboard()):
                d.ungrab(Gdk.CURRENT_TIME)
        self.hide()
        Gdk.Display.get_default().flush()

    def _grab(self):
        """While the button or key that opened the ring is down it belongs to that, so this is tried again until it works."""
        if self.keys and self.mouse:
            return
        seat, win = Gdk.Display.get_default().get_default_seat(), self.get_window()
        ok = Gdk.GrabStatus.SUCCESS
        if not self.keys:
            self.keys = seat.get_keyboard().grab(win, Gdk.GrabOwnership.NONE, True, Gdk.EventMask.KEY_PRESS_MASK | Gdk.EventMask.KEY_RELEASE_MASK, None, Gdk.CURRENT_TIME) == ok
        if not self.mouse:
            self.mouse = seat.get_pointer().grab(win, Gdk.GrabOwnership.NONE, False, EVENTS, None, Gdk.CURRENT_TIME) == ok

    # ---- Size and place ----

    def _pointer(self):
        if self.x11:
            _, x, y = Gdk.Display.get_default().get_default_seat().get_pointer().get_position()
            return x, y
        return self.at

    def _place(self, p):
        """Centres the ring on a point, sized for that screen and kept fully inside it."""
        if self.x11:
            a = Gdk.Display.get_default().get_monitor_at_point(p[0], p[1]).get_geometry()
        else:
            a = Gdk.Rectangle()
            a.x = a.y = 0
            a.width, a.height = self.get_allocated_width(), self.get_allocated_height()
        room, reach = min(a.width, a.height), self.ring.outer + art.POP + 6
        k = SIZES[self.core.config.size] * max(0.8, min(1.6, room / 820))
        self.k = k = min(k, room / (2 * reach))
        keep = reach * k                       # the shadow may run off the screen, slices may not
        clamp = lambda v, lo, hi: (lo + hi) / 2 if hi < lo else max(lo, min(hi, v))
        cx, cy = clamp(p[0], a.x + keep, a.x + a.width - keep), clamp(p[1], a.y + keep, a.y + a.height - keep)
        if self.x11:
            size = int(art.EXTENT * k + 0.5)
            x, y = int(round(cx - size / 2)), int(round(cy - size / 2))
            self.resize(size, size)
            self.set_size_request(size, size)
            self.move(x, y)
            if self.get_window():
                self.get_window().move_resize(x, y, size, size)
            self.origin = (x, y)
            self.middle = (size / 2, size / 2)
            if not self.get_screen().is_composited():
                self._cut(size)
        else:
            self.origin, self.middle = (0, 0), (cx, cy)
        self.last, self.moved = p, False       # nothing is picked until the pointer moves

    def _cut(self, size):
        """Without a compositor nothing can be see-through, so the window itself gets the ring's shape."""
        s = cairo.ImageSurface(cairo.FORMAT_A1, size, size)
        c = cairo.Context(s)
        c.arc(size / 2, size / 2, (self.ring.outer + art.POP + 2) * self.k, 0, art.TAU)
        c.fill()
        self.shape_combine_region(Gdk.cairo_region_create_from_surface(s))

    def _fade(self):
        self.shown = time.monotonic() if Gtk.Settings.get_default().get_property('gtk-enable-animations') else 0

    # ---- Rings inside rings ----

    def _fill(self, items, title):
        self.ring.items, self.ring.title = items, title
        self.ring.reset()
        self.hot_since = time.monotonic()

    def _enter(self, s, around):
        self.ring.empty_text = 'Nothing here yet'
        if s.kind == 'main':
            items = self.core.config.items
        elif s.kind == 'windows':
            items, self.ring.empty_text = self._windows(), 'No open windows' if self.core.desk.can_list else 'Wayland hides other windows'
        elif s.kind == 'recent':
            items, self.ring.empty_text = system.recent(), 'No recent files'
        else:
            items = s.items or []
        self.back.append((self.ring.items, self.ring.title))
        self._fill(items, s.name)
        self._again(around)

    def _windows(self):
        r = []
        for w, title in self.core.desk.windows()[:12]:
            r.append(Shortcut(title, 'window:%d' % w, icon=self.core.icon_for(self.core.desk.names_of(w))))
        return r

    def _go_back(self):
        if not self.back:
            self.close_ring()
            return
        self._fill(*self.back.pop())
        self._again(True)

    def _again(self, around):
        p = self._pointer() or self.last
        if around and p:
            self._place(p)
        else:
            self.last, self.moved = p, False
        self._fade()
        self.queue_draw()

    # ---- Pointing and choosing ----

    def _tick(self):
        if not self.open:
            return False
        now = time.monotonic()
        if self.x11:
            self._grab()
        elif self.at is None and now - self.opened > 0.4 and self.get_allocated_width() > 100:
            self.at = (self.get_allocated_width() / 2, self.get_allocated_height() / 2)     # a touch screen or a pointer elsewhere
        if self.last is None:
            if self.at is None or self.get_allocated_width() < 100:
                return True
            self._place(self.at)
            self._fade()
            self.queue_draw()
        if self.ring.volume >= 0 and now > self.volume_until:
            self.ring.volume = -1
            self.queue_draw()
        p = self._pointer()
        if not self.moved and abs(p[0] - self.last[0]) + abs(p[1] - self.last[1]) > 5:
            self.moved = True
        if self.moved and p != self.last:
            self.last = p
            # While the key or button is held only the direction matters, so a quick flick is enough.
            hot = self._hit(p, self.held is not None)
            if hot != self.ring.hot:
                self.ring.hot, self.hot_since = hot, now
                self.queue_draw()
        if self.held:
            hot = self.ring.hot
            if not self.held():
                self.held = None
                if now - self.opened > self.wait and hot >= 0:
                    self._choose(hot, True)
            elif hot >= 0 and self.ring.items[hot].opens_ring and now - self.hot_since > DWELL:
                self._enter(self.ring.items[hot], True)
        if self.open and (self.ring.step(self.shown > 0) or now - self.shown < 0.16):
            self.queue_draw()
        return self.open

    def _hit(self, p, any_distance):
        return self.ring.hit((p[0] - self.origin[0] - self.middle[0]) / self.k, (p[1] - self.origin[1] - self.middle[1]) / self.k, any_distance)

    def _choose(self, i, around):
        if not 0 <= i < len(self.ring.items):
            return
        s = self.ring.items[i]
        if s.opens_ring:
            self._enter(s, around)
            return
        self.close_ring()
        self.core.launch(s, self.previous)

    def _motion(self, _w, e):
        if not self.x11:
            self.at = (e.x, e.y)
        return True

    def _up(self, _w, e):
        if not self.open or self.last is None:
            return True
        hit = self._hit((e.x_root, e.y_root) if self.x11 else (e.x, e.y), False)
        if e.button == 3:
            s = self.ring.items[hit] if hit >= 0 else None
            self.close_ring()
            self.core.show_editor(s)
        elif e.button == 1:
            if hit >= 0:
                self._choose(hit, True)
            elif hit == art.CENTER:
                if not self.ring.items and not self.back:
                    self.close_ring()
                    self.core.show_editor(None)
                else:
                    self._go_back()
            else:
                self.close_ring()
        return True

    def _lost(self, *_):
        # On Wayland a click on another screen takes the focus away. On X11 the ring never has it.
        # A keyboard layout change takes it away for an instant too, so look again before closing.
        if not self.x11 and self.open and time.monotonic() - self.opened > 0.5:
            GLib.timeout_add(200, lambda: self.open and not self.has_toplevel_focus() and self.close_ring() or False)
        return False

    def _wheel(self, _w, e):
        if e.direction == Gdk.ScrollDirection.SMOOTH:
            self.scrolled -= e.delta_y
            n = int(self.scrolled)
            self.scrolled -= n
        else:
            n = {Gdk.ScrollDirection.UP: 1, Gdk.ScrollDirection.DOWN: -1}.get(e.direction, 0)
        self.scroll(n)
        return True

    def scroll(self, n):
        if self.open and n:
            self.core.volume.step(n)

    def show_volume(self, v):
        if self.open:
            self.ring.volume, self.volume_until = v, time.monotonic() + VOLUME
            self.queue_draw()

    def _key(self, _w, e):
        k, n, hot = Gdk.keyval_name(e.keyval) or '', len(self.ring.items), self.ring.hot
        if self.last is None:
            return True
        if k == 'Escape' or self.core.is_hotkey(e):
            self.close_ring()
        elif k == 'BackSpace':
            self._go_back()
        elif k in ('Return', 'KP_Enter', 'space'):
            self._choose(hot, False)
        elif k in ('plus', 'equal', 'KP_Add'):
            self.scroll(1)
        elif k in ('minus', 'KP_Subtract'):
            self.scroll(-1)
        elif n and k in ('Right', 'Down', 'Tab'):
            self.ring.hot = 0 if hot < 0 else (hot + 1) % n
        elif n and k in ('Left', 'Up', 'ISO_Left_Tab'):
            self.ring.hot = n - 1 if hot < 0 else (hot - 1) % n
        else:
            d = k[3:] if k.startswith('KP_') else k
            if len(d) == 1 and d in '123456789':
                self._choose(int(d) - 1, False)
        return True

    # ---- Drawing ----

    def _draw(self, _w, cr):
        cr.set_operator(cairo.OPERATOR_SOURCE)
        cr.set_source_rgba(0, 0, 0, 0)
        cr.paint()
        cr.set_operator(cairo.OPERATOR_OVER)
        if self.last is None:
            return True
        t = min(1, (time.monotonic() - self.shown) / 0.13)
        ease = 1 - (1 - t) ** 3
        cr.translate(*self.middle)
        k = self.k * (0.82 + 0.18 * ease)
        cr.scale(k, k)
        if t < 1:
            cr.push_group()
        self.ring.draw(cr)
        if t < 1:
            cr.pop_group_to_source()
            cr.paint_with_alpha(t)
        return True

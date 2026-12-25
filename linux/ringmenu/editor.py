"""The window where rings are made: the ring itself on the left, and adding, editing or settings on the right."""
import os

import cairo
from gi.repository import Gdk, Gio, GLib, Gtk, Pango

from . import VERSION, art, system
from .model import ACTIONS, MAX_ITEMS, MODIFIER_SYMS, AppRing, Combo, Problem, Shortcut, describe, expand, parse_address, web
from .ready import RINGS, make, ready_for

PALETTE = (('#E5484D', 'Red'), ('#F76B15', 'Orange'), ('#E2A300', 'Amber'), ('#30A46C', 'Green'), ('#0E9AA7', 'Teal'), ('#3E63DD', 'Blue'), ('#8E4EC6', 'Purple'), ('#D6409F', 'Pink'))
MAX_TABS = 3        # more app rings than this and they move into the list
CSS = '''
.rm { background: %(page)s; color: %(text)s; font-size: 14px; }
.rm label { color: %(text)s; }
.rm label.dim { color: %(dim)s; }
.rm label.small { font-size: 12.5px; }
.rm label.head { font-size: 20px; font-weight: 600; }
.rm .foot { border-top: 1px solid %(edge)s; padding: 12px 28px; }
.rm button { background: %(field)s; color: %(text)s; border: 1px solid %(edge)s; border-radius: 6px; padding: 6px 13px; min-height: 20px; box-shadow: none; text-shadow: none; -gtk-icon-shadow: none; transition: none; }
.rm button label { color: inherit; }
.rm button:hover { border-color: %(dim)s; }
.rm button:checked, .rm button.main { background: %(accent)s; border-color: %(accent)s; color: %(on)s; }
.rm button:focus, .rm check:focus { outline: 2px solid %(accent)s; outline-offset: 1px; }
.rm button:disabled { opacity: .5; }
.rm check { background: %(field)s; border: 1px solid %(dim)s; box-shadow: none; min-width: 16px; min-height: 16px; }
.rm check:checked { background: %(accent)s; border-color: %(accent)s; color: %(on)s; }
.rm entry, .rm textview, .rm textview text { background: %(field)s; color: %(text)s; caret-color: %(text)s; box-shadow: none; }
.rm entry, .rm .box { border: 1px solid %(edge)s; border-radius: 6px; background: %(field)s; }
.rm entry { padding: 7px 10px; min-height: 20px; }
.rm entry:focus, .rm .box:focus-within { border-color: %(accent)s; }
.rm entry selection, .rm textview text selection { background: %(accent)s; color: %(on)s; }
.rm scrolledwindow, .rm viewport, .rm list { background: transparent; border: none; }
.rm list row { background: transparent; border: 1px solid transparent; border-radius: 5px; padding: 6px 8px; outline: none; }
.rm list row:hover { background: %(field)s; }
.rm list row:selected { background: %(field)s; border-color: %(accent)s; }
.rm button.swatch { padding: 0; min-width: 26px; min-height: 26px; border-radius: 15px; border: 2px solid %(page)s; }
.rm button.swatch:hover { border-color: %(edge)s; }
.rm button.swatch:checked { border-color: %(text)s; }
'''


def label(text='', *classes, wrap=False):
    w = Gtk.Label(label=text, xalign=0)
    for c in classes:
        w.get_style_context().add_class(c)
    if wrap:
        w.set_line_wrap(True)
        w.set_line_wrap_mode(Pango.WrapMode.WORD_CHAR)
    return w


def button(text, clicked):
    b = Gtk.Button(label=text)
    b.connect('clicked', lambda _: clicked())
    return b


class Flow(Gtk.Container):
    """Puts its children side by side, and on a new line when there is no more room."""
    GAP = 6

    def __init__(self, *children):
        super().__init__()
        self.set_has_window(False)
        self.kids = []
        for c in children:
            self.add(c)

    def do_child_type(self):
        return Gtk.Widget.__gtype__

    def do_add(self, w):
        self.kids.append(w)
        w.set_parent(self)

    def do_remove(self, w):
        if w in self.kids:
            self.kids.remove(w)
            w.unparent()
            self.queue_resize()

    def do_forall(self, _internal, call, *data):
        for w in list(getattr(self, 'kids', ())):
            call(w, *data)

    def _lines(self, width):
        """[(child, x, y, width, height)] and the height of it all."""
        x, y, tall, r = 0, 0, 0, []
        for c in self.kids:
            if not c.get_visible():
                continue
            size = c.get_preferred_size()[1]
            w, h = min(size.width, max(1, width)), size.height
            if x and x + w > width:
                x, y, tall = 0, y + tall + self.GAP, 0
            r.append((c, x, y, w, h))
            x, tall = x + w + self.GAP, max(tall, h)
        return [(c, x, y + (max(o[4] for o in r if o[2] == y) - h) // 2, w, h) for c, x, y, w, h in r], y + tall

    def do_get_request_mode(self):
        return Gtk.SizeRequestMode.HEIGHT_FOR_WIDTH

    def do_get_preferred_width(self):
        w = [c.get_preferred_size()[1].width for c in self.kids if c.get_visible()] or [0]
        return max(w), sum(w) + self.GAP * (len(w) - 1)

    def do_get_preferred_height_for_width(self, width):
        h = self._lines(width)[1]
        return h, h

    def do_get_preferred_height(self):
        return self.do_get_preferred_height_for_width(self.do_get_preferred_width()[1])

    def do_size_allocate(self, a):
        self.set_allocation(a)
        for c, x, y, w, h in self._lines(a.width)[0]:
            r = Gdk.Rectangle()
            r.x, r.y, r.width, r.height = a.x + x, a.y + y, w, h
            c.size_allocate(r)


def show(w, on):
    w.set_visible(bool(on))


class Pick:
    """One row in the list on the right."""

    def __init__(self, name, detail, chosen, line=None, icon=None):
        self.name, self.detail, self.chosen, self.line, self.icon = name, detail, chosen, line, icon


class Level:
    def __init__(self, items, title, multi=False):
        self.items, self.title, self.multi = items, title, multi


class Editor:
    def __init__(self, core):
        self.core, self.config = core, core.config
        self.win = w = Gtk.Window(title='Ring Menu', default_width=940, default_height=660, icon_name=system.ID)
        w.set_size_request(740, 540)
        w.get_style_context().add_class('rm')
        self.css = Gtk.CssProvider()
        Gtk.StyleContext.add_provider_for_screen(w.get_screen(), self.css, Gtk.STYLE_PROVIDER_PRIORITY_USER)
        self.ring = art.Ring(core.theme(), core.pictures.get, editing=True)
        self.path, self.app_ring, self.pressed, self.dragging, self.filling, self.choosing, self.timer = [], None, -1, False, False, False, 0
        self.apps = system.installed()
        self._build()
        self.apply_theme()
        w.connect('delete-event', lambda *_: self._closing())
        w.connect('destroy', lambda *_: self._closed())
        core.updates.changed.append(self.show_updates)
        w.show_all()
        self.path = [Level(self.config.items, 'My ring')]
        self.show_ring()
        self.show_updates()
        self.show_how()

    def _closing(self):
        self.commit()
        return False

    def _closed(self):
        if self.timer:
            GLib.source_remove(self.timer)
        self.core.updates.changed.remove(self.show_updates)
        Gtk.StyleContext.remove_provider_for_screen(self.win.get_screen(), self.css)
        self.core.resume_hotkey()
        self.core.editor = None

    items = property(lambda s: s.path[-1].items)

    @property
    def current(self):
        i = self.ring.selected
        return self.items[i] if 0 <= i < len(self.items) else None

    # ---- Layout ----

    def _build(self):
        V, H = Gtk.Orientation.VERTICAL, Gtk.Orientation.HORIZONTAL
        self.tabs = Flow()
        self.up = button('Back', self.go_up)
        self.where = label('')
        self.where.set_ellipsize(Pango.EllipsizeMode.START)
        self.remove_ring = button('Remove this ring', self._remove_ring)
        self.crumb = Gtk.Box(orientation=H, spacing=10)
        self.crumb.pack_start(self.up, False, False, 0)
        self.crumb.pack_start(self.where, True, True, 0)
        self.crumb.pack_end(self.remove_ring, False, False, 0)
        self.area = Gtk.DrawingArea(can_focus=True, hexpand=True, vexpand=True)
        self.area.get_accessible().set_name('The ring. Arrow keys choose a slice.')
        self.area.add_events(Gdk.EventMask.BUTTON_PRESS_MASK | Gdk.EventMask.BUTTON_RELEASE_MASK | Gdk.EventMask.POINTER_MOTION_MASK | Gdk.EventMask.LEAVE_NOTIFY_MASK)
        for n, f in (('draw', self._draw), ('button-press-event', self._down), ('button-release-event', self._up), ('motion-notify-event', self._move), ('leave-notify-event', self._leave), ('key-press-event', self._ring_key)):
            self.area.connect(n, f)
        hint = label('Click a slice to edit it. Drag it to move it.\nDrop files, folders or links here to add them.', 'dim', 'small', wrap=True)
        hint.set_justify(Gtk.Justification.CENTER)
        hint.set_xalign(0.5)
        left = Gtk.Box(orientation=V, spacing=8, margin_top=24, margin_bottom=16, margin_start=28, margin_end=12)
        for c, grow in ((self.tabs, False), (self.crumb, False), (self.area, True), (hint, False)):
            left.pack_start(c, grow, grow, 0)

        self.panels = Gtk.Stack(margin_top=28, margin_bottom=16, margin_start=12, margin_end=28)
        self.panels.set_size_request(350, -1)
        self.panels.add_named(self._add_panel(), 'add')
        self.panels.add_named(self._edit_panel(), 'edit')
        self.panels.add_named(self._settings_panel(), 'settings')

        self.how = label('', 'dim', wrap=True)
        self.update_button = button('', lambda: self.show_settings(True))
        foot = Gtk.Box(orientation=H, spacing=8)
        foot.get_style_context().add_class('foot')
        foot.pack_start(self.how, True, True, 0)
        foot.pack_end(button('Settings', self._settings_clicked), False, False, 0)
        foot.pack_end(self.update_button, False, False, 0)
        both = Gtk.Box(orientation=H, homogeneous=True)
        both.pack_start(left, True, True, 0)
        both.pack_start(self.panels, True, True, 0)
        page = Gtk.Box(orientation=V)
        page.pack_start(both, True, True, 0)
        page.pack_end(foot, False, False, 0)
        self.win.add(page)

        self.win.drag_dest_set(Gtk.DestDefaults.ALL, [], Gdk.DragAction.COPY | Gdk.DragAction.LINK)
        self.win.drag_dest_add_uri_targets()
        self.win.drag_dest_add_text_targets()
        self.win.connect('drag-data-received', self._dropped)

    def _add_panel(self):
        self.add_title = label('', 'head', wrap=True)
        self.search = Gtk.Entry(margin_top=8)
        self.search.connect('changed', lambda _: self.filter())
        self.search.connect('key-press-event', self._search_key)
        self.results = Gtk.ListBox(activate_on_single_click=True)
        self.results.connect('row-activated', lambda _, row: row.pick.chosen())
        self.scroll = Gtk.ScrolledWindow(hscrollbar_policy=Gtk.PolicyType.NEVER)
        self.scroll.add(self.results)
        self.empty = label('', 'dim', wrap=True)
        self.empty.set_margin_start(8)
        self.add_file = button('Choose a file', lambda: self._pick(Gtk.FileChooserAction.OPEN))
        self.add_folder = button('Choose a folder', lambda: self._pick(Gtk.FileChooserAction.SELECT_FOLDER))
        self.cancel = button('Cancel', self.show_ring)
        b = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=8)
        b.pack_start(self.add_title, False, False, 0)
        b.pack_start(self.search, False, False, 0)
        b.pack_start(self.empty, False, False, 0)
        b.pack_start(self.scroll, True, True, 0)
        b.pack_end(Flow(self.add_file, self.add_folder, self.cancel), False, False, 4)
        return b

    @staticmethod
    def _scrolled(children):
        b = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=5, margin_start=4, margin_end=14, margin_bottom=4)
        for c in children:
            b.pack_start(c, False, False, 0)
        s = Gtk.ScrolledWindow(hscrollbar_policy=Gtk.PolicyType.NEVER)
        s.add(b)
        b.set_focus_vadjustment(s.get_vadjustment())      # Tab scrolls along
        return s

    @staticmethod
    def _part(text, w, field=None):
        """A caption with what it belongs to, shown and hidden together."""
        b = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=5, margin_top=10)
        l = label(text, 'dim')
        l.set_mnemonic_widget(field or w)
        b.pack_start(l, False, False, 0)
        b.pack_start(w, False, False, 0)
        return b

    def _edit_panel(self):
        self.name, self.target, self.args = Gtk.Entry(max_length=60), Gtk.Entry(), Gtk.Entry()
        self.keys = Gtk.Entry(editable=False, placeholder_text='Click here, then press the keys')
        self.body = Gtk.TextView(accepts_tab=False, wrap_mode=Gtk.WrapMode.WORD_CHAR, left_margin=9, right_margin=9, top_margin=7, bottom_margin=7)
        frame = Gtk.ScrolledWindow(hscrollbar_policy=Gtk.PolicyType.NEVER, min_content_height=90, max_content_height=170, propagate_natural_height=True)
        frame.get_style_context().add_class('box')
        frame.add(self.body)
        self.name.connect('changed', self._named)
        for e in (self.name, self.target, self.args, self.body):
            e.connect('focus-out-event', lambda *_: self.commit() or False)
        for e in (self.name, self.target, self.args):
            e.connect('activate', lambda _: self.commit())
        self.keys.connect('focus-in-event', lambda *_: self.core.suspend_hotkey() or False)
        self.keys.connect('focus-out-event', lambda *_: self.core.resume_hotkey() or False)
        self.keys.connect('key-press-event', self._keys_pressed)
        self.target_part, self.args_part = self._part('Opens', self.target), self._part('Arguments (optional)', self.args)
        self.keys_part, self.text_part = self._part('Keys to press', self.keys), self._part('Text to type (a new line presses Enter)', frame, self.body)
        self.kind = label('', 'dim', wrap=True)
        self.inside = button('', lambda: self.current and self.go_inside(self.current))
        self.inside.set_halign(Gtk.Align.START)
        self.colors = Flow()
        self.reset_icon = button('Use the usual icon', self._reset_icon)
        self.try_it = button('Try it', self._try)
        buttons = Flow(button('Done', lambda: self.select(-1)), self.try_it, button('Remove', self._remove))
        buttons.set_margin_top(18)
        return self._scrolled([label('Edit shortcut', 'head'), self._part('Name', self.name), self.target_part, self.args_part, self.keys_part, self.text_part, self.kind, self.inside,
                               self._part('Colour', self.colors), Flow(button('Choose an icon', self._pick_icon), self.reset_icon), buttons])

    def _settings_panel(self):
        c, x11 = self.config, self.core.x11
        self.hotkey = Gtk.Entry(editable=False, width_chars=18, xalign=0.5, halign=Gtk.Align.START)
        self.hotkey_note = label('', 'dim', 'small', wrap=True)
        self.hotkey.connect('focus-in-event', self._hotkey_in)
        self.hotkey.connect('focus-out-event', self._hotkey_out)
        self.hotkey.connect('key-press-event', self._hotkey_pressed)
        row = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=5)
        row.pack_start(self.hotkey, False, False, 0)
        row.pack_start(self.hotkey_note, False, False, 0)
        self.hotkey_part = self._part('Open with the keyboard', row, self.hotkey)
        self.mouse_note = label('', 'dim', 'small', wrap=True)
        if x11:
            mouse = self._choices([('middle', 'Hold middle button'), ('back', 'Back button'), ('forward', 'Forward button'), ('ctrl-right', 'Ctrl + right-click'), ('off', 'Off')], c.mouse, self._mouse)
        else:
            mouse = label('This is a Wayland session, which doesn’t let apps listen for a mouse button. If your sign-in screen offers an X11 or Xorg session, the mouse button works there.', wrap=True)
        copy = button('Copy the command', lambda: Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD).set_text('"' + system.program() + '" --open', -1))
        copy.set_halign(Gtk.Align.START)
        self.manual = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=5)
        self.manual.pack_start(label('Add a shortcut in your desktop’s keyboard settings that runs this command:\n' + system.program() + ' --open', wrap=True), False, False, 0)
        self.manual.pack_start(copy, False, False, 0)
        self.accents = Flow()
        self._swatches(self.accents, c.accent, 'Same as the desktop', self._accent)
        self.login = Gtk.CheckButton(label='Start when I sign in', active=system.starts_at_login(), margin_top=12, halign=Gtk.Align.START)
        self.login.connect('toggled', lambda b: system.starts_at_login(b.get_active()))
        self.update_note = label('', 'dim', 'small', wrap=True)
        self.check = button('', lambda: self.core.updates.update_now() if self.core.updates.found else self.core.updates.check(True))
        self.check.set_halign(Gtk.Align.START)
        done = button('Done', lambda: self.select(-1))
        done.set_halign(Gtk.Align.START)
        done.set_margin_top(18)
        self._hotkey_show()
        return self._scrolled([label('Settings', 'head'), self._part('Open with the mouse', mouse), self.mouse_note, self.hotkey_part, self.manual,
                               self._part('Theme', self._choices([('auto', 'Same as the desktop'), ('dark', 'Dark'), ('light', 'Light')], c.theme, self._theme)),
                               self._part('Ring size', self._choices([('small', 'Small'), ('medium', 'Medium'), ('large', 'Large')], c.size, lambda v: self._set('size', v))),
                               self._part('Highlight colour', self.accents), self.login,
                               self._part('Updates', self._choices([('auto', 'Automatic'), ('ask', 'Tell me first'), ('off', 'Off')], c.updates, self._update_mode)), self.update_note, self.check, done])

    @staticmethod
    def _choices(options, now, chosen):
        first, r = None, []
        for v, text in options:
            b = Gtk.RadioButton(label=text, draw_indicator=False, group=first)
            first = first or b
            r.append((b, v))
        for b, v in r:
            b.set_active(v == now)
        for b, v in r:
            b.connect('toggled', lambda b, v=v: b.get_active() and chosen(v))
        return Flow(*[b for b, _ in r])

    @staticmethod
    def _swatches(box, now, none, chosen):
        for c in box.get_children():
            box.remove(c)
        first, r = Gtk.RadioButton(label=none, draw_indicator=False), []
        r.append((first, None))
        for h, name in PALETTE:
            b = Gtk.RadioButton(draw_indicator=False, group=first, tooltip_text=name, valign=Gtk.Align.CENTER)
            b.get_accessible().set_name(name)
            b.get_style_context().add_class('swatch')
            p = Gtk.CssProvider()
            p.load_from_data(('button.swatch { background: %s; }' % h).encode())
            b.get_style_context().add_provider(p, Gtk.STYLE_PROVIDER_PRIORITY_USER + 1)
            r.append((b, h))
        for b, h in r:
            b.set_active(h == now or (h is None and not now))
            box.add(b)
        for b, h in r:
            b.connect('toggled', lambda b, h=h: b.get_active() and chosen(h))
        box.show_all()

    def apply_theme(self):
        t = self.ring.theme = self.core.theme()
        Gtk.Settings.get_default().set_property('gtk-application-prefer-dark-theme', t.dark)      # for the title bar
        self.css.load_from_data((CSS % {'page': art.hexa(t.page), 'text': art.hexa(t.text), 'dim': art.hexa(t.dim), 'edge': art.hexa(t.edge), 'field': art.hexa(t.field),
                                        'accent': art.hexa(t.accent), 'on': art.hexa(t.on_accent)}).encode())
        self.win.queue_draw()

    # ---- Which ring is being edited ----

    def open_root(self, r):
        self.commit()
        self.app_ring = r
        self.path = [Level(r.items, r.name) if r else Level(self.config.items, 'My ring')]
        self.show_ring()

    def go_inside(self, s):
        self.commit()
        self.path.append(Level(s.items, s.name or 'Ring', s.kind == 'multi'))
        self.show_ring()

    def go_up(self):
        self.commit()
        if len(self.path) > 1:
            self.path.pop()
        self.show_ring()

    def show_ring(self):
        self.choosing, self.pressed = False, -1
        self.ring.selected, self.ring.items = -1, self.items
        self.ring.reset()
        for c in self.tabs.get_children():
            self.tabs.remove(c)
        rings, first = self.config.app_rings, None
        many = len(rings) > MAX_TABS
        for r in [None] + [r for r in rings if not many or r is self.app_ring]:
            b = Gtk.RadioButton(label=r.name if r else 'My ring', draw_indicator=False, group=first)
            first = first or b
            b.set_active(r is self.app_ring)
            b.connect('clicked', lambda b, r=r: b.get_active() and r is not self.app_ring and self.open_root(r))
            self.tabs.add(b)
        if self.core.desk.can_list or rings:                     # without knowing the app in front they could never open
            b = button('App rings (%d)' % len(rings) if many else '+ App ring', self.choose_app)
            b.set_tooltip_text('A different ring while one app is in front')
            self.tabs.add(b)
        self.tabs.show_all()
        nested = len(self.path) > 1
        show(self.crumb, nested or self.app_ring)
        show(self.up, nested)
        show(self.remove_ring, not nested and self.app_ring)
        self.where.set_text('  ›  '.join(l.title for l in self.path) if nested else 'Replaces My ring in ' + self.app_ring.name if self.app_ring else '')
        self.select(-1)

    def _remove_ring(self):
        if self.sure('Remove the ' + self.app_ring.name + ' ring and its shortcuts?'):
            self.config.app_rings.remove(self.app_ring)
            self.core.save()
            self.ring.selected = -1
            self.open_root(None)

    def reveal(self, s):
        """Shows a shortcut wherever it lives; used when a slice is right-clicked in the popup."""
        self.commit()

        def trail(items):
            for x in items:
                if x is s:
                    return [x]
                t = trail(x.items) if x.items else None
                if t:
                    return [x] + t
        for r in [None] + self.config.app_rings:
            t = trail(r.items if r else self.config.items)
            if t:
                self.open_root(r)
                for x in t[:-1]:
                    self.go_inside(x)
                self.select(next(i for i, x in enumerate(self.items) if x is s))
                return

    def sure(self, question):
        d = Gtk.MessageDialog(transient_for=self.win, modal=True, message_type=Gtk.MessageType.QUESTION, buttons=Gtk.ButtonsType.OK_CANCEL, text=question)
        r = d.run()
        d.destroy()
        return r == Gtk.ResponseType.OK

    # ---- The ring itself ----

    def _scale(self):
        return min(self.area.get_allocated_width(), self.area.get_allocated_height(), 560) / (2 * (self.ring.outer + art.POP + 8))

    def _hit(self, e, any_distance):
        k = self._scale()
        return self.ring.hit((e.x - self.area.get_allocated_width() / 2) / k, (e.y - self.area.get_allocated_height() / 2) / k, any_distance)

    def _draw(self, w, cr):
        cr.translate(w.get_allocated_width() / 2, w.get_allocated_height() / 2)
        k = self._scale()
        cr.scale(k, k)
        self.ring.draw(cr)
        if w.has_focus() and self.ring.selected < 0:
            cr.new_path()
            cr.arc(0, 0, self.ring.outer + 5, 0, art.TAU)
            cr.set_source_rgb(*self.ring.theme.accent)
            cr.set_line_width(2)
            cr.stroke()
        return True

    def changed(self):
        """Redraws the ring, moving its highlights smoothly."""
        self.area.queue_draw()
        if not self.timer:
            def tick():
                busy = self.ring.step()
                self.area.queue_draw()
                if not busy:
                    self.timer = 0
                return busy
            self.timer = GLib.timeout_add(15, tick)

    def _down(self, _w, e):
        if e.button != 1:
            return False
        hit = self._hit(e, False)
        self.area.grab_focus()
        if e.type == Gdk.EventType.DOUBLE_BUTTON_PRESS and 0 <= hit < len(self.items) and self.items[hit].has_items:
            self.pressed = -1
            self.go_inside(self.items[hit])
        elif e.type == Gdk.EventType.BUTTON_PRESS:
            self.select(hit if hit >= 0 else -1)
            self.pressed, self.dragging = max(hit, -1), False
        return True

    def _up(self, *_):
        if self.dragging:
            self.core.save()
        self.pressed, self.dragging = -1, False
        return True

    def _move(self, _w, e):
        hit = self._hit(e, self.pressed >= 0)
        if self.pressed >= 0:
            if hit >= 0 and hit != self.pressed:
                self.items.insert(hit, self.items.pop(self.pressed))
                self.pressed = self.ring.selected = hit
                self.dragging = True
            hit = self.pressed
        if hit != self.ring.hot or self.dragging:
            self.ring.hot = hit
            self.area.get_window().set_cursor(Gdk.Cursor.new_from_name(self.win.get_display(), 'pointer') if hit >= art.CENTER else None)
            self.changed()
        return True

    def _leave(self, *_):
        if self.pressed < 0:
            self.ring.hot = art.NONE
            self.changed()
        return False

    def _ring_key(self, _w, e):
        k, n, i = Gdk.keyval_name(e.keyval), len(self.items), self.ring.selected
        if n and k in ('Right', 'Down', 'Left', 'Up'):
            d = 1 if k in ('Right', 'Down') else -1
            self.select((i + d) % n if i >= 0 else 0 if d > 0 else n - 1)
            self.area.grab_focus()
        elif k == 'Delete' and self.current:
            self._remove()
        elif k in ('Return', 'KP_Enter') and self.current and self.current.has_items:
            self.go_inside(self.current)
        elif k == 'Escape' and i >= 0:
            self.select(-1)
        else:
            return False
        return True

    def _dropped(self, _w, context, _x, _y, data, _info, time):
        found = []
        for u in data.get_uris() or []:
            try:
                found.append(GLib.filename_from_uri(u)[0] if u.startswith('file:') else u)
            except GLib.Error:
                pass
        t = (data.get_text() or '').strip() if not found else ''
        if web(t):
            found.append(t)
        for f in found:
            if (web(f) or f.startswith('/')) and not self.add(Shortcut.of(f)):
                break
        context.finish(bool(found), False, time)

    # ---- Adding ----

    def add(self, s):
        if len(self.items) >= MAX_ITEMS:
            self.select(-1)
            self._empty('This ring is full at %d shortcuts. Remove one, or put some in a ring inside it.' % MAX_ITEMS)
            return False
        self.commit()
        self.items.append(s)
        self.core.save()
        self.select(len(self.items) - 1)
        return True

    def choose_app(self):
        self.select(-1)
        self.choosing = True
        self._show_add()

    def add_app_ring(self, name, app):
        names = [n.strip().lower() for n in app.split(';')]
        r = next((r for r in self.config.app_rings if r.is_for(names)), None)
        if not r:
            r = make(name, app)
            self.config.app_rings.append(r)
            self.core.save()
        self.open_root(r)

    def _show_add(self):
        self.add_title.set_text(('Open or add an app ring' if self.config.app_rings else 'Which app is this ring for?') if self.choosing else 'Add something to open' if self.path[-1].multi else 'Add a shortcut')
        self.search.set_placeholder_text('Search apps' if self.choosing else 'Search apps, or type a web address')
        for w in (self.add_file, self.add_folder):
            show(w, not self.choosing)
        show(self.cancel, self.choosing)
        self.panels.set_visible_child_name('add')
        self.search.set_text('')
        self.filter()
        self.search.grab_focus()

    def _kinds(self):
        def kind(name, detail, target):
            return Pick(name, detail, lambda: self.add(Shortcut(name, target)), line=Shortcut('', target).line)
        yield kind('New ring', 'Opens another ring', 'ring:')
        yield kind('Open together', 'Opens several at once', 'multi:')
        if self.core.desk.can_press:
            yield kind('Press keys', 'Such as Ctrl + C', 'keys:')
            yield kind('Type text', 'Such as a common reply', 'text:')
        if self.core.desk.can_list:
            yield kind('Open windows', 'Fills itself', 'windows:')
        yield kind('Recent files', 'Fills itself', 'recent:')
        if self.app_ring:
            yield kind('My ring', 'Your main ring', 'main:')

    def _has_ring(self, names):
        return any(r.is_for(names) for r in self.config.app_rings)

    def _app_rings(self):
        """The rings there are, then ready-made ones for installed apps, then any other app that is open."""
        for r in self.config.app_rings:
            n, made = len(r.items), ready_for(r.names)
            icon = made and made.installed_as(self.apps)
            yield Pick(r.name, '%d shortcut%s' % (n, '' if n == 1 else 's'), lambda r=r: self.open_root(r), line='ring', icon='app:' + icon if icon else self.core.icon_for(r.names))
        ready = [(r, i) for r, i in ((r, r.installed_as(self.apps)) for r in RINGS) if i and not self._has_ring(r.apps.lower().split(';'))]
        if len(ready) > 1:
            def every():
                self.config.app_rings.extend(make(r.name, r.apps) for r, _ in ready)
                self.core.save()
                self.show_ring()
                self.choose_app()
            yield Pick('Add all %d ready-made rings' % len(ready), 'For apps on this PC', every, line='plus')
        for r, i in ready:
            yield Pick(r.name, 'Add, ready-made', lambda r=r: self.add_app_ring(r.name, r.apps), icon='app:' + i)
        seen = set()
        for w, _ in self.core.desk.windows():
            names = self.core.desk.names_of(w)
            if not names or names[0] in seen or self._has_ring(names) or any(ready_for(names) is r for r, _ in ready):
                continue
            seen.add(names[0])
            i = self.core.app_for(names)
            title = system.app_name(i) if i else names[0][:1].upper() + names[0][1:]
            yield Pick(title, 'Add, open now', lambda t=title, n=names[0]: self.add_app_ring(t, n), line='windows', icon='app:' + i if i else None)

    def filter(self):
        q, found = self.search.get_text().strip(), []
        if self.choosing:
            every = list(self._app_rings())
        else:
            url = parse_address(q)
            if url:
                found.append(Pick(url, 'Website', lambda: self.add(Shortcut.of(url)), line='globe'))
            actions = [Pick(n, 'Action', lambda i=i, n=n: self.add(Shortcut(n, 'action:' + i)), line=p) for i, n, p in ACTIONS if i != 'desktop' or self.core.desk.can_list]
            apps = [Pick(n, 'App', lambda i=i, n=n: self.add(Shortcut(n, 'app:' + i)), icon='app:' + i) for n, i in self.apps]
            kinds = [] if self.path[-1].multi else list(self._kinds())
            every = kinds + actions + apps if q else kinds + apps + actions
        f = q.casefold()
        found += sorted((p for p in every if f in p.name.casefold()), key=lambda p: not p.name.casefold().startswith(f))
        for c in self.results.get_children():
            self.results.remove(c)
        for p in found:
            self.results.add(self._row(p))
        self.results.show_all()
        self.scroll.get_vadjustment().set_value(0)
        self.results.select_row(self.results.get_row_at_index(0) if q and found else None)
        self._empty(None if found else 'Nothing matches. Start the app first, then come back here.' if self.choosing else 'Nothing matches. You can also choose a file or folder below.')

    def _row(self, p):
        row = Gtk.ListBoxRow()
        row.pick = p
        box = Gtk.Box(spacing=11)
        icon = Gtk.DrawingArea()
        icon.set_size_request(26, 26)
        icon.connect('draw', self._row_icon, p)            # loads only when scrolled into view
        name = label(p.name)
        name.set_ellipsize(Pango.EllipsizeMode.END)
        box.pack_start(icon, False, False, 0)
        box.pack_start(name, True, True, 0)
        box.pack_end(label(p.detail, 'dim', 'small'), False, False, 0)
        row.add(box)
        return row

    def _row_icon(self, w, cr, p):
        img, ink = self.core.pictures.get(p.icon) if p.icon else None, self.ring.theme.text
        if img:
            k = 26 / max(img.get_width(), img.get_height())
            cr.scale(k, k)
            cr.set_source_surface(img, 0, 0)
            cr.get_source().set_filter(cairo.FILTER_GOOD)
            cr.paint()
        elif p.line or not p.name:
            art.line_icon(cr, p.line or 'dots', 13, 13, 20, ink)
        else:
            art.text(cr, p.name[0].upper(), 14, ink, 13, 13, 26)
        return True

    def _empty(self, text):
        self.empty.set_text(text or '')
        show(self.empty, text)
        show(self.scroll, not text)

    def _search_key(self, _w, e):
        k, row = Gdk.keyval_name(e.keyval), self.results.get_selected_row()
        if k in ('Down', 'Up'):
            i = row.get_index() if row else -1
            new = self.results.get_row_at_index(i + 1 if k == 'Down' else max(0, i - 1))
            if new:
                self.results.select_row(new)
                a, adj = new.get_allocation(), self.scroll.get_vadjustment()
                adj.clamp_page(a.y, a.y + a.height)
        elif k in ('Return', 'KP_Enter'):
            if row:
                row.pick.chosen()
        else:
            return False
        return True

    def _pick(self, action, title=None):
        d = Gtk.FileChooserNative.new(title or ('Choose a file or program' if action == Gtk.FileChooserAction.OPEN else 'Choose a folder'), self.win, action, None, None)
        path = d.get_filename() if d.run() == Gtk.ResponseType.ACCEPT else None
        d.destroy()
        if title:
            return path
        if path:
            self.add(Shortcut.of(path))

    # ---- Editing one shortcut ----

    def _named(self, _):
        if not self.filling and self.current:
            self.current.name = self.name.get_text()
            self.area.queue_draw()

    def _keys_pressed(self, _w, e):
        from .app import combo_of
        c, name = combo_of(e), Gdk.keyval_name(e.keyval)
        if name in ('Tab', 'ISO_Left_Tab') and (not c or not set(c.mods) - {'Shift'}):
            return False                       # plain Tab still moves on
        if name in MODIFIER_SYMS or not self.current:
            return True
        if not c:
            self.keys.set_text('That key can’t be used')
            return True
        self.current.target = 'keys:' + c.save()
        self.keys.set_text(str(c))
        self.core.save()
        return True

    def _try(self):
        self.commit()
        if self.current:
            self.core.launch(self.current, 0)

    def _remove(self):
        s = self.current
        if not s or (s.items and not self.sure('Remove %s and the %d shortcut%s inside it?' % (s.name or 'this', len(s.items), '' if len(s.items) == 1 else 's'))):
            return
        self.ring.selected = -1
        del self.items[next(i for i, x in enumerate(self.items) if x is s)]
        self.core.save()
        self.ring.reset()
        self.select(-1)

    def _pick_icon(self):
        path = self._pick(Gtk.FileChooserAction.OPEN, 'Choose an icon') if self.current else None
        if path:
            try:
                self.current.icon = self.core.pictures.take(path)
            except (GLib.Error, OSError) as e:
                self.kind.set_text("That icon couldn't be used. " + str(getattr(e, 'message', None) or e))
                show(self.kind, True)
                return
            self._icon_changed()

    def _reset_icon(self):
        if self.current:
            self.current.icon = None
            self._icon_changed()

    def _icon_changed(self):
        self.core.save()
        show(self.reset_icon, self.current.icon)
        self.area.queue_draw()

    def _color(self, c):
        self.current.color = c
        self.core.save()
        self.area.queue_draw()

    def select(self, i):
        self.commit()
        self.ring.selected = i
        s = self.current
        self.changed()
        if not s:
            self.choosing = False
            self._show_add()
            return
        self.filling = True
        self.name.set_text(s.name)
        self.target.set_text(s.target)
        self.args.set_text(s.args or '')
        self.body.get_buffer().set_text(s.payload if s.kind == 'text' else '')
        try:
            self.keys.set_text(describe(s.payload) if s.kind == 'keys' else '')
        except Problem:
            self.keys.set_text('')
        self.filling = False
        self._swatches(self.colors, s.color, 'No colour', self._color)
        self._show_kind(s)
        show(self.reset_icon, s.icon)
        self.panels.set_visible_child_name('edit')

    def _show_kind(self, s):
        k = s.kind
        show(self.target_part, k in ('open', 'web'))
        show(self.args_part, k == 'open' and not os.path.isdir(expand(s.target)))
        show(self.keys_part, k == 'keys')
        show(self.text_part, k == 'text')
        show(self.inside, s.has_items)
        self.inside.set_label('Choose what opens' if k == 'multi' else 'Edit the ring inside')
        show(self.try_it, not s.needs_window and not s.opens_ring)
        n = len(s.items or [])
        count = lambda before: 'Nothing in it yet.' if not n else before + '%d shortcut%s' % (n, '' if n == 1 else 's')
        missing = k == 'open' and s.target.startswith(('/', '~')) and not os.path.exists(expand(s.target))
        text = ('Nothing found at this location.' if missing else count('Another ring with ') if k == 'ring' else count('Opens at once: ') if k == 'multi' else
                {'app': 'Installed app', 'action': 'Desktop action', 'windows': 'Shows the windows you have open.', 'recent': 'Shows the files you opened last.', 'main': 'Takes you to your main ring.',
                 'text': "Typed into the window you were in. Don't store passwords here: the file isn't encrypted.", 'keys': 'Pressed in the window you were in.'}.get(k, ''))
        if s.needs_window and not self.core.desk.can_press:
            text = 'Wayland doesn’t let apps press keys in other apps, so this only works in an X11 session.'
        self.kind.set_text(text)
        show(self.kind, text)

    def commit(self):
        s = self.current if self.path else None
        if not s or self.filling or self.panels.get_visible_child_name() != 'edit':
            return
        before = s.save()
        if s.kind in ('open', 'web'):
            t = self.target.get_text().strip().strip('"')
            if not os.path.exists(expand(t)):
                t = parse_address(t) or t
            if t != self.target.get_text():
                self.target.set_text(t)
            s.target, s.args = t, self.args.get_text().strip() or None
            if s.has_items and s.items is None:
                s.items = []
        elif s.kind == 'text':
            b = self.body.get_buffer()
            s.target = 'text:' + b.get_text(b.get_start_iter(), b.get_end_iter(), True)
        s.name = self.name.get_text()
        if s.save() != before:
            self._show_kind(s)
            self.area.queue_draw()
        self.core.save()

    # ---- Settings ----

    def _settings_clicked(self):
        if self.panels.get_visible_child_name() == 'settings':
            self.select(-1)
        else:
            self.show_settings(False)

    def show_settings(self, updates):
        self.select(-1)
        self.panels.set_visible_child_name('settings')
        self._hotkey_show()
        self.show_updates()

        def scroll():
            a = self.panels.get_visible_child().get_vadjustment()
            a.set_value(a.get_upper() if updates else 0)
        GLib.timeout_add(60, scroll)

    def show_updates(self):
        u = self.core.updates
        r, now = u.found, 'You have version ' + VERSION + '.'
        self.update_note.set_text(u.status + ('\n' + r.news if r.news else '') if r else (now + ' ' + u.status).strip())
        self.check.set_label('Update now' if r else 'Check for updates')
        self.update_button.set_label('Update to ' + r.version if r else '')
        show(self.update_button, r)

    def _set(self, name, value):
        setattr(self.config, name, value)
        self.core.save()

    def _mouse(self, mode):
        ok = self.core.set_mouse(mode)
        self.mouse_note.set_text('' if ok else 'Another program is using that button.')
        show(self.mouse_note, not ok)
        self.show_how()

    def _theme(self, v):
        self._set('theme', v)
        self.apply_theme()

    def _accent(self, v):
        self._set('accent', v)
        self.apply_theme()

    def _update_mode(self, v):
        self._set('updates', v)
        if v != 'off':
            self.core.updates.check(True)

    def show_how(self):
        m = self.config.mouse_text if self.core.mouse_works else None
        k = str(Combo.parse(self.config.hotkey)) if self.core.hotkey_active or self.hotkey.has_focus() else None
        if not m and not k:
            t = 'Nothing opens the ring right now. Choose a way in Settings.'
        else:
            t = ('Press ' + k if not m else m if not k else m + ', or press ' + k + ',') + ' to open the ring. Scroll over it to change the volume.'
        self.how.set_text(t)

    def _hotkey_show(self):
        on = self.core.hotkey_active
        self.hotkey.set_text(str(Combo.parse(self.config.hotkey)))
        self.hotkey_note.set_text('Click to change' if on else 'In use by another app. Click to pick another.')
        by_hand = not self.core.x11 and not on
        if self.panels_ready():
            show(self.hotkey_part, not by_hand)
            show(self.manual, by_hand)
            show(self.mouse_note, self.mouse_note.get_text())

    def panels_ready(self):
        return hasattr(self, 'panels') and self.panels.get_child_by_name('settings') is not None

    def _hotkey_in(self, *_):
        self.core.suspend_hotkey()
        self.hotkey.set_text('Press keys')
        self.hotkey_note.set_text('Esc to cancel')
        return False

    def _hotkey_out(self, *_):
        self.core.resume_hotkey()
        self._hotkey_show()
        self.show_how()
        return False

    def _hotkey_pressed(self, _w, e):
        from .app import combo_of
        c, name = combo_of(e), Gdk.keyval_name(e.keyval)
        if name in MODIFIER_SYMS:
            return True
        if name in ('Tab', 'ISO_Left_Tab') and (not c or not set(c.mods) - {'Shift'}):
            return False
        if name == 'Escape':
            pass
        elif not c:
            self.hotkey_note.set_text('That key can’t be used. Try another.')
            return True
        elif not set(c.mods) - {'Shift'} and c.key not in ['F%d' % n for n in range(1, 25)]:
            self.hotkey_note.set_text('Include Ctrl, Alt or Super')
            return True
        elif not self.core.try_hotkey(c):
            self.hotkey_note.set_text(str(c) + ' is taken. Try another.')
            return True
        self.search.get_toplevel().set_focus(None)
        return True

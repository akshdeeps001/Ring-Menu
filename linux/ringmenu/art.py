"""Colours, line pictures and the ring itself, drawn in fixed units that whoever shows it scales."""
import json
import math
import pkgutil
import re

import cairo
from gi.repository import Pango, PangoCairo

DATA = json.loads(pkgutil.get_data(__package__, 'data.json').decode('utf-8'))   # tools/build-linux.mjs writes it
TAU = math.pi * 2

LINES = dict(DATA['icons'])   # the same pictures as the site; these are only needed here
LINES.update({
    'clipboard': 'M9 4H6a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V6a2 2 0 0 0-2-2h-3M9 2h6v5H9ZM8 13h8M8 17h5',
    'dots': 'M5 12h.01M12 12h.01M19 12h.01', 'check': 'M4 12l5 5L20 6', 'info': 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0ZM12 11v6M12 7h.01',
    'redo': 'M21 7v6h-6M3 17a9 9 0 0 1 15-6.7L21 13', 'list': 'M9 6h12M9 12h12M9 18h12M4 6h.01M4 12h.01M4 18h.01', 'chat': 'M4 4h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H8l-5 4V6a2 2 0 0 1 1-2Z',
    'print': 'M7 8V3h10v5M7 17H5a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2M7 14h10v7H7Z', 'screen': 'M4 4h16a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2ZM8 21h8M12 17v4',
    'group': 'M3 3h11v11H3ZM10 10h11v11H10Z', 'zoomin': 'M19 11a8 8 0 1 1-16 0 8 8 0 0 1 16 0ZM21 21l-4.35-4.35M11 8v6M8 11h6', 'zoomout': 'M19 11a8 8 0 1 1-16 0 8 8 0 0 1 16 0ZM21 21l-4.35-4.35M8 11h6',
    'split': 'M4 3h16a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1ZM12 3v18', 'mic': 'M9 5a3 3 0 0 1 6 0v6a3 3 0 0 1-6 0ZM5 11a7 7 0 0 0 14 0M12 18v4', 'headphones': 'M3 17v-5a9 9 0 0 1 18 0v5M3 14h4v7H3ZM17 14h4v7h-4Z',
    'smile': 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0ZM8 14a5 5 0 0 0 8 0M9 9h.01M15 9h.01', 'video': 'M4 6h10a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2ZM16 11l6-4v10l-6-4',
    'people': 'M13 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0ZM2 21a7 7 0 0 1 14 0M16 3a4 4 0 0 1 0 8M19 14a7 7 0 0 1 3 7', 'skipnext': 'M5 4l11 8-11 8ZM19 5v14', 'skipback': 'M19 4 8 12l11 8ZM5 5v14',
    'heart': 'M12 21 3.5 12.5a5 5 0 0 1 0-7.5 5.5 5.5 0 0 1 8.5 1.5 5.5 5.5 0 0 1 8.5-1.5 5 5 0 0 1 0 7.5Z', 'shuffle': 'M3 7h4l10 10h4M3 17h4l3-3M14 10l3-3h4M18 4l3 3-3 3M18 14l3 3-3 3',
    'repeat': 'M17 2l4 4-4 4M3 11V9a3 3 0 0 1 3-3h15M7 22l-4-4 4-4M21 13v2a3 3 0 0 1-3 3H3', 'crop': 'M6 2v16h16M2 6h16v16', 'moon': 'M21 13A9 9 0 1 1 11 3a7 7 0 0 0 10 10Z', 'pin': 'M12 21s7-6 7-12a7 7 0 0 0-14 0c0 6 7 12 7 12ZM12 9h.01',
    'bug': 'M8 8a4 4 0 0 1 8 0v7a4 4 0 0 1-8 0ZM8 11H3M21 11h-5M8 16l-4 3M16 16l4 3M9 5 7 2M15 5l2-3'})
LINES.pop('dot', None)

TOKEN = re.compile(r'[MLHVCAZmlhvcaz]|-?(?:\d+\.?\d*|\.\d+)')


def trace(cr, path):
    """Adds an SVG path to the current one."""
    t, i, cmd, x, y, sx, sy = TOKEN.findall(path), 0, '', 0.0, 0.0, 0.0, 0.0

    def take(n):
        nonlocal i
        i += n
        return [float(v) for v in t[i - n:i]]
    while i < len(t):
        if t[i].isalpha():
            cmd = t[i]
            i += 1
        rel, c = cmd.islower(), cmd.upper()
        ox, oy = (x, y) if rel else (0.0, 0.0)
        if c == 'Z':
            cr.close_path()
            x, y = sx, sy
        elif c == 'M':
            a, b = take(2)
            x, y = sx, sy = ox + a, oy + b
            cr.move_to(x, y)
            cmd = 'l' if rel else 'L'
        elif c in 'LHV':
            if c == 'L':
                a, b = take(2)
                x, y = ox + a, oy + b
            elif c == 'H':
                x = ox + take(1)[0]
            else:
                y = oy + take(1)[0]
            cr.line_to(x, y)
        elif c == 'C':
            a = take(6)
            cr.curve_to(ox + a[0], oy + a[1], ox + a[2], oy + a[3], ox + a[4], oy + a[5])
            x, y = ox + a[4], oy + a[5]
        elif c == 'A':
            rx, ry, _, large, sweep, a, b = take(7)
            x2, y2 = ox + a, oy + b
            arc(cr, x, y, rx, ry, large, sweep, x2, y2)
            x, y = x2, y2


def arc(cr, x1, y1, rx, ry, large, sweep, x2, y2):
    if (x1, y1) == (x2, y2):
        return
    dx, dy = (x1 - x2) / 2 / rx, (y1 - y2) / 2 / ry       # on a unit circle
    d = dx * dx + dy * dy
    if d > 1:
        rx, ry, dx, dy, d = rx * math.sqrt(d), ry * math.sqrt(d), dx / math.sqrt(d), dy / math.sqrt(d), 1
    k = math.sqrt(max(0, 1 - d) / d) * (-1 if bool(large) == bool(sweep) else 1)
    ux, uy = k * dy, -k * dx
    cr.save()
    cr.translate((x1 + x2) / 2 + ux * rx, (y1 + y2) / 2 + uy * ry)
    cr.scale(rx, ry)
    a, b = math.atan2(dy - uy, dx - ux), math.atan2(-dy - uy, -dx - ux)
    (cr.arc if sweep else cr.arc_negative)(0, 0, 1, a, b)
    cr.restore()


def line_icon(cr, name, x, y, size, color, weight=1.8):
    p = LINES.get(name) or LINES['dots']
    cr.save()
    cr.translate(x - size / 2, y - size / 2)
    cr.scale(size / 24, size / 24)
    cr.new_path()
    trace(cr, p)
    cr.set_source_rgb(*color)
    cr.set_line_width(weight)
    cr.set_line_cap(cairo.LINE_CAP_ROUND)
    cr.set_line_join(cairo.LINE_JOIN_ROUND)
    cr.stroke()
    cr.restore()


# ---- Colours ----

def rgb(h):
    return tuple(int(h[i:i + 2], 16) / 255 for i in (1, 3, 5))


def hexa(c):
    return '#%02x%02x%02x' % tuple(int(round(v * 255)) for v in c)


def mix(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def ink_on(c):
    return rgb('#101114') if 0.2126 * c[0] ** 2.2 + 0.7152 * c[1] ** 2.2 + 0.0722 * c[2] ** 2.2 > 0.3 else (1, 1, 1)


class Theme:
    def __init__(self, dark, accent):
        self.dark = dark
        self.slice, self.center, self.edge, self.text, self.dim, self.page, self.field = [rgb(c) for c in (
            ('#2B2D31', '#1E1F22', '#45484E', '#F2F3F5', '#A3A7AF', '#1E1F22', '#2B2D31') if dark else ('#FBFBFC', '#FFFFFF', '#CDD0D6', '#1B1D21', '#5D626B', '#F1F2F4', '#FFFFFF'))]
        self.accent = accent
        self.on_accent = ink_on(accent)


# ---- The ring ----

EXTENT, POP, CORNER, GAP = 416, 7, 6, 5
NONE, CENTER = -2, -1
FONT = 'Sans'


def text(cr, s, size, color, x, y, width, lines=1, family=None):
    layout = PangoCairo.create_layout(cr)
    d = Pango.FontDescription()
    d.set_family(family or FONT)
    d.set_weight(Pango.Weight.SEMIBOLD)
    d.set_absolute_size(size * Pango.SCALE)
    layout.set_font_description(d)
    layout.set_width(int(width * Pango.SCALE))
    layout.set_wrap(Pango.WrapMode.WORD_CHAR)
    layout.set_height(-lines)
    layout.set_ellipsize(Pango.EllipsizeMode.END)
    layout.set_alignment(Pango.Alignment.CENTER)
    layout.set_text(s, -1)
    h = layout.get_pixel_size()[1]
    cr.set_source_rgb(*color)
    cr.move_to(x - width / 2, y - h / 2)
    PangoCairo.show_layout(cr, layout)


class Ring:
    """What the popup and the editor both show, so the editor is a true preview."""

    def __init__(self, theme, picture, editing=False):
        self.theme, self.picture, self.editing = theme, picture, editing   # picture(key) gives a cairo surface or None
        self.items, self.title, self.empty_text = [], None, 'Nothing here yet'
        self.hot, self.selected, self.volume, self.heat = NONE, -1, -1, []

    @property
    def outer(self):
        n = len(self.items)
        return 150 if n == 0 else 138 if n <= 5 else 150 if n <= 8 else 162 if n <= 10 else 174

    @property
    def inner(self):
        n = len(self.items)
        return 62 if n == 0 else 58 if n <= 5 else 62 if n <= 8 else 72 if n <= 10 else 82

    def reset(self):
        self.hot, self.volume, self.heat = NONE, -1, [0.0] * len(self.items)

    def hit(self, dx, dy, any_distance):
        """Slice at a point measured from the middle; CENTER for the middle, NONE for nothing."""
        d, n = math.hypot(dx, dy), len(self.items)
        if d < self.inner:
            return CENTER
        if not n or (not any_distance and d > self.outer + 8):
            return NONE
        step = TAU / n
        return int(((math.atan2(dy, dx) + TAU / 4 + step / 2) % TAU) / step) % n

    def step(self, animate=True):
        """Moves the highlights on by one frame. True while something still changes."""
        n, busy = len(self.items), False
        self.heat = (self.heat + [0.0] * n)[:n]
        for i in range(n):
            goal = 1.0 if i == self.hot or (self.editing and i == self.selected) else 0.0
            gap = goal - self.heat[i]
            if gap == 0:
                continue
            busy = True
            self.heat[i] = goal if abs(gap) < 0.02 or not animate else self.heat[i] + gap * 0.35
        return busy

    def draw(self, cr):
        """Draws around (0, 0)."""
        n = len(self.items)
        self.heat = (self.heat + [0.0] * n)[:n]
        if not self.editing:
            self.shadow(cr)
        for i in sorted(range(n), key=lambda i: self.heat[i]):   # raised slices go on top
            self.slice(cr, i, n)
        if n == 0:
            cr.new_path()
            cr.arc(0, 0, self.outer - 6, 0, TAU)
            if not self.editing:
                cr.set_source_rgb(*self.theme.slice)
                cr.fill_preserve()
            cr.set_source_rgb(*self.theme.edge)
            cr.set_line_width(1.5)
            cr.set_dash([6, 6])
            cr.stroke()
            cr.set_dash([])
        self.middle(cr)

    def shadow(self, cr):
        o, r, k = self.outer, self.outer + 28, 0.47 if self.theme.dark else 0.27
        g = cairo.RadialGradient(0, 0, 0, 0, 0, r)
        for at, a in ((0, k), ((o - 8) / r, k), ((o + 9) / r, k / 4), (1, 0)):
            g.add_color_stop_rgba(at, 0, 0, 0, a)
        cr.set_source(g)
        cr.new_path()
        cr.arc(0, 0, r, 0, TAU)
        cr.fill()

    def slice(self, cr, i, n):
        s, th, h = self.items[i], self.theme, self.heat[i]
        mid, dx, dy = i / n * TAU - TAU / 4, 0, 0
        cx, cy = math.cos(mid), math.sin(mid)
        push = 0 if n == 1 else POP * h
        own = rgb(s.color) if s.color and re.fullmatch(r'#[0-9A-Fa-f]{6}', s.color) else None
        rest, lit = mix(th.slice, own, 0.5) if own else th.slice, own or th.accent
        fill, ink = mix(rest, lit, h), mix(ink_on(rest) if own else th.text, ink_on(lit), h)
        cr.save()
        cr.translate(cx * push, cy * push)
        cr.new_path()
        ro, ri = self.outer - CORNER, self.inner + CORNER
        if n == 1:
            cr.arc(0, 0, ro, 0, TAU)
            cr.new_sub_path()
            cr.arc_negative(0, 0, ri, TAU, 0)
        else:
            half, e = TAU / n / 2, GAP / 2 + CORNER
            ao, ai = half - math.asin(e / ro), max(0.001, half - math.asin(e / ri))
            cr.arc(0, 0, ro, mid - ao, mid + ao)
            cr.arc_negative(0, 0, ri, mid + ai, mid - ai)
            cr.close_path()
        cr.set_line_join(cairo.LINE_JOIN_ROUND)
        cr.set_source_rgb(*mix(own or th.edge, lit, h))
        cr.set_line_width(CORNER * 2 + 2)
        cr.stroke_preserve()
        cr.set_source_rgb(*fill)
        cr.set_line_width(CORNER * 2)
        cr.stroke_preserve()
        cr.fill()
        cr.set_line_cap(cairo.LINE_CAP_ROUND)
        if s.opens_ring:   # a short bar on the edge means there is another ring behind this
            r = self.outer - 9
            cr.arc(0, 0, r, mid - 9 / r, mid + 9 / r)
            cr.set_source_rgb(*ink)
            cr.set_line_width(3)
            cr.stroke()
        at = (self.outer + self.inner) / 2
        self.icon(cr, s, cx * at, cy * at, ink, 1 + 0.1 * h)
        cr.restore()

    def icon(self, cr, s, x, y, ink, grow):
        size, img = 34 * grow, self.picture(s.icon_key) if s.icon_key else None
        if img:
            if s.kind == 'web' and not s.icon:   # site icons are often plain black or white; a light tile keeps them visible
                rounded(cr, x - size / 2, y - size / 2, size, size, 8)
                cr.set_source_rgb(0.957, 0.961, 0.969)
                cr.fill()
                size *= 0.7
            w, h = img.get_width(), img.get_height()
            k = size / max(w, h)
            cr.save()
            cr.translate(x - w * k / 2, y - h * k / 2)
            cr.scale(k, k)
            cr.set_source_surface(img, 0, 0)
            cr.get_source().set_filter(cairo.FILTER_GOOD)
            cr.paint()
            cr.restore()
        elif s.letters:
            text(cr, s.letters, (20 if len(s.letters) < 3 else 16) * grow, ink, x, y, 60)
        elif s.line:
            line_icon(cr, s.line, x, y, 27 * grow, ink)
        else:
            cr.new_path()
            cr.arc(x, y, size / 2 - 1, 0, TAU)
            cr.close_path()
            cr.set_source_rgb(*ink)
            cr.set_line_width(1.5)
            cr.stroke()
            text(cr, (s.name.strip() or '?')[0].upper(), 16, ink, x, y, 40)

    def middle(self, cr):
        th, over, r = self.theme, self.hot == CENTER, self.inner - 7
        cr.new_path()
        cr.arc(0, 0, r, 0, TAU)
        cr.set_source_rgb(*(th.accent if self.editing and over else th.center))
        cr.fill_preserve()
        cr.set_source_rgb(*th.edge)
        cr.set_line_width(1)
        cr.stroke()
        if self.volume >= 0:
            cr.set_line_width(4)
            cr.set_line_cap(cairo.LINE_CAP_ROUND)
            cr.arc(0, 0, r - 6, 0, TAU)
            cr.stroke()
            if self.volume > 0.005:
                cr.set_source_rgb(*th.accent)
                cr.arc(0, 0, r - 6, -TAU / 4, -TAU / 4 + TAU * min(1, self.volume))
                cr.stroke()
            line_icon(cr, 'mute' if self.volume <= 0.005 else 'volume', 0, -12, 20, th.text)
            text(cr, '%d%%' % round(self.volume * 100), 14, th.text, 0, 13, 80)
        elif 0 <= self.hot < len(self.items):
            text(cr, self.items[self.hot].name, 13.5, th.text, 0, 0, r * 2 - 18, 3)
        elif self.editing:
            ink = th.on_accent if over else th.text
            line_icon(cr, 'plus', 0, -10, 20, ink)
            text(cr, 'Add', 13, ink, 0, 14, 80)
        else:
            ink = th.text if over else th.dim
            if self.title is None:
                line_icon(cr, 'close', 0, 0, 16, ink)
            else:
                line_icon(cr, 'back', 0, -16, 16, ink)
                text(cr, self.title if self.items else self.empty_text, 12.5, ink, 0, 10, r * 2 - 18, 2)


def rounded(cr, x, y, w, h, r):
    cr.new_path()
    cr.arc(x + w - r, y + r, r, -TAU / 4, 0)
    cr.arc(x + w - r, y + h - r, r, 0, TAU / 4)
    cr.arc(x + r, y + h - r, r, TAU / 4, TAU / 2)
    cr.arc(x + r, y + r, r, TAU / 2, TAU * 3 / 4)
    cr.close_path()

"""Shortcuts, key presses and the settings file. The file has the same shape as on Windows."""
import json
import os
import re
import time
from urllib.parse import urlsplit

MAX_ITEMS = 12
MOUSE = ('middle', 'back', 'forward', 'ctrl-right', 'off')
THEMES = ('auto', 'dark', 'light')
SIZES = {'small': 0.82, 'medium': 1.0, 'large': 1.25}
UPDATES = ('auto', 'ask', 'off')

# Pictures for the codes that rings made on Windows use, so a ring can be copied over.
GLYPHS = {
    'E710': 'plus', 'E711': 'close', 'E72A': 'next', 'E72B': 'back', 'E7A7': 'undo', 'E7A6': 'redo', 'E721': 'search', 'E72C': 'reload', 'E727': 'private',
    'E896': 'download', 'E8F4': 'folder', 'E8C8': 'copy', 'E77F': 'clipboard', 'E8AC': 'pen', 'E70F': 'pen', 'E946': 'info', 'E8A7': 'windows', 'E74E': 'save',
    'E8FD': 'list', 'E90A': 'chat', 'E8BD': 'chat', 'E749': 'print', 'E71C': 'filter', 'E74B': 'down', 'E80A': 'grid', 'E786': 'screen', 'E768': 'play',
    'E8B3': 'group', 'E8E3': 'list', 'E8A3': 'zoomin', 'E71F': 'zoomout', 'E9A6': 'extents', 'E7AD': 'reload', 'E7C3': 'note', 'E756': 'terminal', 'E943': 'brace',
    'E8AD': 'out', 'E71A': 'square', 'E90C': 'split', 'E720': 'mic', 'E7F6': 'headphones', 'E8AB': 'swap', 'E76E': 'smile', 'E73E': 'check', 'E714': 'video',
    'E716': 'people', 'E740': 'extents', 'E74F': 'mute', 'E893': 'skipnext', 'E892': 'skipback', 'EB51': 'heart', 'E8B1': 'shuffle', 'E8EE': 'repeat',
    'E823': 'recent', 'E7A8': 'crop', 'E8C6': 'trim', 'E74D': 'trash', 'E898': 'up', 'E81E': 'layers', 'E9E9': 'tune', 'E722': 'camera', 'E7F4': 'screen',
    'E7C4': 'windows', 'E72E': 'lock', 'E708': 'moon', 'E774': 'globe', 'E840': 'pin', 'E762': 'check', 'EBE8': 'bug', 'E8A1': 'grid', 'E737': 'square',
    'E8E6': 'close', 'E8E1': 'up', 'E8BF': 'chat', 'E7F0': 'text', 'E8DD': 'text', 'E7E6': 'pen'}

# id, name, picture
ACTIONS = [
    ('screenshot', 'Screenshot', 'camera'), ('playpause', 'Play / Pause', 'play'), ('next', 'Next track', 'skipnext'), ('previous', 'Previous track', 'skipback'),
    ('mute', 'Mute', 'mute'), ('desktop', 'Show desktop', 'screen'), ('taskview', 'Overview', 'windows'), ('lock', 'Lock PC', 'lock'), ('sleep', 'Sleep', 'moon')]


class Problem(Exception):
    """Something to tell the user in plain words."""


class Shortcut:
    """One slice. target says what it does: a path, a web address, or a prefix such as "app:", "keys:" or "ring:"."""

    def __init__(self, name='', target='', args=None, icon=None, color=None, items=None):
        self.name, self.target, self.args, self.icon, self.color = name, target, args, icon, color
        self.items = (items if items is not None else []) if self.has_items else None

    @property
    def kind(self):
        t = self.target
        for p in ('app', 'action', 'keys', 'text', 'window'):
            if t.lower().startswith(p + ':'):
                return p
        if t in ('ring:', 'multi:', 'recent:', 'windows:', 'main:'):
            return t[:-1]
        return 'web' if web(t) else 'open'

    has_items = property(lambda s: s.kind in ('ring', 'multi'))
    opens_ring = property(lambda s: s.kind in ('ring', 'main', 'recent', 'windows'))
    needs_window = property(lambda s: s.kind in ('keys', 'text'))
    payload = property(lambda s: s.target.split(':', 1)[1] if ':' in s.target else '')

    @property
    def line(self):
        """The line picture to draw when there is no real icon, or None for the target's own icon."""
        i = self.icon or ''
        if i.startswith('line:'):
            return i[5:]
        if i.lower().startswith('glyph:'):
            return GLYPHS.get(i[6:].upper(), 'dots')
        k = self.kind
        if k == 'action':
            return next((a[2] for a in ACTIONS if a[0] == self.payload.lower()), 'dots')
        return {'ring': 'ring', 'multi': 'layers', 'keys': 'keyboard', 'text': 'text', 'recent': 'recent', 'windows': 'windows', 'main': 'home'}.get(k)

    @property
    def letters(self):
        return self.icon[8:11] if (self.icon or '').startswith('letters:') else None

    @property
    def icon_key(self):
        """Which real picture to load, or None when a line picture or letters are drawn."""
        i = self.icon or ''
        if i and not i.lower().startswith(('glyph:', 'letters:', 'line:')):
            return i
        return self.target if self.line is None and not self.letters else None

    def save(self):
        d = {'name': self.name, 'target': self.target}
        for k in ('args', 'icon', 'color'):
            if getattr(self, k):
                d[k] = getattr(self, k)
        if self.items is not None:
            d['items'] = [s.save() for s in self.items]
        return d

    @staticmethod
    def load_all(data, depth=0):
        """Makes hand-edited or older files safe to use."""
        r = []
        for d in (data if isinstance(data, list) and depth <= 8 else [])[:MAX_ITEMS]:
            if not isinstance(d, dict):
                continue
            text = lambda k: d[k] if isinstance(d.get(k), str) else None
            s = Shortcut(text('name') or '', text('target') or '', text('args'), text('icon'), text('color'))
            if s.has_items:
                s.items = Shortcut.load_all(d.get('items'), depth + 1)
            r.append(s)
        return r

    @staticmethod
    def of(target):
        """From a dropped or chosen path, or an address."""
        u = web(target)
        if u:
            host = u.hostname[4:] if u.hostname.startswith('www.') else u.hostname
            first = host.split('.')[0]
            return Shortcut(first[:1].upper() + first[1:], target)
        if target.endswith('.desktop'):
            from . import system
            name = system.app_name(target)
            if name:
                return Shortcut(name, 'app:' + target)
        base = os.path.basename(target.rstrip('/')) or target
        return Shortcut(base if os.path.isdir(target) else os.path.splitext(base)[0] or base, target)


def web(text):
    try:
        u = urlsplit(text)
        return u if u.scheme in ('http', 'https') and u.hostname else None
    except ValueError:
        return None


def parse_address(text):
    """Reads "youtube.com" or a full address typed by hand; None when it isn't one."""
    text = (text or '').strip()
    if not text or re.search(r'\s', text):
        return None
    if web(text):
        return text
    if '://' in text or text.startswith(('/', '~', '.')):
        return None
    host = re.split(r'[/?#]', text)[0]
    m = re.fullmatch(r'[^.].*\.([A-Za-z]{2,})', host)
    if not m or m.group(1).lower() in ('sh', 'py', 'desktop', 'txt', 'exe', 'appimage', 'conf', 'pdf', 'png', 'jpg'):
        return None
    return 'https://' + text if web('https://' + text) else None


def expand(path):
    return os.path.expandvars(os.path.expanduser((path or '').strip().strip('"')))


# ---- Key presses ----

# The name kept in the file (the same as on Windows), X's name for the key, and how it reads.
KEYS = {
    'OemPlus': ('equal', '='), 'OemMinus': ('minus', '-'), 'OemComma': ('comma', ','), 'OemPeriod': ('period', '.'), 'OemQuestion': ('slash', '/'), 'Oem3': ('grave', '`'),
    'OemOpenBrackets': ('bracketleft', '['), 'OemCloseBrackets': ('bracketright', ']'), 'OemSemicolon': ('semicolon', ';'), 'OemQuotes': ('apostrophe', "'"), 'OemPipe': ('backslash', '\\'),
    'Return': ('Return', 'Enter'), 'Escape': ('Escape', 'Esc'), 'Back': ('BackSpace', 'Backspace'), 'PageUp': ('Prior', 'Page Up'), 'PageDown': ('Next', 'Page Down'), 'Space': ('space', 'Space'),
    'Left': ('Left', 'Left'), 'Right': ('Right', 'Right'), 'Up': ('Up', 'Up'), 'Down': ('Down', 'Down'), 'Home': ('Home', 'Home'), 'End': ('End', 'End'), 'Insert': ('Insert', 'Insert'),
    'Delete': ('Delete', 'Delete'), 'Tab': ('Tab', 'Tab'), 'PrintScreen': ('Print', 'Print Screen'), 'LeftShift': ('Shift_L', 'Shift'), 'Menu': ('Menu', 'Menu')}
for _c in 'ABCDEFGHIJKLMNOPQRSTUVWXYZ':
    KEYS[_c] = (_c.lower(), _c)
for _n in range(10):
    KEYS['D%d' % _n] = (str(_n), str(_n))
for _n in range(1, 25):
    KEYS['F%d' % _n] = ('F%d' % _n, 'F%d' % _n)
BY_SYM = {v[0]: k for k, v in KEYS.items()}
BY_SYM.update({'ISO_Left_Tab': 'Tab', 'Page_Up': 'PageUp', 'Page_Down': 'PageDown', 'KP_Enter': 'Return'})      # GTK's names
LOWER = {k.lower(): k for k in KEYS}
MODS = ('Win', 'Ctrl', 'Alt', 'Shift')
MODIFIER_SYMS = ('Shift_L', 'Shift_R', 'Control_L', 'Control_R', 'Alt_L', 'Alt_R', 'Super_L', 'Super_R', 'Meta_L', 'Meta_R', 'ISO_Level3_Shift', 'Hyper_L', 'Hyper_R', 'Caps_Lock', 'Num_Lock')


class Combo:
    """A key press such as Ctrl + Shift + T."""

    def __init__(self, mods, key):
        self.mods, self.key = [m for m in MODS if m in mods], key

    @staticmethod
    def parse(text):
        parts = [p.strip() for p in (text or '').split('+')]
        key = parts[-1]
        if len(key) == 1 and key.isdigit():
            key = 'D' + key
        key = LOWER.get(key.lower()) or (key if key in BY_SYM or key.startswith('XF86') else None)
        if not key:
            raise Problem('No keys are set yet.')
        given = [p.lower() for p in parts[:-1]]
        return Combo([m for m in MODS if m.lower() in given], BY_SYM.get(key, key))

    @staticmethod
    def parse_all(text):
        return [Combo.parse(p) for p in (text or '').split()] or [Combo.parse('')]

    sym = property(lambda s: KEYS[s.key][0] if s.key in KEYS else s.key)

    def save(self):
        return '+'.join(self.mods + [self.key])

    def __str__(self):
        return ' + '.join(['Super' if m == 'Win' else m for m in self.mods] + [KEYS[self.key][1] if self.key in KEYS else self.key])


def describe(text):
    return ', then '.join(str(c) for c in Combo.parse_all(text))


# ---- Settings ----

class AppRing:
    """A ring that replaces the main one while a given app is in front. app is "firefox", or several: "google-chrome;chromium"."""

    def __init__(self, name, app, items):
        self.name, self.app, self.items = name, app, items

    names = property(lambda s: [x.strip().lower() for x in s.app.split(';') if x.strip()])

    def is_for(self, names):
        return any(n in self.names for n in names)


def config_folder():
    # A shortcuts.json next to the program makes that folder portable: everything stays in it.
    here = os.path.dirname(program())
    if os.path.isfile(os.path.join(here, 'shortcuts.json')) and os.access(here, os.W_OK):
        return here
    return os.path.join(os.environ.get('XDG_CONFIG_HOME') or os.path.expanduser('~/.config'), 'ring-menu')


def program():
    """The one file this app is."""
    return os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


class Config:
    def __init__(self):
        self.hotkey, self.mouse, self.theme, self.size, self.accent = 'Alt+Q', 'middle', 'auto', 'medium', None
        self.updates, self.skip_update = 'auto', None
        self.items, self.app_rings = [], []
        self.folder = config_folder()
        self.path = os.path.join(self.folder, 'shortcuts.json')

    def load(self):
        """Returns (first run, problem to tell the user or None)."""
        if not os.path.exists(self.path):
            return True, None
        try:
            with open(self.path, encoding='utf-8-sig') as f:
                d = json.load(f)
            if not isinstance(d, dict):
                raise ValueError('not a settings file')
        except (OSError, ValueError):
            aside = 'shortcuts.unreadable-' + time.strftime('%Y%m%d-%H%M%S') + '.json'   # never overwrite a file we couldn't read
            try:
                os.rename(self.path, os.path.join(self.folder, aside))
            except OSError:
                return False, "shortcuts.json couldn't be read."
            return True, "shortcuts.json couldn't be read. A copy was kept as " + aside + '.'
        pick = lambda k, allowed, default: d.get(k) if d.get(k) in allowed else default
        self.mouse, self.theme = pick('mouse', MOUSE, 'middle'), pick('theme', THEMES, 'auto')
        self.size, self.updates = pick('size', tuple(SIZES), 'medium'), pick('updates', UPDATES, 'auto')
        self.accent = d['accent'] if isinstance(d.get('accent'), str) and re.fullmatch(r'#[0-9A-Fa-f]{6}', d['accent']) else None
        self.skip_update = d['skipUpdate'] if isinstance(d.get('skipUpdate'), str) else None
        try:
            self.hotkey = Combo.parse(d.get('hotkey') if isinstance(d.get('hotkey'), str) else 'Alt+Q').save()
        except Problem:
            pass
        self.items = Shortcut.load_all(d.get('shortcuts'))
        for r in d.get('appRings') if isinstance(d.get('appRings'), list) else []:
            if isinstance(r, dict) and isinstance(r.get('app'), str) and r['app']:
                self.app_rings.append(AppRing(r['name'] if isinstance(r.get('name'), str) else r['app'], r['app'], Shortcut.load_all(r.get('shortcuts'))))
        return False, None

    def save(self):
        d = {'hotkey': self.hotkey, 'mouse': self.mouse, 'theme': self.theme, 'size': self.size}
        if self.accent:
            d['accent'] = self.accent
        d['shortcuts'] = [s.save() for s in self.items]
        d['appRings'] = [{'name': r.name, 'app': r.app, 'shortcuts': [s.save() for s in r.items]} for r in self.app_rings]
        d['updates'] = self.updates
        if self.skip_update:
            d['skipUpdate'] = self.skip_update
        os.makedirs(self.folder, exist_ok=True)
        tmp = self.path + '.tmp'
        with open(tmp, 'w', encoding='utf-8') as f:
            json.dump(d, f, indent=2, ensure_ascii=False)
            f.flush()
            os.fsync(f.fileno())
        os.replace(tmp, self.path)

    def ring_for(self, names):
        for r in self.app_rings:
            if names and r.is_for(names):
                return r.items
        return self.items

    @property
    def mouse_text(self):
        return {'middle': 'Hold the middle mouse button', 'back': "Press the mouse's back button", 'forward': "Press the mouse's forward button", 'ctrl-right': 'Ctrl + right-click'}.get(self.mouse)

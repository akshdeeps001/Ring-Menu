"""Real icons: apps, files, websites and pictures the user chose. Loaded once, then remembered."""
import os
import re
import shutil
import ssl
import threading
import urllib.request
import uuid

from gi.repository import Gdk, GdkPixbuf, Gio, GLib, Gtk

from . import system
from .model import expand, web

TYPES = ('.png', '.jpg', '.jpeg', '.bmp', '.gif', '.ico', '.svg', '.webp')


class Pictures:
    def __init__(self, folder, changed):
        self.folder, self.changed, self.have = os.path.join(folder, 'icons'), changed, {}

    def get(self, key):
        """A cairo surface, or None when there is none (yet)."""
        if key not in self.have:
            self.have[key] = None
            if web(key):
                threading.Thread(target=self._site, args=(key,), daemon=True).start()
            else:
                try:
                    self.have[key] = self._surface(self._load(key))
                except (GLib.Error, OSError, TypeError):
                    pass
        return self.have[key]

    @staticmethod
    def _surface(pixbuf):
        return Gdk.cairo_surface_create_from_pixbuf(pixbuf, 1, None) if pixbuf else None

    @staticmethod
    def of_icon(gicon, size=128):
        info = Gtk.IconTheme.get_default().lookup_by_gicon(gicon, size, Gtk.IconLookupFlags.FORCE_SIZE) if gicon else None
        return info.load_icon() if info else None

    def _load(self, key):
        if key.startswith('img:'):
            return self._file(os.path.join(self.folder, key[4:]))
        if key.startswith('app:'):
            a = system.app_info(key[4:])
            return self.of_icon(a.get_icon()) if a else None
        thumb = key.startswith('thumb:')
        path = expand(key[6:] if thumb else key)
        if not path:
            return None
        if not os.path.exists(path):
            found = shutil.which(path.split()[0]) if path.split() else None
            if not found:
                return None
            path = found
        if path.endswith('.desktop'):
            return self._load('app:' + path)
        i = Gio.File.new_for_path(path).query_info('standard::icon,thumbnail::path', Gio.FileQueryInfoFlags.NONE, None)
        if thumb and i.get_attribute_byte_string('thumbnail::path'):
            return self._file(i.get_attribute_byte_string('thumbnail::path'))
        return self.of_icon(i.get_icon())

    @staticmethod
    def _file(path):
        return GdkPixbuf.Pixbuf.new_from_file_at_size(path, 128, 128)

    def take(self, path):
        """Turns a file the user picked into an icon key. It is copied, so moving the original is harmless."""
        ext = os.path.splitext(path)[1].lower()
        if ext not in TYPES:
            return 'app:' + path if ext == '.desktop' else path
        self._file(path)               # raises if it isn't a picture
        os.makedirs(self.folder, exist_ok=True)
        name = 'my-' + uuid.uuid4().hex[:8] + ext
        shutil.copyfile(path, os.path.join(self.folder, name))
        return 'img:' + name

    # Asks the site itself (no third-party icon service), then keeps a copy on disk.
    def _site(self, url):
        try:
            u = web(url)
            file = os.path.join(self.folder, re.sub(r'[^A-Za-z0-9.-]', '', u.hostname) + '.ico')
            fresh = not os.path.exists(file)
            if fresh:
                req = urllib.request.Request('%s://%s/favicon.ico' % (u.scheme, u.netloc.rsplit('@', 1)[-1]), headers={'User-Agent': 'Mozilla/5.0 (X11; Linux x86_64)'})
                with urllib.request.urlopen(req, timeout=8, context=ssl.create_default_context()) as r:
                    data = r.read(1024 * 1024 + 1)
                if len(data) > 1024 * 1024:
                    return
            else:
                with open(file, 'rb') as f:
                    data = f.read()
        except (OSError, ValueError):
            return
        GLib.idle_add(self._site_ready, url, file, data, fresh)

    def _site_ready(self, url, file, data, fresh):
        try:
            p = GdkPixbuf.PixbufLoader()
            try:
                p.write(data)
            finally:
                p.close()
            p = p.get_pixbuf()
            if not p or p.get_width() < 32:     # a blurry icon looks worse than a letter
                return
            if fresh:
                os.makedirs(self.folder, exist_ok=True)
                with open(file, 'wb') as f:
                    f.write(data)
            self.have[url] = self._surface(p)
            self.changed(url)
        except (GLib.Error, OSError):
            pass

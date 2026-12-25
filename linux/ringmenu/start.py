"""Checks that the parts every desktop has are here before anything needs them, and says how to get them if not."""
import os
import shutil
import sys

GET = (('apt-get', 'sudo apt install python3-gi python3-gi-cairo gir1.2-gtk-3.0'), ('dnf', 'sudo dnf install python3-gobject gtk3'),
       ('pacman', 'sudo pacman -S python-gobject python-cairo gtk3'), ('zypper', 'sudo zypper install python3-gobject python3-gobject-Gdk typelib-1_0-Gtk-3_0'), ('apk', 'sudo apk add py3-gobject3 py3-cairo gtk+3.0'))


def main():
    if sys.version_info < (3, 8):
        print('Ring Menu needs Python 3.8 or newer. This is ' + sys.version.split()[0] + '.', file=sys.stderr)
        return 1
    try:
        import cairo                                            # noqa: F401
        import gi
        gi.require_version('Gtk', '3.0')
        gi.require_version('Gdk', '3.0')
        gi.require_version('PangoCairo', '1.0')
        gi.require_foreign('cairo')
        from gi.repository import Gtk, PangoCairo               # noqa: F401
    except (ImportError, ValueError) as e:
        how = next((c for p, c in GET if shutil.which(p)), None)
        print('Ring Menu needs GTK 3 for Python, which is missing here (%s).%s' % (e, '\nThis adds it:\n\n    ' + how + '\n' if how else ''), file=sys.stderr)
        return 3
    if '--check' in sys.argv:
        return 0
    os.environ.pop('PYTHONPATH', None)                          # for the apps the ring opens, not us
    from .app import main as run
    return run()

"""A window that writes down what reaches it: buttons, keys and text."""
import sys

import gi
gi.require_version('Gtk', '3.0')
gi.require_version('Gdk', '3.0')
from gi.repository import Gdk, GLib, Gtk

name, log = sys.argv[1], open(sys.argv[2], 'a', buffering=1, encoding='utf-8')
GLib.set_prgname(name)
Gdk.set_program_class(name)
w = Gtk.Window(title='Target ' + name, default_width=420, default_height=320)
v = Gtk.TextView()
w.add(v)
w.add_events(Gdk.EventMask.BUTTON_PRESS_MASK)


def key(_w, e):
    log.write('key %s %d\n' % (Gdk.keyval_name(e.keyval), int(e.state) & 0x4d))
    return bool(int(e.state) & 0x4c)


def button(_w, e, what):
    log.write('%s %d %d %d\n' % (what, e.button, e.x_root, e.y_root))
    return True


w.connect('key-press-event', key)
v.connect('button-press-event', button, 'press')
v.connect('button-release-event', button, 'release')
v.get_buffer().connect('changed', lambda b: log.write('text ' + repr(b.get_text(b.get_start_iter(), b.get_end_iter(), True)) + '\n'))
w.connect('destroy', Gtk.main_quit)
w.show_all()
Gtk.main()

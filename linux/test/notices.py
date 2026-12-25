"""Stands in for the desktop's notification service and writes down what it is asked to show."""
import sys

from gi.repository import Gio, GLib

XML = '''<node><interface name="org.freedesktop.Notifications"><method name="Notify"><arg type="s" direction="in"/><arg type="u" direction="in"/><arg type="s" direction="in"/><arg type="s" direction="in"/><arg type="s" direction="in"/><arg type="as" direction="in"/><arg type="a{sv}" direction="in"/><arg type="i" direction="in"/><arg type="u" direction="out"/></method></interface></node>'''


def call(_c, _s, _p, _i, _m, args, reply):
    with open(sys.argv[1], 'a', encoding='utf-8') as f:
        f.write(args.unpack()[4].replace('&apos;', "'").replace('&#39;', "'") + '\n')
    reply.return_value(GLib.Variant('(u)', (1,)))


Gio.bus_own_name(Gio.BusType.SESSION, 'org.freedesktop.Notifications', 0, lambda c, n: c.register_object('/org/freedesktop/Notifications', Gio.DBusNodeInfo.new_for_xml(XML).interfaces[0], call, None, None), None, None)
GLib.MainLoop().run()

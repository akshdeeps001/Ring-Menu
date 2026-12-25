#!/bin/bash
# linux/test/run.sh OUT [test names]   starts a screen, a window manager and sound, then runs test.py. Needs the packages listed in .github/workflows/linux.yml.
set -u
out=$(realpath -m "$1"); shift; mkdir -p "$out"; here=$(cd "$(dirname "$0")" && pwd)
export NOTICES=$out/notices.txt GTK_THEME= NO_AT_BRIDGE=0 GTK_MODULES=gail:atk-bridge LANG=C.UTF-8; unset GTK_THEME; : > "$NOTICES"
node "$here/feeds.mjs" /tmp/sites || exit 1
Xvfb :77 -screen 0 1280x1100x24 +extension XTEST & export DISPLAY=:77 GDK_BACKEND=x11; sleep 1
export XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-/tmp/run-$(id -u)}; mkdir -p "$XDG_RUNTIME_DIR"; chmod 700 "$XDG_RUNTIME_DIR"
dbus-run-session -- bash -c '
  gsettings set org.gnome.desktop.interface toolkit-accessibility true 2>/dev/null
  xsetroot -solid "#5b7a99"; (xfwm4 --compositor=on >/dev/null 2>&1 &); python3 "'"$here"'/notices.py" "$NOTICES" & sleep 1
  pulseaudio --start --exit-idle-time=-1 >/dev/null 2>&1; pactl load-module module-null-sink sink_name=t >/dev/null 2>&1; pactl set-default-sink t; setxkbmap us
  timeout 420 python3 "'"$here"'/test.py" /tmp/sites "'"$out"'" "$@"; code=$?; pulseaudio --kill; exit $code' _ "$@"
code=$?; kill %1; exit $code

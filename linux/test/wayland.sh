#!/bin/bash
# linux/test/wayland.sh sway|gnome OUT
set -u
kind=$1; out=$(realpath -m "$2"); mkdir -p "$out"; here=$(cd "$(dirname "$0")" && pwd)
node "$here/../../tools/build-linux.mjs" /tmp/ring-menu || exit 1
export HOME=$(mktemp -d) XDG_RUNTIME_DIR=/tmp/run-w LANG=C.UTF-8 LIBGL_ALWAYS_SOFTWARE=1 XDG_SESSION_TYPE=wayland; mkdir -p $XDG_RUNTIME_DIR; chmod 700 $XDG_RUNTIME_DIR; unset DISPLAY XDG_CONFIG_HOME XDG_DATA_HOME; export NO_AT_BRIDGE=1
mkdir -p $HOME/.local/bin; cp /tmp/ring-menu $HOME/.local/bin/ring-menu
if [ $kind = sway ]; then
  export WLR_BACKENDS=headless WLR_LIBINPUT_NO_DEVICES=1 WLR_RENDERER=pixman XDG_CURRENT_DESKTOP=sway
  printf 'output HEADLESS-1 resolution 1280x800 bg #5b7a99 solid_color\nxwayland disable\n' > /tmp/sway.conf
  timeout 100 dbus-run-session -- bash -c 'sway -c /tmp/sway.conf >"$2/sway.log" 2>&1 & sleep 3; export WAYLAND_DISPLAY=$(basename $(ls $XDG_RUNTIME_DIR/wayland-? | head -1)) SWAYSOCK=$(ls $XDG_RUNTIME_DIR/sway-ipc* | head -1); python3 "$1/wayland.py" sway $HOME/.local/bin/ring-menu "$2"' _ "$here" "$out"
else
  export XDG_CURRENT_DESKTOP=GNOME GNOME_SHELL_SESSION_MODE=user XDG_SESSION_DESKTOP=gnome
  timeout 150 dbus-run-session -- bash -c 'gnome-shell --headless --wayland --no-x11 --unsafe-mode --virtual-monitor 1280x800 >"$2/gnome.log" 2>&1 & sleep 9; export WAYLAND_DISPLAY=$(basename $(ls $XDG_RUNTIME_DIR/wayland-? | head -1)); $(ls /usr/libexec/gsd-media-keys /usr/lib/gnome-settings-daemon/gsd-media-keys 2>/dev/null | head -1) >"$2/gsd.log" 2>&1 & sleep 12; export WAYLAND_DISPLAY=$(basename $(ls $XDG_RUNTIME_DIR/wayland-? | head -1)); python3 "$1/wayland.py" gnome $HOME/.local/bin/ring-menu "$2"; code=$?; tail -5 "$2/gnome.log" "$2/gsd.log"; exit $code' _ "$here" "$out"
fi

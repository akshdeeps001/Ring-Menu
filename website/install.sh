#!/bin/sh
# Installs Ring Menu for the current user:   curl -fsSL https://ring-menu.vercel.app/install.sh | sh
# It puts one file in ~/.local/bin, adds it to your app menu and starts it when you sign in. No root needed.
# To remove it again:   ~/.local/bin/ring-menu --uninstall
set -eu

stop() { printf '%s\n' "$*" >&2; exit 1; }

main() {
  # GitHub first, because it counts downloads. The site has the same file if GitHub can't be reached.
  from='https://github.com/akshdeeps001/Ring-Menu/releases/download/v2.3/ring-menu https://ring-menu.vercel.app/download/ring-menu'
  [ -z "${RING_MENU_SITE:-}" ] || from="$RING_MENU_SITE/download/ring-menu"
  sum='85d3393886994f0a5dd8dc6ba81aca896ca6172406bdc4b68e7fd1e1e4245f22'
  [ "$(uname -s)" = Linux ] || stop 'This is the Linux version of Ring Menu. The Windows one is at https://ring-menu.vercel.app'
  [ "$(id -u)" -ne 0 ] || stop 'Run this as yourself, without sudo. Ring Menu installs for one user.'
  [ -x /usr/bin/python3 ] || stop 'Ring Menu needs Python 3. Install the package "python3", then run this again.'

  tmp=$(mktemp -d)
  trap 'rm -rf "$tmp"' EXIT
  if command -v curl >/dev/null 2>&1; then get() { curl -fsSL --connect-timeout 10 "$1" -o "$2" 2>/dev/null; }
  elif command -v wget >/dev/null 2>&1; then get() { wget -q -T 10 -t 1 -O "$2" "$1"; }
  else stop 'This needs curl or wget.'; fi
  good=''
  for url in $from; do
    if get "$url" "$tmp/ring-menu" && printf '%s  %s\n' "$sum" "$tmp/ring-menu" | sha256sum -c - >/dev/null 2>&1; then good=yes; break; fi
  done
  [ -n "$good" ] || stop "The download didn't arrive, or was changed on the way. Nothing was installed. Check your connection and try again in a minute."

  /usr/bin/python3 "$tmp/ring-menu" --check || stop 'Nothing was installed. Run this again once that is there.'

  dest="$HOME/.local/bin/ring-menu"
  mkdir -p "$HOME/.local/bin"
  chmod 755 "$tmp/ring-menu"
  cp "$tmp/ring-menu" "$dest.new"
  mv -f "$dest.new" "$dest"
  "$dest" --install
  echo "Ring Menu is installed. You'll find it in your app menu."
  if [ -n "${DISPLAY:-}${WAYLAND_DISPLAY:-}" ]; then
    sleep 1
    (setsid "$dest" </dev/null >/dev/null 2>&1 &)
  fi
}

main "$@"

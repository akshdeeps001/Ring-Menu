#!/bin/sh
# Installs Ring Menu for the current user:   curl -fsSL https://ring-menu.vercel.app/install.sh | sh
# It puts one file in ~/.local/bin, adds it to your app menu and starts it when you sign in. No root needed.
# To remove it again:   ~/.local/bin/ring-menu --uninstall
set -eu

stop() { printf '%s\n' "$*" >&2; exit 1; }

main() {
  site="${RING_MENU_SITE:-https://ring-menu.vercel.app}"
  sum='85d3393886994f0a5dd8dc6ba81aca896ca6172406bdc4b68e7fd1e1e4245f22'
  [ "$(uname -s)" = Linux ] || stop 'This is the Linux version of Ring Menu. The Windows one is at https://ring-menu.vercel.app'
  [ "$(id -u)" -ne 0 ] || stop 'Run this as yourself, without sudo. Ring Menu installs for one user.'
  [ -x /usr/bin/python3 ] || stop 'Ring Menu needs Python 3. Install the package "python3", then run this again.'

  tmp=$(mktemp -d)
  trap 'rm -rf "$tmp"' EXIT
  if command -v curl >/dev/null 2>&1; then curl -fsSL "$site/download/ring-menu" -o "$tmp/ring-menu"
  elif command -v wget >/dev/null 2>&1; then wget -qO "$tmp/ring-menu" "$site/download/ring-menu"
  else stop 'This needs curl or wget.'; fi
  printf '%s  %s\n' "$sum" "$tmp/ring-menu" | sha256sum -c - >/dev/null 2>&1 || stop "The download is damaged or was changed on the way. Nothing was installed. Try again in a minute."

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

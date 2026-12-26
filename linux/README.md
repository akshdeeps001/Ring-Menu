# Ring Menu for Linux

The same ring as on Windows, written for Linux with Python and GTK 3. One file, installed for you alone, no root needed.

```sh
curl -fsSL https://ring-menu.vercel.app/install.sh | sh
```

The script checks the download, puts `ring-menu` in `~/.local/bin`, adds it to your app menu and starts it when you sign in.
If Python's GTK parts are missing, it tells you the one line that adds them on your distribution.

To remove it: `~/.local/bin/ring-menu --uninstall`. Your shortcuts stay in `~/.config/ring-menu`.

## X11 or Wayland

| | X11 session | Wayland session |
| --- | --- | --- |
| Open the ring with a held mouse button | Yes | No |
| Open the ring with a key | Yes | GNOME: set up for you. Elsewhere: add a shortcut in your desktop's settings that runs `~/.local/bin/ring-menu --open` |
| Apps, files, websites, rings, volume, recent files | Yes | Yes |
| App rings, open windows, key presses, typed text | Yes | No |

Wayland doesn't let one app see or control another, which is what the last row and the mouse button need.
Not sure which you have? Settings in the app tells you when it is Wayland, or run `echo $XDG_SESSION_TYPE`.

## Using it

Hold the middle mouse button, point, let go. Or tap Alt + Q and click. Everything else is in [the Windows guide](../RingMenu/README.md) and works the same, except:

- Letting go in the middle leaves the ring open. Click its middle or press Esc to close it.
- The clipboard, emoji and dictation actions are Windows only.
- An app ring's `app` in `shortcuts.json` is a window class or program name, such as `"firefox;librewolf"`. Icons can be `line:save` or `letters:PL`; the `glyph:` codes from Windows rings work too.
- No tray icon on your desktop? Start Ring Menu from the app menu to edit your ring. GNOME needs its AppIndicator extension to show one; Ubuntu has it.

## Building and testing

- `node tools/build-linux.mjs` writes `linux/ring-menu`. Node is all it needs, on any system.
- `linux/test/run.sh OUT` drives the real app with a real mouse and keyboard on a hidden screen; `linux/test/wayland.sh gnome OUT` does so inside GNOME. GitHub runs both on every change, on Ubuntu, Debian, Fedora and Arch.
- To publish: raise `VERSION` in `ringmenu/__init__.py`, run `node tools/release-linux.mjs "What is new"`, then `node tools/check.mjs page`, commit and push. GitHub adds the file to its releases, which the installer downloads from and which count downloads. Installed copies update from the site and are not counted.

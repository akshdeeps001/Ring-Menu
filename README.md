# Ring Menu

A small app for Windows and Linux: hold the middle mouse button and a ring of your shortcuts opens at the pointer. Point at one, let go, done.

Slices can open apps, files, folders and websites, press keys, type text, run several things at once or open another ring. The ring can change with the app in front; 28 ready-made rings are included, from browsers and Office to AutoCAD, Premiere Pro, After Effects and Filmora.

On Windows there are also rings for clipboard history, window layouts, selected text, music and timers. You can type to find a shortcut, share a ring as a link, and back up or sync your rings.

- **Site and film:** https://ring-menu.vercel.app
- **Download:** [RingMenu.exe](https://github.com/akshdeeps001/Ring-Menu/releases/latest/download/RingMenu.exe) ![Downloads](https://img.shields.io/github/downloads/akshdeeps001/Ring-Menu/total?label=downloads&color=fdb93a). No installer; needs Windows 10 or 11. The exe isn't code-signed, so Windows may show a SmartScreen warning the first time.
- **Linux:** `curl -fsSL https://ring-menu.vercel.app/install.sh | sh`. What works on X11 and on Wayland is in [`linux/README.md`](linux/README.md).
- **Rings to add:** https://ring-menu.vercel.app/rings/
- **Feedback:** https://ring-menu.vercel.app/feedback/. Messages are text files in the private Blob store of the Vercel project.
- **How to use it:** [`RingMenu/README.md`](RingMenu/README.md)

## What is here

| Folder | What it holds |
| --- | --- |
| `RingMenu/` | The Windows app. C# and WPF; `build.cmd` compiles it with the compiler that comes with Windows |
| `linux/` | The Linux app. Python and GTK 3, built into one file, with its tests |
| `website/` | The site, plain HTML, CSS and JavaScript. Vercel publishes this folder on every push to `main` |
| `launch-video/` | The launch film in 1440p at 60 fps. Picture and sound are drawn and synthesised in code |
| `tools/` | `build-site.mjs` writes the home page (`website/add/` is the page behind shared rings), `build-rings.mjs` writes the ring gallery from `rings.mjs`, `check.mjs` tests the site and the film |

The app keeps your shortcuts in `shortcuts.json` and `icons/` next to the exe or in `%LOCALAPPDATA%\RingMenu`. Both are ignored by git.

## After changing the Windows app

1. Raise `AssemblyVersion` in `RingMenu/src/App.cs`, quit Ring Menu from its tray icon and run `RingMenu\build.cmd`.
2. Run `node tools/release.mjs "What is new"`. It copies the exe to the site, signs it and writes `website/update.json`.
3. Run `node tools/check.mjs page`.
4. Commit and push. GitHub publishes the new version as a release, which the download button uses, and copies from version 2.3 on find the update within a day.

For Linux, see [`linux/README.md`](linux/README.md).

Signing needs the private key in `.ring-menu\signing-key.pem` in the maker's user folder. It is not in this repository; keep a backup.

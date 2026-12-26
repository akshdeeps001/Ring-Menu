# Ring Menu

A ring of shortcuts that opens at your mouse pointer. Windows 10 and 11, nothing to install.

Run `RingMenu.exe`. It lives in the system tray.

## Using it

- **Hold the middle mouse button**, point towards a slice, and let go. Let go in the middle and the ring disappears. Quick middle clicks and drags still go to your other apps.
- **Tap Alt + Q**, then click a slice. Holding Alt + Q works like holding the button.
- A slice with a short bar on its edge opens another ring. While holding, rest on it for a moment. The middle takes you back.
- Scroll while the ring is open to change the volume.
- Start typing while the ring is open to find any shortcut in any of your rings. Enter opens the highlighted one.
- Keyboard: 1 to 9 opens a slice, arrow keys and Enter also work, Backspace goes back, Esc closes.
- Right-click a slice to edit it. Click the tray icon to edit everything.

## What a slice can do

Open an app, file, folder or website; run a Windows action; open another ring; open several things at once;
press keys; type text; list your open windows or recent files. Each ring holds up to 12.

These rings fill themselves too:

- **Clipboard history**: the last things you copied. Choose one and it's pasted where you were; right-click one to forget it.
  It works once a ring has this slice. It is kept in memory only, skips what a password manager marks as private, and can be turned off in Settings.
- **Window layouts**: puts the window in a half, a corner, the centre or full screen. **Setups** remembers where all your windows are and brings them back, starting apps that are closed.
- **Selected text**: searches or translates what you selected, or changes it to capitals, title case or small letters. Searching and translating open a website with that text.
- **Music**: play, pause, next and previous, with the song that's playing in the middle.
- **Timer**: 5 minutes to an hour, with a reminder in the corner of the screen. Timers stop when Ring Menu closes.

An app ring replaces your main ring while that app is in front. The desktop and taskbar always show your main ring.

There are ready-made rings for browsers, Firefox, File Explorer, AutoCAD, Word, Excel, PowerPoint, Adobe Acrobat, OneNote,
VS Code and Cursor, Android Studio, Terminal, Discord, Teams, Slack, Zoom, VLC, Spotify, Photos, Paint, Notepad, Photoshop,
Illustrator, Premiere Pro, After Effects, Filmora, Figma and Blender. Click **App rings** in the editor to add the ones for apps you have, or start one for any other app.
They use each app's standard Windows shortcuts. If you changed an app's keys, click the slice and press yours.

In `shortcuts.json`, `app` can name several programs (`"chrome.exe;brave.exe"`), `keys:` can hold several presses with spaces between them,
and `icon` can be `glyph:E710` (a code from Segoe Fluent Icons) or `letters:PL`.

Typed text is stored unencrypted, so don't use it for passwords.

## Sharing, backup and sync

- **Share** in the editor gives a link or a `.ringmenu` file. The link opens a page that shows the ring and hands it to Ring Menu; the ring is inside the link and never reaches the site.
  Shortcuts to files, folders and programs that only exist on your PC are left out, and Ring Menu shows the whole ring before it adds one.
  To open these links, the app registers `ringmenu:` and `.ringmenu` for your Windows user when it starts.
- **Save a backup** in Settings puts your rings, settings and icons in one zip file. **Restore a backup** brings them back and keeps what you had in another zip.
- **Sync** keeps your rings the same on several PCs through a folder you choose, such as one in OneDrive. If two PCs change them at the same time, the newer change stays and the other is kept in a zip next to your settings.
- **The gallery** at https://ring-menu.vercel.app/rings/ has rings to add with one click. **Rings from the gallery** in the editor opens it.

## Feedback

**Send feedback** in Settings and in the tray menu opens a form on the website. It fills in your version of Ring Menu and Windows, shows you that, and sends nothing until you press Send.

## Updates

Once a day the app asks https://ring-menu.vercel.app whether there is a newer version. In Settings you choose what happens then:
**Automatic** installs it while you're away from the PC, **Tell me first** only shows a notice, and **Off** never looks.
Every update is signed, and the app refuses one that isn't. If a new version doesn't start on your PC, the one you had comes back.

## Files

- `shortcuts.json`: your rings and settings. If it sits next to the exe, everything stays in that folder and you can move it as one thing.
  Otherwise the app keeps it in `%LOCALAPPDATA%\RingMenu`.
- `icons\`: pictures you chose, and site icons downloaded once from each website you add.
- `src\` and `build.cmd`: the source. Quit Ring Menu, then run `build.cmd` to rebuild with the compiler built into Windows.
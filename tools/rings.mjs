// The rings on https://ring-menu.vercel.app/rings/. After changing them, run node tools/build-rings.mjs.
// A slice is "name|what it does|icon", as in RingMenu/src/ReadyRings.cs. What it does: keys with a space between presses that follow each other;
// ">text" to type ("/" presses Enter); "@action"; a web address; or "=" and any other target the app knows, such as "=timer:25".
// Icon: a code from the Windows icon font, or up to three letters. Leave it out for a website: the app fetches the site's own.
// An app ring names its programs in "app". Only shortcuts from the maker's own documentation belong here.
import fs from 'node:fs';
const ring = (id, name, says, slices, app) => ({ id, name, says, slices, app });
export const groups = [
  ['work', 'Study and work', [
    ring('study', 'Study session', 'A 25-minute timer, places to look things up, and translate for the text you selected.', ['25 minutes|=timer:25|25', 'Google Scholar|https://scholar.google.com/', 'Wikipedia|https://www.wikipedia.org/', 'Khan Academy|https://www.khanacademy.org/', 'Search selection|=select:search|E721', 'Translate it|=select:translate|E8C1', 'Calculator|=%windir%\\System32\\calc.exe|E8EF', '5 minute break|=timer:5|5']),
    ring('google-docs', 'Google Docs', 'For writing: headings, lists, comments and the word count.', ['Heading 1|Ctrl+Alt+1|H1', 'Heading 2|Ctrl+Alt+2|H2', 'Bullets|Ctrl+Shift+8|E8FD', 'Checklist|Ctrl+Shift+9|E762', 'Comment|Ctrl+Alt+M|E90A', 'Add a link|Ctrl+K|E71B', 'Paste as plain text|Ctrl+Shift+V|E77F', 'Word count|Ctrl+Shift+C|123', 'Undo|Ctrl+Z|E7A7']),
    ring('gmail', 'Gmail', 'First turn on keyboard shortcuts in Gmail’s settings.', ['New mail|C|E710', 'Search|OemQuestion|E721', 'Reply|R|E8CA', 'Reply to all|A|All', 'Forward|F|E72A', 'Archive|E|E7B8', 'Star|S|E734', 'Mark unread|Shift+U|E715', 'Send|Ctrl+Return|E724']),
    ring('new-google', 'New Google file', 'Starts a blank one in your browser.', ['Document|https://docs.new', 'Sheet|https://sheets.new', 'Slides|https://slides.new', 'Form|https://forms.new', 'Meeting|https://meet.new', 'Note|https://keep.new', 'Calendar event|https://cal.new']),
    ring('google-meet', 'Google Meet', 'For calls in the browser.', ['Microphone|Ctrl+D|E720', 'Camera|Ctrl+E|E714', 'Raise hand|Ctrl+Alt+H|E8E1', 'Chat|Ctrl+Alt+C|E8BD', 'People|Ctrl+Alt+P|E716']),
    ring('replies', 'Quick replies', 'Types a reply where you are writing. Send it yourself, or change the words first.', ['Got it|>Thanks, got it.|E73E', 'On my way|>On my way.|Go', 'Call later|>Can I call you later?|E717', 'Sounds good|>Sounds good.|OK', 'Will check|>I’ll check and get back to you.|E721', 'Running late|>Sorry, I’m running a few minutes late.|E823', 'Thank you|>Thank you so much!|EB51']),
    ring('notion', 'Notion', 'Opens while Notion is in front.', ['Search|Ctrl+P|E721', 'New page|Ctrl+N|E710', 'Heading 1|Ctrl+Shift+1|H1', 'Heading 2|Ctrl+Shift+2|H2', 'To-do|Ctrl+Shift+4|E762', 'Bullets|Ctrl+Shift+5|E8FD', 'Dark or light|Ctrl+Shift+L|E771', 'Undo|Ctrl+Z|E7A7'], 'notion.exe'),
    ring('obsidian', 'Obsidian', 'Opens while Obsidian is in front.', ['Open a note|Ctrl+O|E8AB', 'New note|Ctrl+N|E710', 'Commands|Ctrl+P|E756', 'Search all notes|Ctrl+Shift+F|E721', 'Read or edit|Ctrl+E|E70F', 'Graph|Ctrl+G|E840', 'Undo|Ctrl+Z|E7A7'], 'obsidian.exe')]],
  ['create', 'Creating', [
    ring('resolve', 'DaVinci Resolve', 'Cutting, marks and the pages you switch between.', ['Play / Pause|Space|E768', 'Cut here|Ctrl+B|E8C6', 'Mark in|I|I', 'Mark out|O|O', 'Transition|Ctrl+T|E8AB', 'Fit timeline|Shift+Z|E9A6', 'Edit page|Shift+4|Ed', 'Color page|Shift+6|Co', 'Deliver page|Shift+8|E898', 'Undo|Ctrl+Z|E7A7'], 'resolve.exe'),
    ring('lightroom', 'Lightroom Classic', 'Picking, developing and exporting photos.', ['Grid|G|E80A', 'Develop|D|D', 'Crop|R|E7A8', 'Before and after|Oem5|E8AB', 'Pick|P|E73E', 'Reject|X|E711', 'Copy settings|Ctrl+Shift+C|E8C8', 'Paste settings|Ctrl+Shift+V|E77F', 'Export|Ctrl+Shift+E|E898', 'Undo|Ctrl+Z|E7A7'], 'lightroom.exe'),
    ring('sketchup', 'SketchUp', 'The drawing tools you change between all day.', ['Select|Space|E8B0', 'Line|L|L', 'Rectangle|R|R', 'Circle|C|C', 'Push / Pull|P|P', 'Move|M|M', 'Orbit|O|O', 'Eraser|E|E', 'Zoom extents|Shift+Z|E9A6', 'Undo|Ctrl+Z|E7A7'], 'sketchup.exe'),
    ring('revit', 'Revit', 'Two-letter commands, typed for you.', ['Wall|W A|WA', 'Door|D R|DR', 'Window|W N|WN', 'Align|A L|AL', 'Move|M V|MV', 'Copy|C O|CO', 'Trim|T R|TR', 'Dimension|D I|DI', 'Undo|Ctrl+Z|E7A7'], 'revit.exe'),
    ring('creator', 'Creator links', 'Pictures, fonts, colours and your channel.', ['YouTube Studio|https://studio.youtube.com/', 'Canva|https://www.canva.com/', 'Pexels|https://www.pexels.com/', 'Pixabay|https://pixabay.com/', 'Unsplash|https://unsplash.com/', 'Google Fonts|https://fonts.google.com/', 'Coolors|https://coolors.co/'])]],
  ['code', 'Coding', [
    ring('git', 'Git commands', 'Types them in your terminal. You press Enter, so nothing runs by surprise.', ['Status|>git status|ST', 'What changed|>git diff|DI', 'Add everything|>git add -A|ADD', 'Commit|>git commit -m "|CO', 'Pull|>git pull|E896', 'Push|>git push|E898', 'New branch|>git switch -c |BR', 'Last commits|>git log --oneline -10|LOG', 'Stash|>git stash|SH']),
    ring('jetbrains', 'IntelliJ, PyCharm, WebStorm', 'The Windows keys these three share.', ['Run|Shift+F10|E768', 'Debug|Shift+F9|EBE8', 'Stop|Ctrl+F2|E71A', 'Find anywhere|LeftShift LeftShift|E721', 'Format file|Ctrl+Alt+L|E943', 'Rename|Shift+F6|E8AC', 'Go to definition|Ctrl+B|E8AD', 'Comment line|Ctrl+OemQuestion|//', 'Undo|Ctrl+Z|E7A7'], 'idea64.exe;pycharm64.exe;webstorm64.exe'),
    ring('visual-studio', 'Visual Studio', 'Build, run and step through.', ['Run|F5|E768', 'Build|Ctrl+Shift+B|BLD', 'Breakpoint|F9|E840', 'Step over|F10|E72A', 'Step into|F11|E74B', 'Stop|Shift+F5|E71A', 'Go to definition|F12|E8AD', 'Format file|Ctrl+K Ctrl+D|E943', 'Save|Ctrl+S|E74E', 'Undo|Ctrl+Z|E7A7'], 'devenv.exe'),
    ring('developer', 'Developer sites', 'Where answers and code live.', ['GitHub|https://github.com/', 'Stack Overflow|https://stackoverflow.com/', 'MDN|https://developer.mozilla.org/', 'DevDocs|https://devdocs.io/', 'npm|https://www.npmjs.com/', 'Can I use|https://caniuse.com/', 'Regex101|https://regex101.com/', 'Vercel|https://vercel.com/'])]],
  ['windows', 'Windows itself', [
    ring('windows-tools', 'Windows tools', 'The useful ones hidden behind key combinations.', ['Screenshot|@screenshot|E722', 'Emoji|@emoji|E76E', 'Voice typing|@dictate|E720', 'Task Manager|Ctrl+Shift+Escape|TM', 'Copied items|@clipboard|E77F', 'Second screen|Win+P|2nd', 'Quick settings|Win+A|E713', 'Show desktop|@desktop|E7F4', 'Lock|@lock|E72E']),
    ring('pc-settings', 'PC settings', 'Straight to the page you need.', ['Display|=ms-settings:display|E7F4', 'Sound|=ms-settings:sound|E767', 'Bluetooth|=ms-settings:bluetooth|E702', 'Wi-Fi|=ms-settings:network-wifi|E701', 'Storage|=ms-settings:storagesense|E74E', 'Apps|=ms-settings:appsfeatures|E80A', 'Wallpaper|=ms-settings:personalization-background|E771', 'Windows Update|=ms-settings:windowsupdate|E72C']),
    ring('game-bar', 'Game recording', 'Uses Xbox Game Bar, which comes with Windows.', ['Game Bar|Win+G|GB', 'Record or stop|Win+Alt+R|REC', 'Save last moments|Win+Alt+G|E823', 'Screenshot|Win+Alt+PrintScreen|E722', 'Microphone|Win+Alt+M|E720']),
    ring('symbols', 'Symbols', 'Types the ones your keyboard doesn’t have.', ['Rupee|>₹|₹', 'Euro|>€|€', 'Pound|>£|£', 'Degree|>°|°', 'Times|>×|×', 'Divide|>÷|÷', 'Half|>½|½', 'Tick|>✓|✓', 'About equal|>≈|≈', 'Arrow|>→|→', 'Copyright|>©|©', 'Trademark|>™|™'])]],
  ['fun', 'Watch and browse', [
    ring('youtube', 'YouTube', 'Controls the video you are watching in the browser.', ['Play / Pause|K|E768', 'Forward 10 s|L|+10', 'Full screen|F|E740', 'Captions|C|CC', 'Faster|Shift+OemPeriod|x+', 'Slower|Shift+OemComma|x-', 'Next video|Shift+N|E893', 'Mute|M|E74F', 'Back 10 s|J|-10']),
    ring('watch', 'Watch something', 'Films, series, streams and music.', ['Netflix|https://www.netflix.com/', 'YouTube|https://www.youtube.com/', 'Prime Video|https://www.primevideo.com/', 'Hotstar|https://www.hotstar.com/', 'Twitch|https://www.twitch.tv/', 'Spotify|https://open.spotify.com/']),
    ring('social', 'Social', 'Your feeds and messages, one flick away.', ['Instagram|https://www.instagram.com/', 'WhatsApp|https://web.whatsapp.com/', 'X|https://x.com/', 'Reddit|https://www.reddit.com/', 'Facebook|https://www.facebook.com/', 'LinkedIn|https://www.linkedin.com/', 'Pinterest|https://www.pinterest.com/']),
    ring('ai', 'AI assistants', 'Opens the one you want to ask.', ['Claude|https://claude.ai/', 'ChatGPT|https://chatgpt.com/', 'Gemini|https://gemini.google.com/', 'Perplexity|https://www.perplexity.ai/', 'Copilot|https://copilot.microsoft.com/'])]],
];

/// A ring as the app reads it. The order of the fields is the order the app writes them in.
export function shared(r) {
  const shortcuts = r.slices.map((line) => {
    const [name, does, icon] = line.split('|');
    const target = does[0] === '>' ? 'text:' + does.slice(1).replaceAll('/', '\n') : does[0] === '@' ? 'action:' + does.slice(1) : does[0] === '=' ? does.slice(1) : /^https:/.test(does) ? does : 'keys:' + does;
    return { name, target, ...(icon ? { icon: (/^[0-9A-F]{4}$/.test(icon) ? 'glyph:' : 'letters:') + icon } : {}) };
  });
  if (r.app) shortcuts.push({ name: 'My ring', target: 'main:' });
  return { ringMenu: 1, name: r.name, ...(r.app ? { app: r.app } : {}), shortcuts };
}
/// The ready-made rings, read from the app's own source.
export function included(root) {
  const src = fs.readFileSync(root + '/RingMenu/src/ReadyRings.cs', 'utf8'), body = src.slice(src.indexOf('All ='), src.indexOf('static readonly ReadyRing other'));
  return body.split(/\n\s+R\(/).slice(1).map((x) => { const s = [...x.matchAll(/"((?:[^"\\]|\\.)*)"/g)].map((m) => JSON.parse('"' + m[1] + '"')); return ring('app-' + s[0].toLowerCase().replace(/[^a-z0-9]+/g, '-'), s[0], '', s.slice(3), s[1]); });
}

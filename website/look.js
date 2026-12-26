// What a slice looks like and what it does, in words. Shared by the gallery (tools/build-rings.mjs) and the page behind share links.
(function (root) {
  const icons = Object.assign({}, root.Ring.icons, {
    mic: 'M12 3a3 3 0 0 0-3 3v5a3 3 0 0 0 6 0V6a3 3 0 0 0-3-3ZM6 11a6 6 0 0 0 12 0M12 17v4', list: 'M9 6h11M9 12h11M9 18h11M4.5 6h.01M4.5 12h.01M4.5 18h.01',
    heart: 'M12 20S4 15 4 9a4.2 4.2 0 0 1 8-1.8A4.2 4.2 0 0 1 20 9c0 6-8 11-8 11Z', chat: 'M5 5h14a1.5 1.5 0 0 1 1.5 1.5v8A1.5 1.5 0 0 1 19 16h-7l-5 4v-4H5a1.5 1.5 0 0 1-1.5-1.500v-8A1.5 1.5 0 0 1 5 5Z',
    person: 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8ZM4.5 20c.8-4 3.8-6 7.5-6s6.7 2 7.5 6', print: 'M7 8V4h10v4M7 17H4.500V9.500A1.5 1.5 0 0 1 6 8h12a1.5 1.5 0 0 1 1.5 1.500V17H17M7 14h10v6H7Z',
    clock: 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18ZM12 7v5l3.5 2', cut: 'M6 8.500a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5ZM6 20.500a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5ZM8 8l12 9M8 16l12-9',
    check: 'M5 12.500l4.5 4.500L19 7.5', mail: 'M4 6h16v12H4ZM4 7l8 6 8-6', phones: 'M4 15v-2a8 8 0 0 1 16 0v2M4 14h3v6H5.500A1.5 1.5 0 0 1 4 18.500ZM20 14h-3v6h1.500a1.5 1.5 0 0 0 1.5-1.500Z', smile: 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18ZM8.5 14a4 4 0 0 0 7 0M9 9.500h.01M15 9.500h.01',
    link: 'M10 14l4-4M8.5 11.5l-2 2a3.5 3.5 0 0 0 5 5l2-2M15.5 12.5l2-2a3.5 3.5 0 0 0-5-5l-2 2', star: 'M12 4l2.5 5.2 5.5.8-4 4 1 5.7-5-2.7-5 2.7 1-5.7-4-4 5.5-.8Z', screen: 'M4 5h16v11H4ZM9 20h6M12 16v4', bluetooth: 'M7 8l10 8-5 4V4l5 4L7 16', wifi: 'M3.5 9.500a12 12 0 0 1 17 0M6.5 13a8 8 0 0 1 11 0M9.5 16.300a4 4 0 0 1 5 0M12 19.500h.01', redo: 'M20 9H9a5 5 0 0 0 0 10h6M16 5l4 4-4 4' });
  // Codes from the Windows icon font, which other computers and phones don't have, and the drawing that stands in for each.
  const codes = { E710: 'plus', E72A: 'next', E893: 'next', E711: 'close', E7A7: 'undo', E7A6: 'redo', E721: 'search', E72C: 'reload', E7AD: 'reload', E8EE: 'reload', E727: 'private', E896: 'download', E74B: 'down', E72B: 'back', E892: 'back', E8F4: 'folder', E8B7: 'folder', E8C8: 'copy', E77F: 'note', E7C3: 'note', E8AC: 'text', E8DD: 'text', E946: 'help', E8A7: 'windows', E70F: 'pen', E7E6: 'pen', E9A6: 'extents', E740: 'extents', E7A8: 'extents', E74E: 'save', E8FD: 'list', E90A: 'chat', E8BD: 'chat', E8BF: 'chat', E749: 'print', E71C: 'filter', E80A: 'grid', E8A1: 'grid', E90C: 'grid', E762: 'check', E73E: 'check', E8E3: 'text', E786: 'text', E943: 'brace', E756: 'terminal', E8AD: 'next', E768: 'play', E71A: 'square', E720: 'mic', E7F6: 'phones', E8AB: 'swap', E8B1: 'swap', E76E: 'smile', E714: 'camera', E722: 'camera', E8E1: 'up', E898: 'up', E716: 'person', E7F0: 'text', E74F: 'mute', E767: 'volume', EB51: 'heart', E8A3: 'search', E71F: 'search', E8B3: 'layers', E8E6: 'layers', E81E: 'layers', E737: 'square', E74D: 'trash', E8C6: 'cut', E9E9: 'tune', E823: 'clock', E840: 'dot', E734: 'star', E702: 'bluetooth', E701: 'wifi', E7F4: 'screen', E771: 'palette', E8EF: 'calculator', E715: 'mail', E8D6: 'note', E8C1: 'text', E71B: 'link', E8CA: 'back', E7B8: 'folder', E724: 'next', E717: 'phones', E8B0: 'move', EBE8: 'brace', E713: 'tune', E72E: 'lock' };
  const kinds = { recent: ['Lists your recent files', 'recent'], windows: ['Lists your open windows', 'windows'], main: ['Opens your main ring', 'home'], clipboard: ['Lists what you copied', 'copy'], layouts: ['Puts the window in a half, a corner or full screen', 'grid'],
    setups: ['Brings back a saved window setup', 'grid'], selection: ['Searches, translates or changes the text you selected', 'search'], music: ['Shows what is playing, with controls', 'volume'], timers: ['Starts a timer', 'clock'],
    layout: ['Moves the window in front', 'grid'], select: ['Uses the text you selected', 'search'], action: ['Does something in Windows, such as volume or lock', 'windows'], ring: ['Opens another ring', 'ring'], multi: ['Opens several at once', 'layers'] };
  const keys = { D0: '0', D1: '1', D2: '2', D3: '3', D4: '4', D5: '5', D6: '6', D7: '7', D8: '8', D9: '9', OemPlus: '=', OemMinus: '-', OemPeriod: '.', OemComma: ',', OemQuestion: '/', Oem2: '/', Oem3: '`', OemTilde: '`', Oem5: '\\', OemPipe: '\\', OemOpenBrackets: '[', OemCloseBrackets: ']', OemSemicolon: ';', Return: 'Enter', Escape: 'Esc', PageUp: 'Page Up', PageDown: 'Page Down', LeftShift: 'Shift', PrintScreen: 'Print Screen', Snapshot: 'Print Screen', Back: 'Backspace' };
  const press = (t) => t.trim().split(/\s+/).map((c) => c.split('+').map((k) => Object.hasOwn(keys, k) ? keys[k] : k).join(' + ')).join(', then ');

  function about(s) {
    const t = String((s && s.target) ?? '').slice(0, 5000), at = t.indexOf(':'), kind = t.slice(0, at).toLowerCase(), rest = t.slice(at + 1);
    if (kind === 'keys') return ['Presses ' + press(rest), 'keyboard'];
    if (kind === 'text') return ['Types “' + rest + '”', 'text'];
    if (kind === 'timer') return ['Starts a timer of ' + rest + ' minutes', 'clock'];
    if (Object.hasOwn(kinds, kind)) return kinds[kind];
    if (/^https?:/i.test(t)) return ['Opens ' + t, 'globe'];
    if (/^shell:appsfolder/i.test(t)) return ['Opens an app', 'windows'];
    return ['Opens ' + t, /^shell:/i.test(t) ? 'folder' : 'windows'];
  }
  /// { letters } or { path }: what is drawn on the slice.
  function face(s) {
    const icon = String((s && s.icon) ?? ''), kind = about(s)[1];
    if (/^letters:./.test(icon)) return { letters: [...icon.slice(8)].slice(0, 3).join('') };
    const code = icon.slice(6).toUpperCase(); if (icon.startsWith('glyph:') && Object.hasOwn(codes, code)) return { path: icons[codes[code]] };
    if (kind === 'globe') { const first = [...String(s.name ?? '').trim()][0]; if (first) return { letters: first.toUpperCase() }; }
    return { path: icons[kind] };
  }
  // The centre's text, broken into at most three short lines.
  function lines(name, max = 14) { const r = []; for (const w of String(name).trim().split(/\s+/)) { const i = r.length - 1; if (i >= 0 && (r[i] + ' ' + w).length <= max) r[i] += ' ' + w; else r.push(w.slice(0, max)); } return r.slice(0, 3); }
  root.Look = { icons, codes, about, face, lines };
})(typeof window === 'undefined' ? globalThis : window);

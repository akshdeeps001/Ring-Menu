"""Ready-made rings for well-known Linux apps, with each app's standard shortcuts."""
from .model import AppRing, Shortcut

# name | apps it is for (window class or program) | menu ids that show it is installed | slices.
# A slice is "name|what it does|picture". What it does: keys, with a space between presses that follow each other; ">text" to type ("/" presses Enter); or "@action".
# Picture: one of the line pictures, or "'" and up to three letters.
BROWSER = ['New tab|Ctrl+T|plus', 'Next tab|Ctrl+Tab|next', 'Close tab|Ctrl+W|close', 'Reopen closed tab|Ctrl+Shift+T|undo', 'Find on page|Ctrl+F|search', 'Reload|F5|reload']
ALL = [
    ('Browsers', 'google-chrome;chromium;chromium-browser;brave-browser;microsoft-edge;vivaldi-stable;opera', 'google-chrome;chromium;brave;com.brave.Browser;microsoft-edge;com.microsoft.Edge;vivaldi;opera',
     BROWSER + ['Private window|Ctrl+Shift+N|private', 'Downloads|Ctrl+J|download', 'Previous tab|Ctrl+Shift+Tab|back']),
    ('Firefox', 'firefox;firefox_firefox;firefox-esr;org.mozilla.firefox;librewolf', 'firefox;org.mozilla.firefox;librewolf',
     BROWSER + ['Private window|Ctrl+Shift+P|private', 'Downloads|Ctrl+Shift+Y|download', 'Previous tab|Ctrl+Shift+Tab|back']),
    ('Files', 'org.gnome.nautilus;nautilus;nemo;caja;thunar', 'org.gnome.Nautilus;nemo;caja;thunar',
     ['New folder|Ctrl+Shift+N|folder', 'Copy|Ctrl+C|copy', 'Paste|Ctrl+V|clipboard', 'Rename|F2|pen', 'Undo|Ctrl+Z|undo', 'Properties|Alt+Return|info', 'New tab|Ctrl+T|plus', 'Address bar|Ctrl+L|search']),
    ('Dolphin', 'dolphin;org.kde.dolphin', 'org.kde.dolphin',
     ['New folder|F10|folder', 'Copy|Ctrl+C|copy', 'Paste|Ctrl+V|clipboard', 'Rename|F2|pen', 'Split view|F3|split', 'Terminal|F4|terminal', 'New tab|Ctrl+T|plus', 'Undo|Ctrl+Z|undo']),
    ('Terminal', 'gnome-terminal-server;gnome-terminal;konsole;org.kde.konsole;xfce4-terminal;mate-terminal;tilix', 'org.gnome.Terminal;org.kde.konsole;xfce4-terminal;mate-terminal;com.gexperts.Tilix',
     ['New tab|Ctrl+Shift+T|plus', 'Copy|Ctrl+Shift+C|copy', 'Paste|Ctrl+Shift+V|clipboard', 'Find|Ctrl+Shift+F|search', 'Stop|Ctrl+C|square', 'Find a command|Ctrl+R|recent', 'Clear|Ctrl+L|trash', 'Close tab|Ctrl+Shift+W|close']),

    ('LibreOffice Writer', 'libreoffice-writer', 'libreoffice-writer;org.libreoffice.LibreOffice.writer',
     ['Save|Ctrl+S|save', 'Bold|Ctrl+B|\'B', 'Heading 1|Ctrl+1|\'H1', 'Heading 2|Ctrl+2|\'H2', 'Bullets|Shift+F12|list', 'Find|Ctrl+F|search', 'Comment|Ctrl+Alt+C|chat', 'Print|Ctrl+P|print', 'Undo|Ctrl+Z|undo']),
    ('LibreOffice Calc', 'libreoffice-calc', 'libreoffice-calc;org.libreoffice.LibreOffice.calc',
     ['Filter|Ctrl+Shift+L|filter', 'Edit cell|F2|pen', 'Fill down|Ctrl+D|down', 'Format cells|Ctrl+1|grid', 'Find|Ctrl+F|search', 'Save|Ctrl+S|save', 'Undo|Ctrl+Z|undo']),
    ('LibreOffice Impress', 'libreoffice-impress', 'libreoffice-impress;org.libreoffice.LibreOffice.impress',
     ['New slide|Ctrl+M|plus', 'Start show|F5|screen', 'Show from here|Shift+F5|play', 'Group|Ctrl+Shift+G|group', 'Save|Ctrl+S|save', 'Undo|Ctrl+Z|undo']),
    ('Thunderbird', 'thunderbird;org.mozilla.thunderbird;thunderbird-default', 'thunderbird;org.mozilla.Thunderbird',
     ['New message|Ctrl+N|pen', 'Reply|Ctrl+R|undo', 'Reply to all|Ctrl+Shift+R|people', 'Forward|Ctrl+L|next', 'Get mail|F5|reload', 'Send|Ctrl+Return|out']),

    ('VS Code and Cursor', 'code;vscodium;codium;cursor;code-oss', 'code;codium;cursor;com.visualstudio.code;com.vscodium.codium;code-oss',
     ['Command palette|Ctrl+Shift+P|terminal', 'Find a file|Ctrl+P|note', 'Search all files|Ctrl+Shift+F|search', "Terminal|Ctrl+Oem3|'>_", "Comment line|Ctrl+OemQuestion|'//", 'Format file|Ctrl+Shift+I|brace', 'Go to definition|F12|out', 'Run|F5|play', 'Save|Ctrl+S|save']),
    ('Android Studio', 'jetbrains-studio', 'android-studio;jetbrains-studio;com.google.AndroidStudio',
     ['Run|Shift+F10|play', 'Debug|Shift+F9|bug', 'Stop|Ctrl+F2|square', 'Find anywhere|LeftShift LeftShift|search', 'Format file|Ctrl+Alt+L|brace', 'Rename|Shift+F6|pen', "Comment line|Ctrl+OemQuestion|'//", 'Undo|Ctrl+Z|undo']),
    ('PyCharm and IntelliJ', 'jetbrains-pycharm;jetbrains-pycharm-ce;jetbrains-idea;jetbrains-idea-ce;jetbrains-webstorm;jetbrains-clion', 'pycharm;intellij;jetbrains-idea;webstorm;clion',
     ['Run|Shift+F10|play', 'Debug|Shift+F9|bug', 'Stop|Ctrl+F2|square', 'Find anywhere|LeftShift LeftShift|search', 'Format file|Ctrl+Alt+L|brace', 'Rename|Shift+F6|pen', "Comment line|Ctrl+OemQuestion|'//", 'Undo|Ctrl+Z|undo']),

    ('Discord', 'discord;com.discordapp.discord;vesktop', 'discord;com.discordapp.Discord;vesktop',
     ['Mute|Ctrl+Shift+M|mic', 'Deafen|Ctrl+Shift+D|headphones', 'Quick switch|Ctrl+K|swap', 'Search|Ctrl+F|search', 'Emoji|Ctrl+E|smile', 'Mark as read|Escape|check']),
    ('Slack', 'slack', 'slack;com.slack.Slack',
     ['Jump to|Ctrl+K|swap', 'New message|Ctrl+N|pen', 'Unreads|Ctrl+Shift+A|chat', 'Threads|Ctrl+Shift+T|layers', 'Huddle|Ctrl+Shift+H|headphones', 'Mute in huddle|Ctrl+Shift+Space|mic']),
    ('Zoom', 'zoom;zoom workplace', 'zoom;us.zoom.Zoom',
     ['Mute|Alt+A|mic', 'Camera|Alt+V|video', 'Raise hand|Alt+Y|up', 'Chat|Alt+H|chat', 'Participants|Alt+U|people', 'Full screen|Alt+F|extents']),

    ('VLC', 'vlc', 'vlc;org.videolan.VLC',
     ['Play / Pause|Space|play', 'Skip forward|Alt+Right|next', 'Full screen|F|extents', "Faster|OemCloseBrackets|'x+", "Slower|OemOpenBrackets|'x-", 'Subtitles|V|text', 'Mute|M|mute', 'Skip back|Alt+Left|back']),
    ('Spotify', 'spotify', 'spotify;com.spotify.Client',
     ['Play / Pause|@playpause|play', 'Next|@next|skipnext', 'Search|Ctrl+K|search', 'Like|Alt+Shift+B|heart', 'Shuffle|Ctrl+S|shuffle', 'Repeat|Ctrl+R|repeat', 'Previous|@previous|skipback']),

    ('GIMP', 'gimp;gimp-2.10;gimp-3.0;gimp-2.99', 'gimp;org.gimp.GIMP',
     ["Paintbrush|P|'P", "Pencil|N|'N", 'Crop|Shift+C|crop', 'Scale|Shift+S|extents', 'New layer|Ctrl+Shift+N|plus', 'Duplicate layer|Ctrl+Shift+D|copy', 'Select none|Ctrl+Shift+A|close', 'Export|Ctrl+Shift+E|up', 'Undo|Ctrl+Z|undo']),
    ('Inkscape', 'org.inkscape.inkscape;inkscape', 'org.inkscape.Inkscape;inkscape',
     ["Selector|S|'S", "Edit nodes|N|'N", "Pen|B|'B", "Text|T|'T", 'Group|Ctrl+G|group', 'Ungroup|Ctrl+Shift+G|close', 'Fill and stroke|Ctrl+Shift+F|palette', 'Export|Ctrl+Shift+E|up', 'Undo|Ctrl+Z|undo']),
    ('Krita', 'krita', 'org.kde.krita;krita',
     ["Brush|B|'B", "Eraser on or off|E|'E", 'Transform|Ctrl+T|crop', 'New layer|Insert|plus', 'Duplicate layer|Ctrl+J|copy', 'Deselect|Ctrl+Shift+A|close', 'Save|Ctrl+S|save', 'Undo|Ctrl+Z|undo']),
    ('Blender', 'blender', 'blender;org.blender.Blender',
     ["Move|G|'G", "Rotate|R|'R", "Scale|S|'S", "Extrude|E|'E", "Loop cut|Ctrl+R|'LC", 'Duplicate|Shift+D|copy', 'Edit mode|Tab|pen', 'Save|Ctrl+S|save', 'Undo|Ctrl+Z|undo']),
    ('Kdenlive', 'kdenlive;org.kde.kdenlive', 'org.kde.kdenlive;kdenlive',
     ['Play / Pause|Space|play', 'Cut here|Shift+R|trim', "Selection|S|'S", "Razor|X|'X", 'Delete|Delete|trash', "Mark in|I|'I", "Mark out|O|'O", 'Render|Ctrl+Return|up', 'Undo|Ctrl+Z|undo']),
    ('DaVinci Resolve', 'resolve', 'com.blackmagicdesign.resolve;DaVinciResolve',
     ['Play / Pause|Space|play', 'Cut here|Ctrl+B|trim', "Selection|A|'A", "Blade|B|'B", "Trim|T|'T", 'Ripple delete|Delete|trash', "Mark in|I|'I", "Mark out|O|'O", 'Undo|Ctrl+Z|undo']),
]
OTHER = ['Copy|Ctrl+C|copy', 'Paste|Ctrl+V|clipboard', 'Save|Ctrl+S|save', 'Undo|Ctrl+Z|undo']


class Ready:
    def __init__(self, name, apps, ids, slices):
        self.name, self.apps, self.ids, self.slices = name, apps, [i.lower() for i in ids.split(';')], slices

    def installed_as(self, apps):
        """The id of an installed app it is for, or None."""
        for i in self.ids:
            for _, a in apps:
                b = a.lower()[:-8] if a.endswith('.desktop') else a.lower()
                if b == i or b.startswith((i + '-', i + '_', i + '.')) or b.endswith('_' + i):       # also "firefox_firefox" and "google-chrome-stable"
                    return a
        return None


RINGS = [Ready(*r) for r in ALL]


def ready_for(names):
    return next((r for r in RINGS if AppRing(r.name, r.apps, []).is_for(names)), None)


def make(name, app):
    """A new ring for an app: the ready-made one, or a few keys nearly every app understands."""
    r = ready_for([n.strip().lower() for n in app.split(';')])
    items = []
    for line in r.slices if r else OTHER:
        label, does, picture = line.split('|')
        target = 'text:' + does[1:].replace('/', '\n') if does[0] == '>' else 'action:' + does[1:] if does[0] == '@' else 'keys:' + does
        items.append(Shortcut(label, target, icon='letters:' + picture[1:] if picture[0] == "'" else 'line:' + picture))
    items.append(Shortcut('My ring', 'main:'))
    return AppRing(r.name if r else name, r.apps if r else app, items)

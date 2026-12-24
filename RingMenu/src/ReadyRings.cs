using System;
using System.Collections.Generic;
using System.Linq;

namespace RingMenu
{
    /// Ready-made rings for well-known apps, so a new app ring starts out useful.
    class ReadyRing
    {
        public string Name, Exes;      // Exes: every program it is for, separated by ";"
        string[] marks, slices;        // marks: parts of the ids these apps have in the Start menu, used to see what is installed

        /// A slice is "name|what it does|icon". What it does: keys, with a space between presses that follow each other;
        /// ">text" to type (a "/" presses Enter); or "@action". Icon: a code from Windows' icon font, or up to three letters.
        static ReadyRing R(string name, string exes, string marks, params string[] slices)
        {
            return new ReadyRing { Name = name, Exes = exes, marks = marks.Split(';'), slices = slices };
        }

        public static readonly ReadyRing[] All =
        {
            R("Browsers", "brave.exe;chrome.exe;msedge.exe;opera.exe;vivaldi.exe", "Brave;Chrome;MSEdge;OperaSoftware;Vivaldi",
                "New tab|Ctrl+T|E710", "Next tab|Ctrl+Tab|E72A", "Close tab|Ctrl+W|E711", "Reopen closed tab|Ctrl+Shift+T|E7A7", "Find on page|Ctrl+F|E721",
                "Reload|F5|E72C", "Private window|Ctrl+Shift+N|E727", "Downloads|Ctrl+J|E896", "Previous tab|Ctrl+Shift+Tab|E72B"),
            R("Firefox", "firefox.exe", "Firefox;308046B0AF4A39CB",
                "New tab|Ctrl+T|E710", "Next tab|Ctrl+Tab|E72A", "Close tab|Ctrl+W|E711", "Reopen closed tab|Ctrl+Shift+T|E7A7", "Find on page|Ctrl+F|E721",
                "Reload|F5|E72C", "Private window|Ctrl+Shift+P|E727", "Downloads|Ctrl+J|E896", "Previous tab|Ctrl+Shift+Tab|E72B"),
            R("File Explorer", "explorer.exe", "Microsoft.Windows.Explorer",
                "New folder|Ctrl+Shift+N|E8F4", "Copy|Ctrl+C|E8C8", "Paste|Ctrl+V|E77F", "Rename|F2|E8AC", "Undo|Ctrl+Z|E7A7", "Properties|Alt+Return|E946",
                "New window|Ctrl+N|E8A7", "New tab|Ctrl+T|E710", "Address bar|Alt+D|E70F"),

            R("AutoCAD", "acad.exe", "acad.exe;AutoCAD",
                "Line|>_LINE/|L", "Polyline|>_PLINE/|PL", "Circle|>_CIRCLE/|C", "Move|>_MOVE/|M", "Copy|>_COPY/|CO", "Trim|>_TRIM/|TR", "Offset|>_OFFSET/|O",
                "Dimension|>_DIM/|DIM", "Zoom extents|>_ZOOM/_E/|E9A6", "Undo|Ctrl+Z|E7A7"),
            R("Word", "winword.exe", "WINWORD.EXE",
                "Save|Ctrl+S|E74E", "Bold|Ctrl+B|E8DD", "Heading 1|Ctrl+Alt+1|H1", "Heading 2|Ctrl+Alt+2|H2", "Bullets|Ctrl+Shift+L|E8FD", "Find|Ctrl+F|E721",
                "Comment|Ctrl+Alt+M|E90A", "Print|Ctrl+P|E749", "Undo|Ctrl+Z|E7A7"),
            R("Excel", "excel.exe", "EXCEL.EXE",
                "Sum|Alt+OemPlus|\u03A3", "Filter|Ctrl+Shift+L|E71C", "Insert row|Shift+Space Ctrl+Shift+OemPlus|E710", "Edit cell|F2|E70F", "Fill down|Ctrl+D|E74B",
                "Format cells|Ctrl+1|E80A", "Find|Ctrl+F|E721", "Save|Ctrl+S|E74E", "Undo|Ctrl+Z|E7A7"),
            R("PowerPoint", "powerpnt.exe", "POWERPNT.EXE",
                "New slide|Ctrl+M|E710", "Duplicate|Ctrl+D|E8C8", "Start show|F5|E786", "Show from here|Shift+F5|E768", "Group|Ctrl+G|E8B3", "Centre text|Ctrl+E|E8E3",
                "Save|Ctrl+S|E74E", "Undo|Ctrl+Z|E7A7"),
            R("Adobe Acrobat", "acrobat.exe;acrord32.exe", "AcrobatReader;Acrobat.exe;AcroRd32.exe;Adobe.Acrobat",
                "Next page|Right|E72A", "Find|Ctrl+F|E721", "Zoom in|Ctrl+OemPlus|E8A3", "Zoom out|Ctrl+OemMinus|E71F", "Fit page|Ctrl+0|E9A6", "Rotate|Ctrl+Shift+OemPlus|E7AD",
                "Print|Ctrl+P|E749", "Previous page|Left|E72B"),
            R("OneNote", "onenote.exe", "ONENOTE.EXE",
                "New page|Ctrl+N|E7C3", "To-do box|Ctrl+1|E762", "Highlight|Ctrl+Alt+H|E7E6", "Search|Ctrl+E|E721", "Bullets|Ctrl+OemPeriod|E8FD", "Bold|Ctrl+B|E8DD", "Undo|Ctrl+Z|E7A7"),

            R("VS Code and Cursor", "code.exe;cursor.exe", "VisualStudioCode;Cursor.exe;Anysphere.Cursor",
                "Command palette|Ctrl+Shift+P|E756", "Find a file|Ctrl+P|E7C3", "Search all files|Ctrl+Shift+F|E721", "Terminal|Ctrl+Oem3|>_", "Comment line|Ctrl+OemQuestion|//",
                "Format file|Alt+Shift+F|E943", "Go to definition|F12|E8AD", "Run|F5|E768", "Save|Ctrl+S|E74E"),
            R("Android Studio", "studio64.exe", "studio64.exe",
                "Run|Shift+F10|E768", "Debug|Shift+F9|EBE8", "Stop|Ctrl+F2|E71A", "Find anywhere|LeftShift LeftShift|E721", "Format file|Ctrl+Alt+L|E943", "Rename|Shift+F6|E8AC",
                "Comment line|Ctrl+OemQuestion|//", "Undo|Ctrl+Z|E7A7"),
            R("Terminal", "windowsterminal.exe", "Microsoft.WindowsTerminal",
                "New tab|Ctrl+Shift+T|E710", "Split pane|Alt+Shift+D|E90C", "Copy|Ctrl+Shift+C|E8C8", "Paste|Ctrl+Shift+V|E77F", "Find|Ctrl+Shift+F|E721", "Command palette|Ctrl+Shift+P|E756",
                "Close pane|Ctrl+Shift+W|E711"),

            R("Discord", "discord.exe", "Discord",
                "Mute|Ctrl+Shift+M|E720", "Deafen|Ctrl+Shift+D|E7F6", "Quick switch|Ctrl+K|E8AB", "Search|Ctrl+F|E721", "Emoji|Ctrl+E|E76E", "Mark as read|Escape|E73E"),
            R("Teams", "ms-teams.exe", "MSTeams_",
                "Mute|Ctrl+Shift+M|E720", "Camera|Ctrl+Shift+O|E714", "Raise hand|Ctrl+Shift+K|E8E1", "Search|Ctrl+E|E721", "New chat|Ctrl+N|E8BD"),
            R("Slack", "slack.exe", "slack",
                "Jump to|Ctrl+K|E8AB", "New message|Ctrl+N|E70F", "Unreads|Ctrl+Shift+A|E8BF", "Threads|Ctrl+Shift+T|E8BD", "Huddle|Ctrl+Shift+H|E7F6", "Mute in huddle|Ctrl+Shift+Space|E720"),
            R("Zoom", "zoom.exe", "zoom.us;Zoom.exe",
                "Mute|Alt+A|E720", "Camera|Alt+V|E714", "Raise hand|Alt+Y|E8E1", "Chat|Alt+H|E8BD", "Participants|Alt+U|E716", "Full screen|Alt+F|E740"),

            R("VLC", "vlc.exe", "vlc.exe",
                "Play / Pause|Space|E768", "Skip forward|Alt+Right|E72A", "Full screen|F|E740", "Faster|OemCloseBrackets|x+", "Slower|OemOpenBrackets|x-", "Subtitles|V|E7F0", "Mute|M|E74F", "Skip back|Alt+Left|E72B"),
            R("Spotify", "spotify.exe", "Spotify",
                "Play / Pause|@playpause|E768", "Next|@next|E893", "Search|Ctrl+K|E721", "Like|Alt+Shift+B|EB51", "Shuffle|Ctrl+S|E8B1", "Repeat|Ctrl+R|E8EE", "Previous|@previous|E892"),
            R("Photos", "photos.exe;onedrive.app.exe", "Microsoft.Windows.Photos;Microsoft.OneDrive.Photos",
                "Next|Right|E72A", "Rotate|Ctrl+R|E7AD", "Edit|Ctrl+E|E70F", "Zoom in|Ctrl+OemPlus|E8A3", "Zoom out|Ctrl+OemMinus|E71F", "Copy|Ctrl+C|E8C8", "Print|Ctrl+P|E749", "Previous|Left|E72B"),
            R("Paint", "mspaint.exe", "Microsoft.Paint_",
                "Copy|Ctrl+C|E8C8", "Resize|Ctrl+W|E740", "Zoom in|Ctrl+PageUp|E8A3", "Zoom out|Ctrl+PageDown|E71F", "Select all|Ctrl+A|E8B3", "Save|Ctrl+S|E74E", "Redo|Ctrl+Y|E7A6", "Undo|Ctrl+Z|E7A7"),
            R("Notepad", "notepad.exe", "Microsoft.WindowsNotepad",
                "New tab|Ctrl+N|E710", "Find|Ctrl+F|E721", "Replace|Ctrl+H|E8AB", "Date and time|F5|E823", "Zoom in|Ctrl+OemPlus|E8A3", "Save|Ctrl+S|E74E", "Undo|Ctrl+Z|E7A7"),

            R("Photoshop", "photoshop.exe", "Photoshop",
                "Move|V|V", "Brush|B|B", "Transform|Ctrl+T|E7A8", "New layer|Ctrl+Shift+N|E710", "Duplicate layer|Ctrl+J|E8C8", "Deselect|Ctrl+D|E8E6", "Fit on screen|Ctrl+0|E9A6", "Save|Ctrl+S|E74E", "Undo|Ctrl+Z|E7A7"),
            R("Illustrator", "illustrator.exe", "Illustrator",
                "Selection|V|V", "Pen|P|P", "Type|T|T", "Group|Ctrl+G|E8B3", "Ungroup|Ctrl+Shift+G|E8E6", "Outlines|Ctrl+Y|E737", "Fit artboard|Ctrl+0|E9A6", "Save|Ctrl+S|E74E", "Undo|Ctrl+Z|E7A7"),
            R("Premiere Pro", "adobe premiere pro.exe;adobe premiere.exe", "Premiere",
                "Play / Pause|Space|E768", "Cut here|Ctrl+K|E8C6", "Trim start to here|Q|[", "Trim end to here|W|]", "Ripple delete|Shift+Delete|E74D", "Video transition|Ctrl+D|E8AB",
                "Selection|V|V", "Mark in|I|I", "Mark out|O|O", "Export|Ctrl+M|E898", "Undo|Ctrl+Z|E7A7"),
            R("After Effects", "afterfx.exe", "After Effects;AfterFX",
                "Preview|Space|E768", "Split layer|Ctrl+Shift+D|E8C6", "Trim start to here|Alt+OemOpenBrackets|[", "Trim end to here|Alt+OemCloseBrackets|]", "Easy ease|F9|F9", "Show keyframes|U|U",
                "Pre-compose|Ctrl+Shift+C|E81E", "New solid|Ctrl+Y|E71A", "Adjustment layer|Ctrl+Alt+Y|E9E9", "Fit in view|Shift+OemQuestion|E9A6", "Undo|Ctrl+Z|E7A7"),
            R("Filmora", "wondershare filmora.exe;wondershare filmora launcher.exe;wondershare filmora x.exe;filmora.exe", "Filmora",
                "Play / Pause|Space|E768", "Split|Ctrl+B|E8C6", "Trim start to here|Alt+OemOpenBrackets|[", "Trim end to here|Alt+OemCloseBrackets|]", "Ripple delete|Shift+Delete|E74D", "Add marker|M|E840",
                "Crop and zoom|Alt+C|E7A8", "Speed|Ctrl+R|x2", "Fit timeline|Shift+Z|E9A6", "Export|Ctrl+E|E898", "Undo|Ctrl+Z|E7A7"),
            R("Figma", "figma.exe", "figma",
                "Frame|F|F", "Text|T|T", "Rectangle|R|R", "Pen|P|P", "Auto layout|Shift+A|E8A1", "Component|Ctrl+Alt+K|E81E", "Group|Ctrl+G|E8B3", "Zoom to fit|Shift+1|E9A6", "Undo|Ctrl+Z|E7A7"),
            R("Blender", "blender.exe", "blender",
                "Move|G|G", "Rotate|R|R", "Scale|S|S", "Extrude|E|E", "Loop cut|Ctrl+R|LC", "Duplicate|Shift+D|E8C8", "Edit mode|Tab|E70F", "Save|Ctrl+S|E74E", "Undo|Ctrl+Z|E7A7"),
        };
        static readonly ReadyRing other = R("", "", "", "Copy|Ctrl+C|E8C8", "Paste|Ctrl+V|E77F", "Save|Ctrl+S|E74E", "Undo|Ctrl+Z|E7A7");

        public static ReadyRing For(string exe) { return All.FirstOrDefault(delegate(ReadyRing r) { return AppRing.Matches(r.Exes, exe); }); }

        /// The icon to show for it: the first installed app it is for, or null when none is.
        public string InstalledAs(IEnumerable<KeyValuePair<string, string>> apps)
        {
            foreach (string m in marks)
                foreach (KeyValuePair<string, string> a in apps)
                    if (a.Value.IndexOf(m, StringComparison.OrdinalIgnoreCase) >= 0) return a.Value;
            return null;
        }

        /// A new ring for an app: the ready-made one, or a few keys nearly every app understands.
        public static AppRing Make(string name, string exe)
        {
            ReadyRing r = For(exe);
            AppRing made = new AppRing { Name = r == null ? name : r.Name, App = r == null ? exe : r.Exes };
            foreach (string line in (r ?? other).slices)
            {
                string[] p = line.Split('|');
                string target = p[1][0] == '>' ? Shortcut.TextPrefix + p[1].Substring(1).Replace('/', '\n') : p[1][0] == '@' ? Shortcut.ActionPrefix + p[1].Substring(1) : Shortcut.KeysPrefix + p[1];
                bool code = p[2].Length == 4 && p[2].All(Uri.IsHexDigit);
                made.Items.Add(new Shortcut(p[0], target) { Icon = (code ? Shortcut.GlyphIcon : Shortcut.LetterIcon) + p[2] });
            }
            made.Items.Add(new Shortcut("My ring", Shortcut.MainTarget));
            return made;
        }
    }
}

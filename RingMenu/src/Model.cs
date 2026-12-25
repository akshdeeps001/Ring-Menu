using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows.Input;

namespace RingMenu
{
    enum Kind { Open, Web, App, Action, Ring, Multi, Keys, Text, Recent, Windows, Main, Window,
        Clipboard, Clip, Layouts, Layout, Setups, Setup, Selection, Select, Music, Timers, Timer }

    /// One slice. Target says what it does: a path, a web address, or a prefix such as "keys:" or "ring:".
    [DataContract]
    class Shortcut
    {
        public const string AppPrefix = @"shell:AppsFolder\", ActionPrefix = "action:", KeysPrefix = "keys:", TextPrefix = "text:", WindowPrefix = "window:";
        public const string RingTarget = "ring:", MultiTarget = "multi:", RecentTarget = "recent:", WindowsTarget = "windows:", MainTarget = "main:";
        // Rings that fill themselves, and what a slice in them does.
        public const string ClipboardTarget = "clipboard:", ClipPrefix = "clip:", LayoutsTarget = "layouts:", LayoutPrefix = "layout:", SetupsTarget = "setups:", SetupPrefix = "setup:",
            SelectionTarget = "selection:", SelectPrefix = "select:", MusicTarget = "music:", TimersTarget = "timers:", TimerPrefix = "timer:";
        public const string GlyphIcon = "glyph:", LetterIcon = "letters:";

        [DataMember(Name = "name", Order = 0)] public string Name = "";
        [DataMember(Name = "target", Order = 1)] public string Target = "";
        [DataMember(Name = "args", Order = 2, EmitDefaultValue = false)] public string Args;
        [DataMember(Name = "icon", Order = 3, EmitDefaultValue = false)] public string Icon;      // own picture: "img:<path>", "glyph:E710", "letters:PL" or anything with a shell icon
        [DataMember(Name = "color", Order = 4, EmitDefaultValue = false)] public string Color;
        [DataMember(Name = "items", Order = 5, EmitDefaultValue = false)] public List<Shortcut> Items;   // for "ring:" and "multi:"

        public string Preview;                              // the start of a copied text, drawn on its slice
        public System.Windows.Media.ImageSource Picture;    // or a copied picture

        public Shortcut() { }
        public Shortcut(string name, string target) { Name = name; Target = target; if (HasItems) Items = new List<Shortcut>(); }

        bool Is(string prefix) { return Target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase); }
        public Kind Kind
        {
            get
            {
                if (Is(AppPrefix)) return Kind.App;
                if (Is(ActionPrefix)) return Kind.Action;
                if (Is(KeysPrefix)) return Kind.Keys;
                if (Is(TextPrefix)) return Kind.Text;
                if (Is(WindowPrefix)) return Kind.Window;
                if (Target == RingTarget) return Kind.Ring;
                if (Target == MultiTarget) return Kind.Multi;
                if (Target == RecentTarget) return Kind.Recent;
                if (Target == WindowsTarget) return Kind.Windows;
                if (Target == MainTarget) return Kind.Main;
                if (Target == ClipboardTarget) return Kind.Clipboard;
                if (Target == LayoutsTarget) return Kind.Layouts;
                if (Target == SetupsTarget) return Kind.Setups;
                if (Target == SelectionTarget) return Kind.Selection;
                if (Target == MusicTarget) return Kind.Music;
                if (Target == TimersTarget) return Kind.Timers;
                if (Is(ClipPrefix)) return Kind.Clip;
                if (Is(LayoutPrefix)) return Kind.Layout;
                if (Is(SetupPrefix)) return Kind.Setup;
                if (Is(SelectPrefix)) return Kind.Select;
                if (Is(TimerPrefix)) return Kind.Timer;
                return Web(Target) != null ? Kind.Web : Kind.Open;
            }
        }
        public bool HasItems { get { return Kind == Kind.Ring || Kind == Kind.Multi; } }
        /// Choosing it shows another ring instead of doing something.
        public bool OpensRing { get { Kind k = Kind; return k == Kind.Ring || k == Kind.Main || FillsItself; } }
        public bool FillsItself { get { Kind k = Kind; return k == Kind.Recent || k == Kind.Windows || k == Kind.Clipboard || k == Kind.Layouts || k == Kind.Setups || k == Kind.Selection || k == Kind.Music || k == Kind.Timers; } }
        /// It acts on the window that was in front before the ring opened.
        public bool NeedsWindow { get { Kind k = Kind; return k == Kind.Keys || k == Kind.Text || k == Kind.Select; } }
        public string Payload { get { return Target.Substring(Target.IndexOf(':') + 1); } }
        public SystemAction Action { get { return Kind == Kind.Action ? SystemAction.Find(Payload) : null; } }

        /// What to draw when there is no picture. Null means "use the target's own icon".
        public string Glyph
        {
            get
            {
                if (HasIcon(GlyphIcon))
                {
                    int code;
                    if (int.TryParse(Icon.Substring(GlyphIcon.Length), System.Globalization.NumberStyles.HexNumber, null, out code) && code > 32 && code < 0xD800 || code >= 0xE000 && code <= 0xFFFF) return ((char)code).ToString();
                }
                switch (Kind)
                {
                    case Kind.Action: return Action == null ? "\uE9CE" : Action.Glyph;
                    case Kind.Ring: return "\uEA3A";
                    case Kind.Multi: return "\uE8A9";
                    case Kind.Keys: return "\uE765";
                    case Kind.Text: return "\uE8D2";
                    case Kind.Recent: return "\uE81C";
                    case Kind.Windows: return "\uE7C4";
                    case Kind.Main: return "\uE80F";
                    case Kind.Clipboard: return "\uE77F";
                    case Kind.Clip: return Payload == Clips.Clear ? "\uE74D" : string.IsNullOrEmpty(Icon) ? "\uE8A5" : null;
                    case Kind.Layouts: case Kind.Layout: return "\uE737";
                    case Kind.Setups: return "\uE8F1";
                    case Kind.Setup: return Payload == Layouts.Save ? "\uE74E" : "\uE737";
                    case Kind.Selection: return "\uE8B3";
                    case Kind.Select: return "\uE8D2";
                    case Kind.Music: return "\uE8D6";
                    case Kind.Timers: case Kind.Timer: return Payload.StartsWith(Timers.Stop) ? "\uE71A" : "\uE916";
                    default: return null;
                }
            }
        }
        bool HasIcon(string prefix) { return Icon != null && Icon.StartsWith(prefix, StringComparison.OrdinalIgnoreCase); }
        /// Up to three letters shown instead of a picture, such as AutoCAD's "PL".
        public string Letters { get { return !HasIcon(LetterIcon) ? Kind == Kind.Timer && string.IsNullOrEmpty(Icon) && Payload.Length < 4 ? Payload : null : Icon.Length > LetterIcon.Length + 3 ? Icon.Substring(LetterIcon.Length, 3) : Icon.Substring(LetterIcon.Length); } }
        public string IconKey { get { return !string.IsNullOrEmpty(Icon) && !HasIcon(GlyphIcon) && !HasIcon(LetterIcon) ? Icon : Glyph == null ? Target : null; } }

        public static Uri Web(string target)
        {
            Uri u;
            return Uri.TryCreate(target, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https") && u.Host != "" ? u : null;
        }

        /// What it does in a few words, for the list shown before a shared ring is added.
        public string Does
        {
            get
            {
                switch (Kind)
                {
                    case Kind.Web: return "Opens " + Target;
                    case Kind.Open: return "Opens " + Target;
                    case Kind.App: return "Opens an app";
                    case Kind.Action: return "Windows action";
                    case Kind.Keys: try { return "Presses " + Combo.Describe(Payload); } catch (InvalidOperationException) { return "Presses keys"; }
                    case Kind.Text: return "Types \u201C" + Payload.Replace("\n", " \u23CE ") + "\u201D";
                    case Kind.Ring: return "Opens another ring";
                    case Kind.Multi: return "Opens several at once";
                    case Kind.Main: return "Opens your main ring";
                    case Kind.Layout: return "Moves the window";
                    case Kind.Select: return "Uses the selected text";
                    case Kind.Timer: return "Starts a timer";
                    default: return "Fills itself";
                }
            }
        }

        /// Throws if it can't be done; the caller reports it. window is the one that was in front before the ring opened.
        public void Launch(IntPtr window)
        {
            switch (Kind)
            {
                case Kind.Action:
                    if (Action == null) throw new InvalidOperationException("Unknown action.");
                    Action.Run();
                    return;
                case Kind.Keys: Combo.SendAll(Payload); return;
                case Kind.Text: Native.TypeText(Payload); return;
                case Kind.Window: Native.ShowWindowInFront(new IntPtr(long.Parse(Payload))); return;
                case Kind.Multi: LaunchAll(); return;
                case Kind.Clip: Clips.Use(Payload, window); return;
                case Kind.Layout: Layouts.Snap(Payload, window); return;
                case Kind.Setup: Layouts.Use(Payload); return;
                case Kind.Timer: Timers.Use(Payload); return;
                case Kind.Select:
                    TextTool tool = TextTool.Find(Payload);
                    if (tool == null) throw new InvalidOperationException("Unknown tool.");
                    tool.Run(window);
                    return;
            }
            string target = Environment.ExpandEnvironmentVariables((Target ?? "").Trim().Trim('"'));
            if (target == "") throw new InvalidOperationException("This shortcut doesn't point to anything yet.");
            bool app = Kind == Kind.App;
            ProcessStartInfo psi = app
                ? new ProcessStartInfo("explorer.exe", "\"" + target + "\"")
                : new ProcessStartInfo(target, Args ?? "");
            psi.UseShellExecute = true;
            if (!app && File.Exists(target)) psi.WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(target));
            using (Process.Start(psi)) { }
        }

        void LaunchAll()
        {
            if (Items == null || Items.Count == 0) throw new InvalidOperationException("There's nothing in it yet.");
            List<string> failed = new List<string>();
            foreach (Shortcut s in Items)
            {
                Kind k = s.Kind;
                if (k != Kind.Open && k != Kind.Web && k != Kind.App && k != Kind.Action) continue;
                try { s.Launch(IntPtr.Zero); } catch (Exception) { failed.Add(s.Name); }
            }
            if (failed.Count > 0) throw new InvalidOperationException("These didn't open: " + string.Join(", ", failed.ToArray()) + ".");
        }

        /// Builds a shortcut from a dropped or browsed path, or from an address.
        public static Shortcut From(string target)
        {
            Uri web = Web(target);
            if (web != null)
            {
                string host = web.Host.StartsWith("www.") ? web.Host.Substring(4) : web.Host;
                string first = host.Split('.')[0];
                return new Shortcut(char.ToUpper(first[0]) + first.Substring(1), target);
            }
            string trimmed = target.TrimEnd('\\');
            string name = Directory.Exists(target) ? Path.GetFileName(trimmed) : Path.GetFileNameWithoutExtension(target);
            if (string.IsNullOrEmpty(name)) name = trimmed;   // drive roots
            return new Shortcut(ProgramName(target) ?? name, target);
        }

        public static string ProgramName(string exe)
        {
            if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(exe)) return null;
            string d = FileVersionInfo.GetVersionInfo(exe).FileDescription;
            return string.IsNullOrWhiteSpace(d) ? null : d.Trim();
        }

        /// Reads "youtube.com" or a full URL typed by hand; null when it isn't an address.
        public static string ParseAddress(string text)
        {
            text = (text ?? "").Trim();
            if (text == "" || text.Any(char.IsWhiteSpace)) return null;
            if (Web(text) != null) return text;
            if (text.Contains("://") || text.Contains("\\")) return null;
            string host = text.Split('/', '?', '#')[0];
            int dot = host.LastIndexOf('.');
            if (dot <= 0 || host.Length - dot - 1 < 2) return null;
            string ending = host.Substring(dot + 1).ToLowerInvariant();
            if (!ending.All(char.IsLetter)) return null;
            if (new[] { "exe", "bat", "cmd", "lnk", "msc", "cpl", "ps", "vbs", "txt" }.Contains(ending)) return null;   // "notepad.exe" is a program, not a site
            return Web("https://" + text) != null ? "https://" + text : null;
        }

        /// Makes hand-edited or older files safe to use.
        public static List<Shortcut> Clean(List<Shortcut> list, int depth)
        {
            if (list == null || depth > 8) return new List<Shortcut>();
            list.RemoveAll(delegate(Shortcut s) { return s == null; });
            if (list.Count > Config.MaxItems) list.RemoveRange(Config.MaxItems, list.Count - Config.MaxItems);
            foreach (Shortcut s in list)
            {
                s.Name = s.Name ?? "";
                s.Target = s.Target ?? "";
                s.Items = s.HasItems ? Clean(s.Items, depth + 1) : null;
            }
            return list;
        }
    }

    /// A key press such as Ctrl + Shift + T.
    class Combo
    {
        public ModifierKeys Mods;
        public Key Key;
        public Combo(ModifierKeys mods, Key key) { Mods = mods; Key = key; }

        /// The form kept in the file, e.g. "Ctrl+Shift+T".
        public string Save()
        {
            return (Has(ModifierKeys.Windows) ? "Win+" : "") + (Has(ModifierKeys.Control) ? "Ctrl+" : "") + (Has(ModifierKeys.Alt) ? "Alt+" : "") + (Has(ModifierKeys.Shift) ? "Shift+" : "") + Key;
        }
        public static Combo Parse(string text)
        {
            ModifierKeys m = ModifierKeys.None;
            string[] parts = (text ?? "").Split('+');
            for (int i = 0; i < parts.Length - 1; i++)
                switch (parts[i].Trim().ToLowerInvariant())
                {
                    case "win": m |= ModifierKeys.Windows; break;
                    case "ctrl": m |= ModifierKeys.Control; break;
                    case "alt": m |= ModifierKeys.Alt; break;
                    case "shift": m |= ModifierKeys.Shift; break;
                }
            Key k;
            string last = parts[parts.Length - 1].Trim();
            if (last.Length == 1 && char.IsDigit(last[0])) last = "D" + last;
            if (!Enum.TryParse(last, true, out k) || k == Key.None) throw new InvalidOperationException("No keys are set yet.");
            return new Combo(m, k);
        }
        /// Several presses in a row are kept with spaces between them: "Shift+Space Ctrl+Shift+OemPlus".
        static List<Combo> ParseAll(string text)
        {
            string[] parts = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 0 ? new List<Combo> { Parse("") } : parts.Select(Parse).ToList();
        }
        public static string Describe(string text) { return string.Join(", then ", ParseAll(text).Select(delegate(Combo c) { return c.ToString(); }).ToArray()); }
        public static void SendAll(string text)
        {
            List<Combo> all = ParseAll(text);
            for (int i = 0; i < all.Count; i++)
            {
                if (i > 0) System.Threading.Thread.Sleep(60);   // apps need a moment between two presses
                all[i].Send();
            }
        }
        bool Has(ModifierKeys m) { return (Mods & m) != 0; }

        public override string ToString()
        {
            string k = Key.ToString();
            if (k.Length == 2 && k[0] == 'D' && char.IsDigit(k[1])) k = k.Substring(1);
            switch (Key)
            {
                case Key.Oem3: k = "`"; break;
                case Key.OemComma: k = ","; break;
                case Key.OemPeriod: k = "."; break;
                case Key.OemPlus: k = "="; break;
                case Key.OemMinus: k = "-"; break;
                case Key.OemQuestion: k = "/"; break;
                case Key.OemOpenBrackets: k = "["; break;
                case Key.OemCloseBrackets: k = "]"; break;
                case Key.LeftShift: k = "Shift"; break;
                case Key.Back: k = "Backspace"; break;
                case Key.Return: k = "Enter"; break;
                case Key.Escape: k = "Esc"; break;
                case Key.PageDown: k = "Page Down"; break;
                case Key.PageUp: k = "Page Up"; break;
            }
            return (Has(ModifierKeys.Windows) ? "Win + " : "") + (Has(ModifierKeys.Control) ? "Ctrl + " : "") + (Has(ModifierKeys.Alt) ? "Alt + " : "") + (Has(ModifierKeys.Shift) ? "Shift + " : "") + k;
        }

        public void Send()
        {
            List<int> vks = new List<int>();
            if (Has(ModifierKeys.Windows)) vks.Add(0x5B);
            if (Has(ModifierKeys.Control)) vks.Add(0x11);
            if (Has(ModifierKeys.Alt)) vks.Add(0x12);
            if (Has(ModifierKeys.Shift)) vks.Add(0x10);
            vks.Add(KeyInterop.VirtualKeyFromKey(Key));
            Native.SendCombo(vks.ToArray());
        }

        public static bool IsModifier(Key k)
        {
            return k == Key.LeftAlt || k == Key.RightAlt || k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftShift || k == Key.RightShift || k == Key.LWin || k == Key.RWin;
        }
    }

    class SystemAction
    {
        public string Id, Name, Glyph;
        public Action Run;
        SystemAction(string id, string name, string glyph, Action run) { Id = id; Name = name; Glyph = glyph; Run = run; }

        [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);
        const byte Win = 0x5B;

        public static readonly SystemAction[] All =
        {
            new SystemAction("screenshot", "Screenshot", "\uE722", delegate { Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true }); }),
            new SystemAction("playpause", "Play / Pause", "\uE768", delegate { Native.Press(0xB3); }),
            new SystemAction("next", "Next track", "\uE893", delegate { Native.Press(0xB0); }),
            new SystemAction("previous", "Previous track", "\uE892", delegate { Native.Press(0xB1); }),
            new SystemAction("mute", "Mute", "\uE74F", delegate { Native.Press(0xAD); }),
            new SystemAction("desktop", "Show desktop", "\uE7F4", delegate { Native.Press(Win, 0x44); }),
            new SystemAction("taskview", "Task view", "\uE7C4", delegate { Native.Press(Win, 0x09); }),
            new SystemAction("clipboard", "Windows clipboard", "\uE77F", delegate { Native.Press(Win, 0x56); }),
            new SystemAction("emoji", "Emoji picker", "\uE76E", delegate { Native.Press(Win, 0xBE); }),
            new SystemAction("dictate", "Voice typing", "\uE720", delegate { Native.Press(Win, 0x48); }),
            new SystemAction("lock", "Lock PC", "\uE72E", delegate { Native.LockWorkStation(); }),
            new SystemAction("sleep", "Sleep", "\uE708", delegate { SetSuspendState(false, false, false); }),
        };
        public static SystemAction Find(string id)
        {
            return All.FirstOrDefault(delegate(SystemAction a) { return a.Id.Equals(id, StringComparison.OrdinalIgnoreCase); });
        }
    }

    /// A ring that replaces the main one while a given app is in front.
    [DataContract]
    class AppRing
    {
        [DataMember(Name = "name", Order = 0)] public string Name = "";
        [DataMember(Name = "app", Order = 1)] public string App = "";       // "acad.exe", or several: "chrome.exe;brave.exe"
        [DataMember(Name = "shortcuts", Order = 2)] public List<Shortcut> Items = new List<Shortcut>();

        /// The name of one program, whatever its case, in a list such as "chrome.exe;brave.exe".
        public static bool Matches(string list, string exe) { return (list ?? "").Split(';').Any(delegate(string x) { return x.Trim().Equals(exe, StringComparison.OrdinalIgnoreCase); }); }
        public bool IsFor(string exe) { return Matches(App, exe); }
    }

    [DataContract]
    class Config
    {
        public const int MaxItems = 12;
        public static readonly string[] Themes = { "auto", "dark", "light" }, Sizes = { "small", "medium", "large" };

        [DataMember(Name = "hotkeyModifiers", Order = 0)] public int Mods = (int)ModifierKeys.Alt;
        [DataMember(Name = "hotkeyKey", Order = 1)] public int Vk = 0x51; // Q
        [DataMember(Name = "mouse", Order = 2)] public string Mouse = MouseTrigger.Middle;
        [DataMember(Name = "theme", Order = 3)] public string Theme = "auto";
        [DataMember(Name = "size", Order = 4)] public string Size = "medium";
        [DataMember(Name = "accent", Order = 5, EmitDefaultValue = false)] public string Accent;    // null follows Windows
        [DataMember(Name = "shortcuts", Order = 6)] public List<Shortcut> Items = new List<Shortcut>();
        [DataMember(Name = "appRings", Order = 7)] public List<AppRing> AppRings = new List<AppRing>();
        [DataMember(Name = "updates", Order = 8)] public string Updates = Updater.Auto;
        [DataMember(Name = "skipUpdate", Order = 9, EmitDefaultValue = false)] public string SkipUpdate;    // a version that wouldn't start on this PC
        [DataMember(Name = "clipboardHistory", Order = 10)] public bool Clipboard = true;      // only used once a ring shows it
        [DataMember(Name = "searchWith", Order = 11)] public string SearchWith = TextTool.Engines[0, 0];
        [DataMember(Name = "translateTo", Order = 12)] public string TranslateTo = "en";
        [DataMember(Name = "setups", Order = 13)] public List<Setup> Setups = new List<Setup>();
        [DataMember(Name = "syncFolder", Order = 14, EmitDefaultValue = false)] public string SyncFolder;
        [DataMember(Name = "synced", Order = 15, EmitDefaultValue = false)] public string Synced;           // Sync.Mark of the rings when this PC and the folder last agreed

        // The reader skips field initialisers, so files from before a setting existed get its default here.
        [OnDeserializing] void Defaults(StreamingContext c) { Clipboard = true; }

        // Normally the user's own folder, so a downloaded exe never drops files beside itself.
        // A shortcuts.json already next to the exe makes that folder portable: everything stays in it.
        public static readonly string Folder = PickFolder();
        public static readonly string FilePath = Path.Combine(Folder, "shortcuts.json");
        static string PickFolder()
        {
            string here = AppDomain.CurrentDomain.BaseDirectory;
            if (File.Exists(Path.Combine(here, "shortcuts.json")) && CanWrite(here)) return here;
            string mine = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RingMenu");
            Directory.CreateDirectory(mine);
            return mine;
        }
        public static bool CanWrite(string folder)
        {
            try
            {
                string probe = Path.Combine(folder, ".write-test-" + Process.GetCurrentProcess().Id);
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch (Exception) { return false; }
        }
        public string HotkeyText { get { return Describe((ModifierKeys)Mods, Vk); } }
        public static string Describe(ModifierKeys m, int vk) { return new Combo(m, KeyInterop.KeyFromVirtualKey(vk)).ToString(); }
        public string MouseText
        {
            get
            {
                switch (Mouse)
                {
                    case MouseTrigger.Middle: return "Hold the middle mouse button";
                    case MouseTrigger.Back: return "Press the mouse's back button";
                    case MouseTrigger.Forward: return "Press the mouse's forward button";
                    case MouseTrigger.CtrlRight: return "Ctrl + right-click";
                    default: return null;
                }
            }
        }
        public double SizeFactor { get { return Size == "small" ? 0.82 : Size == "large" ? 1.25 : 1; } }

        /// The ring to show over a window: the one made for its app, or the main one.
        public List<Shortcut> RingFor(IntPtr window)
        {
            if (AppRings.Count > 0 && window != IntPtr.Zero)
            {
                AppInfo a = Native.AppOf(window);
                if (a != null && !Native.IsDesktop(window, a))
                    foreach (AppRing r in AppRings)
                        if (r.IsFor(a.Id)) return r.Items;
            }
            return Items;
        }

        public static Config Load(out bool firstRun, out string problem)
        {
            firstRun = !File.Exists(FilePath);
            problem = null;
            if (firstRun) return Default();
            try
            {
                using (FileStream s = File.OpenRead(FilePath)) return Read(s);
            }
            catch (Exception)
            {
                // Never overwrite a file we couldn't read: set it aside first.
                string aside = Path.Combine(Folder, "shortcuts.unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json");
                try { File.Move(FilePath, aside); firstRun = true; }   // start over from the defaults
                catch { problem = "shortcuts.json couldn't be read."; return Default(); }
                problem = "shortcuts.json couldn't be read. A copy was kept as " + Path.GetFileName(aside) + ".";
                return Default();
            }
        }

        /// Reads a file's contents and makes them safe to use, whichever version wrote them.
        public static Config Read(Stream s)
        {
            Config c = (Config)new DataContractJsonSerializer(typeof(Config)).ReadObject(s);
            if (c.Vk <= 0 || c.Vk > 254 || (c.Mods == 0 && (c.Vk < 0x70 || c.Vk > 0x87))) { c.Mods = (int)ModifierKeys.Alt; c.Vk = 0x51; }
            // Files from earlier versions don't have all of these.
            if (!MouseTrigger.Modes.Contains(c.Mouse)) c.Mouse = MouseTrigger.Middle;
            if (!Themes.Contains(c.Theme)) c.Theme = "auto";
            if (!Sizes.Contains(c.Size)) c.Size = "medium";
            if (!Updater.Modes.Contains(c.Updates)) c.Updates = Updater.Auto;
            if (!Enumerable.Range(0, TextTool.Engines.GetLength(0)).Any(delegate(int i) { return TextTool.Engines[i, 0] == c.SearchWith; })) c.SearchWith = TextTool.Engines[0, 0];
            if (!Enumerable.Range(0, TextTool.Languages.GetLength(0)).Any(delegate(int i) { return TextTool.Languages[i, 0] == c.TranslateTo; })) c.TranslateTo = "en";
            c.Items = Shortcut.Clean(c.Items, 0);
            c.AppRings = c.AppRings ?? new List<AppRing>();
            c.AppRings.RemoveAll(delegate(AppRing r) { return r == null || string.IsNullOrEmpty(r.App); });
            foreach (AppRing r in c.AppRings) { r.Name = r.Name ?? r.App; r.Items = Shortcut.Clean(r.Items, 0); }
            c.Setups = c.Setups ?? new List<Setup>();
            c.Setups.RemoveAll(delegate(Setup x) { return x == null || string.IsNullOrEmpty(x.Id) || x.Windows == null; });
            foreach (Setup x in c.Setups) { x.Name = x.Name ?? "Setup"; x.Windows.RemoveAll(delegate(Place p) { return p == null || p.App == null; }); }
            return c;
        }
        public void Write(Stream s)
        {
            using (System.Xml.XmlDictionaryWriter w = JsonReaderWriterFactory.CreateJsonWriter(s, new UTF8Encoding(false), false, true, "  "))
                new DataContractJsonSerializer(typeof(Config)).WriteObject(w, this);
        }

        /// Takes over another set of rings and how they look. everything also brings the ways to open the ring.
        public void Adopt(Config o, bool everything)
        {
            Items = o.Items; AppRings = o.AppRings; Setups = o.Setups;
            Theme = o.Theme; Size = o.Size; Accent = o.Accent; SearchWith = o.SearchWith; TranslateTo = o.TranslateTo;
            if (everything) { Mods = o.Mods; Vk = o.Vk; Mouse = o.Mouse; Clipboard = o.Clipboard; }
        }

        public IEnumerable<Shortcut> AllShortcuts() { return All(Items).Concat(AppRings.SelectMany(delegate(AppRing r) { return All(r.Items); })); }
        public static IEnumerable<Shortcut> All(IEnumerable<Shortcut> list)
        {
            foreach (Shortcut s in list)
            {
                yield return s;
                if (s.Items != null) foreach (Shortcut x in All(s.Items)) yield return x;
            }
        }
        /// Is there a slice of this kind anywhere?
        public bool Uses(Kind k) { return AllShortcuts().Any(delegate(Shortcut s) { return s.Kind == k; }); }

        public void Save()
        {
            string tmp = FilePath + ".tmp";
            using (FileStream s = File.Create(tmp)) Write(s);
            for (int attempt = 1; ; attempt++)   // antivirus or a backup may hold the file for a moment
            {
                try
                {
                    if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
                    return;
                }
                catch (IOException) { if (attempt == 6) throw; System.Threading.Thread.Sleep(50); }
            }
        }

        static Config Default()
        {
            Config c = new Config();
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            c.Items.Add(new Shortcut("File Explorer", Path.Combine(win, "explorer.exe")));
            c.Items.Add(new Shortcut("Downloads", "shell:Downloads"));
            c.AddIfInstalled("Calculator", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", null);
            c.AddIfInstalled("Settings", "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel", null);
            c.Items.Add(new Shortcut("Open windows", Shortcut.WindowsTarget));
            c.Items.Add(new Shortcut("Recent files", Shortcut.RecentTarget));
            c.Items.Add(new Shortcut("Screenshot", "action:screenshot"));
            c.Items.Add(new Shortcut("Clipboard history", Shortcut.ClipboardTarget));
            c.Items.Add(new Shortcut("Music", Shortcut.MusicTarget));
            // Two places stay free, for the user's own.
            Shortcut tools = new Shortcut("Tools", Shortcut.RingTarget) { Icon = "glyph:E90F" };
            tools.Items.Add(new Shortcut("Window layouts", Shortcut.LayoutsTarget));
            tools.Items.Add(new Shortcut("Selected text", Shortcut.SelectionTarget));
            tools.Items.Add(new Shortcut("Timer", Shortcut.TimersTarget));
            tools.Items.Add(new Shortcut("Notepad", Path.Combine(win, "notepad.exe")));
            c.Items.Add(tools);
            string here = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            for (int i = 0; i < TextTool.Languages.GetLength(0); i++) if (TextTool.Languages[i, 0].Split('-')[0] == here) c.TranslateTo = TextTool.Languages[i, 0];
            return c;
        }
        void AddIfInstalled(string name, string appId, string fallback)
        {
            if (Native.ShellIcon(Shortcut.AppPrefix + appId, 16) != null) Items.Add(new Shortcut(name, Shortcut.AppPrefix + appId));
            else if (fallback != null) Items.Add(new Shortcut(name, fallback));
        }
    }

    /// Rings that fill themselves each time they are opened.
    static class Live
    {
        /// The slices of a ring that fills itself, and what to say when there are none.
        public static List<Shortcut> For(Kind k, Config c, out string none)
        {
            none = "Nothing here yet";
            switch (k)
            {
                case Kind.Windows: none = "No open windows"; return Windows();
                case Kind.Recent: none = "No recent files"; return Recent();
                case Kind.Clipboard: none = c.Clipboard ? "Nothing copied yet" : "Turned off in Settings"; return Clips.Ring();
                case Kind.Layouts: return Layouts.Ring();
                case Kind.Setups: return Layouts.Setups();
                case Kind.Selection: return TextTool.All.Select(delegate(TextTool t) { return t.Slice(); }).ToList();
                case Kind.Music: return Music.Ring();
                case Kind.Timers: return Timers.Ring();
                default: return new List<Shortcut>();
            }
        }

        /// Tools that don't need a slice of their own to be found by typing.
        public static IEnumerable<Shortcut> Tools()
        {
            return Layouts.Spots.Select(delegate(Layouts.Spot s) { return s.Slice(); })
                .Concat(App.Now.Config.Setups.Select(delegate(Setup s) { return s.Slice(); }))
                .Concat(TextTool.All.Select(delegate(TextTool t) { return t.Slice(); }))
                .Concat(new[] { 5, 10, 15, 25, 45, 60 }.Select(Timers.Slice))
                .Concat(SystemAction.All.Select(delegate(SystemAction a) { return new Shortcut(a.Name, Shortcut.ActionPrefix + a.Id); }));
        }

        /// Shortcuts whose name fits what was typed, from every ring; the one in front comes first.
        public static List<Shortcut> Find(string typed, List<Shortcut> front, Config c)
        {
            // Keys and text from another app's ring would land in the wrong app.
            IEnumerable<Shortcut> others = c.AppRings.Where(delegate(AppRing r) { return r.Items != front; }).SelectMany(delegate(AppRing r) { return Config.All(r.Items); }).Where(delegate(Shortcut s) { return !s.NeedsWindow; });
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            typed = typed.Trim();
            return Config.All(front).Concat(Config.All(c.Items)).Concat(others).Concat(Tools())
                .Where(delegate(Shortcut s) { return s.Kind != Kind.Main && Fit(s.Name, typed) < 9 && seen.Add(s.Target + "\n" + (s.HasItems ? s.Name : "")); })
                .OrderBy(delegate(Shortcut s) { return Fit(s.Name, typed); }).Take(Config.MaxItems).ToList();
        }
        static int Fit(string name, string typed)
        {
            if (name.StartsWith(typed, StringComparison.CurrentCultureIgnoreCase)) return 0;
            int at = name.IndexOf(typed, StringComparison.CurrentCultureIgnoreCase);
            if (at < 0) return 9;
            return name.IndexOf(" " + typed, StringComparison.CurrentCultureIgnoreCase) >= 0 ? 1 : 2;
        }

        public static List<Shortcut> Windows()
        {
            List<Shortcut> r = new List<Shortcut>();
            foreach (KeyValuePair<IntPtr, string> w in Native.OpenWindows())
            {
                AppInfo a = Native.AppOf(w.Key);
                r.Add(new Shortcut(w.Value, Shortcut.WindowPrefix + w.Key.ToInt64()) { Icon = a == null ? null : a.IconKey });
                if (r.Count == Config.MaxItems) break;
            }
            return r;
        }

        public static List<Shortcut> Recent()
        {
            List<Shortcut> r = new List<Shortcut>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                IEnumerable<FileInfo> links = new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Recent)).GetFiles("*.lnk")
                    .OrderByDescending(delegate(FileInfo f) { return f.LastWriteTimeUtc; }).Take(60);
                foreach (FileInfo f in links)
                {
                    string path = shell.CreateShortcut(f.FullName).TargetPath;
                    // Network paths are skipped: checking one that is offline would freeze the ring.
                    if (string.IsNullOrEmpty(path) || path.StartsWith(@"\\") || !File.Exists(path) || !seen.Add(path)) continue;
                    r.Add(new Shortcut(Path.GetFileName(path), path) { Icon = Icons.Thumbnail + path });
                    if (r.Count == 10) break;
                }
            }
            catch (Exception) { }   // an empty ring says so itself
            return r;
        }
    }
}

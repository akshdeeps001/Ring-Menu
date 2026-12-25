using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Threading;
using Microsoft.Win32;

namespace RingMenu
{
    /// A ring on its way to someone else. The same check runs before it leaves and when it arrives:
    /// it can hold keys, text, sites, apps and Windows actions, but never someone's own files, a program with arguments, or a path that makes this PC reach out.
    [DataContract]
    class SharedRing
    {
        [DataMember(Name = "ringMenu", Order = 0)] public int Format = 1;
        [DataMember(Name = "name", Order = 1)] public string Name;
        [DataMember(Name = "app", Order = 2, EmitDefaultValue = false)] public string App;       // for an app ring
        [DataMember(Name = "shortcuts", Order = 3)] public List<Shortcut> Items;
        public int LeftOut;

        public const string Extension = ".ringmenu", Scheme = "ringmenu:", Page = Updater.Site + "add/#";
        const int MaxBytes = 256 * 1024, MaxLink = 1900;       // browsers don't hand longer addresses to an app

        public static SharedRing Pack(string name, string app, List<Shortcut> items)
        {
            SharedRing r = new SharedRing { Name = Line(name, 60), App = app };
            r.Items = r.Safe(items, 0);
            return r;
        }

        static string Line(string s, int max)
        {
            s = new string((s ?? "").Where(delegate(char c) { return !char.IsControl(c); }).ToArray()).Trim();
            return s.Length > max ? s.Substring(0, max) : s;
        }

        List<Shortcut> Safe(List<Shortcut> list, int depth)
        {
            List<Shortcut> r = new List<Shortcut>();
            foreach (Shortcut s in (list ?? new List<Shortcut>()).Take(Config.MaxItems))
            {
                Shortcut c = s == null || depth > 4 ? null : Safe(s, depth);
                if (c == null) LeftOut++; else r.Add(c);
            }
            return r;
        }
        Shortcut Safe(Shortcut s, int depth)
        {
            Shortcut c = new Shortcut { Name = Line(s.Name, 60), Target = s.Target ?? "", Color = Theme.Parse(s.Color) == null ? null : Line(s.Color, 9) };
            if (s.Icon != null && (Regex.IsMatch(s.Icon, "^glyph:[0-9A-Fa-f]{4}$") || Regex.IsMatch(s.Icon, @"^letters:[^\p{C}]{1,3}$"))) c.Icon = s.Icon;
            switch (c.Kind)
            {
                case Kind.Ring: case Kind.Multi: c.Items = Safe(s.Items, depth + 1); return c;
                case Kind.Main: case Kind.Recent: case Kind.Windows: case Kind.Clipboard: case Kind.Layouts: case Kind.Setups: case Kind.Selection: case Kind.Music: case Kind.Timers: return c;
                case Kind.Action: return c.Action == null ? null : c;
                case Kind.Layout: return Layouts.Find(c.Payload) == null ? null : c;
                case Kind.Select: return TextTool.Find(c.Payload) == null ? null : c;
                case Kind.Timer: return Regex.IsMatch(c.Payload, "^[0-9]{1,4}$") ? c : null;
                case Kind.Keys: try { Combo.Describe(c.Payload); return c.Target.Length <= 300 ? c : null; } catch (InvalidOperationException) { return null; }
                case Kind.Text: return c.Payload.Length <= 4000 && c.Payload != "" ? c : null;
                case Kind.Web: Uri u = Shortcut.Web(c.Target); return u.UserInfo == "" && c.Target.Length <= 1000 ? c : null;
                case Kind.App: return Regex.IsMatch(c.Target, @"^shell:AppsFolder\\[^""\p{C}]{1,300}$", RegexOptions.IgnoreCase) && c.Target.IndexOf(@"\Users\", StringComparison.OrdinalIgnoreCase) < 0 && !c.Target.Contains(@"\\") ? c : null;
                case Kind.Open: c.Target = Everywhere(c.Target); return c.Target == null || !string.IsNullOrEmpty(s.Args) ? null : c;
                default: return null;       // a saved setup or a copied item means nothing elsewhere
            }
        }

        /// A program or folder every PC has, written so that it works on any of them. Null for anything else.
        static string Everywhere(string target)
        {
            if (Regex.IsMatch(target, @"^(shell:[A-Za-z0-9 ]+|ms-settings:[A-Za-z0-9\-]*)$")) return target;
            string full;
            try { full = Path.GetFullPath(Environment.ExpandEnvironmentVariables(target)); } catch (Exception) { return null; }     // also takes out any ".."
            if (!full.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
            foreach (string name in new[] { "ProgramFiles(x86)", "ProgramFiles", "windir" })
            {
                string root = Environment.GetEnvironmentVariable(name);
                if (!string.IsNullOrEmpty(root) && full.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) return "%" + name + "%" + full.Substring(root.Length);
            }
            return null;
        }

        // ---- As a file and as a link ----

        public byte[] Save()
        {
            using (MemoryStream m = new MemoryStream()) { new DataContractJsonSerializer(typeof(SharedRing)).WriteObject(m, this); return m.ToArray(); }
        }
        /// Everything is in the link itself, after the #, which browsers don't send to the site. Null when the ring is too big for one.
        public string Link()
        {
            string code = Code();
            return code.Length > MaxLink ? null : Page + code;
        }
        string Code()
        {
            using (MemoryStream m = new MemoryStream())
            {
                using (DeflateStream d = new DeflateStream(m, CompressionLevel.Optimal)) { byte[] b = Save(); d.Write(b, 0, b.Length); }
                return Convert.ToBase64String(m.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            }
        }
        public static bool IsLink(string text) { return text != null && (text.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase) || text.StartsWith(Page, StringComparison.OrdinalIgnoreCase)); }

        /// Reads a link or the contents of a file. Throws with a message for the user when it isn't a ring.
        public static SharedRing Read(string text)
        {
            SharedRing r;
            try
            {
                text = text.Trim().TrimStart('\uFEFF');
                byte[] json = Encoding.UTF8.GetBytes(text);
                if (IsLink(text)) json = Unpack(text.Substring(text.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase) ? Scheme.Length : Page.Length).Trim('/'));
                if (json.Length > MaxBytes) throw new InvalidDataException();
                using (MemoryStream m = new MemoryStream(json)) r = (SharedRing)new DataContractJsonSerializer(typeof(SharedRing)).ReadObject(m);
                if (r.Format < 1 || r.Items == null) throw new InvalidDataException();
            }
            catch (Exception) { throw new InvalidDataException("This isn't a ring, or part of it is missing. Ask for the link or file again."); }
            if (r.Format > 1) throw new InvalidDataException("This ring was made with a newer version. Update Ring Menu, then try again.");
            SharedRing safe = Pack(r.Name, null, r.Items);
            if (!string.IsNullOrEmpty(r.App) && Regex.IsMatch(r.App, @"^[^\\/:*?""<>|\p{C}]{1,300}$")) safe.App = r.App;
            if (safe.Name == "") safe.Name = "Shared ring";
            if (safe.Items.Count == 0) throw new InvalidDataException("There's nothing in this ring that works on another PC.");
            return safe;
        }
        static byte[] Unpack(string code)
        {
            code = code.Replace('-', '+').Replace('_', '/');
            using (DeflateStream d = new DeflateStream(new MemoryStream(Convert.FromBase64String(code.PadRight((code.Length + 3) / 4 * 4, '='))), CompressionMode.Decompress))
            using (MemoryStream m = new MemoryStream())
            {
                byte[] buf = new byte[4096]; int n;
                while ((n = d.Read(buf, 0, buf.Length)) > 0) { m.Write(buf, 0, n); if (m.Length > MaxBytes) throw new InvalidDataException(); }
                return m.ToArray();
            }
        }

        /// What each slice will do, in words, so nothing arrives unseen.
        public List<KeyValuePair<Shortcut, string>> Describe()
        {
            List<KeyValuePair<Shortcut, string>> r = new List<KeyValuePair<Shortcut, string>>();
            Describe(Items, "", r);
            return r;
        }
        static void Describe(List<Shortcut> items, string inside, List<KeyValuePair<Shortcut, string>> r)
        {
            foreach (Shortcut s in items)
            {
                r.Add(new KeyValuePair<Shortcut, string>(s, inside + s.Does));
                if (s.Items != null) Describe(s.Items, inside + (s.Name == "" ? "Ring" : s.Name) + "  \u203A  ", r);
            }
        }

        // ---- Opening one with a click ----

        /// Lets Windows open ring links and files with this copy. Only for this user, so no admin rights are needed.
        public static void Register()
        {
            string exe = Assembly.GetExecutingAssembly().Location, open = "\"" + exe + "\" \"%1\"";
            try
            {
                Set(@"Software\Classes\ringmenu", "", "URL:Ring Menu");
                Set(@"Software\Classes\ringmenu", "URL Protocol", "");
                Set(@"Software\Classes\ringmenu\shell\open\command", "", open);
                Set(@"Software\Classes\" + Extension, "", "RingMenu.Ring");
                Set(@"Software\Classes\RingMenu.Ring", "", "Ring Menu ring");
                Set(@"Software\Classes\RingMenu.Ring\DefaultIcon", "", "\"" + exe + "\",0");
                Set(@"Software\Classes\RingMenu.Ring\shell\open\command", "", open);
            }
            catch (Exception) { }       // locked-down PCs: pasting the link in the editor still works
        }
        static void Set(string key, string name, string value)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(key)) if (value != k.GetValue(name) as string) k.SetValue(name, value);
        }

        // A second copy started by Windows leaves what it was asked to open here, for the one that is running.
        static string Inbox { get { return Path.Combine(Config.Folder, "incoming.tmp"); } }
        public static string FromArguments(string[] args)
        {
            if (args.Length == 0) return null;
            if (IsLink(args[0])) return args[0];
            try { return args[0].EndsWith(Extension, StringComparison.OrdinalIgnoreCase) && new FileInfo(args[0]).Length <= MaxBytes ? File.ReadAllText(args[0]) : null; } catch (Exception) { return null; }
        }
        public static void Leave(string text) { try { File.WriteAllText(Inbox, text); } catch (Exception) { } }
        public static string Collect()
        {
            try { if (!File.Exists(Inbox)) return null; string t = File.ReadAllText(Inbox); File.Delete(Inbox); return t; } catch (Exception) { return null; }
        }
    }

    /// Everything in one file: the rings, the settings and the pictures you chose.
    static class Backup
    {
        const string Rings = "rings.json", Pictures = "icons/";
        public static string Icons { get { return Path.Combine(Config.Folder, "icons"); } }

        public static byte[] Pack(Config c)
        {
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Shortcut s in c.AllShortcuts()) if (s.Icon != null && s.Icon.StartsWith(RingMenu.Icons.Picture)) used.Add(s.Icon.Substring(RingMenu.Icons.Picture.Length));
            using (MemoryStream m = new MemoryStream())
            {
                using (ZipArchive z = new ZipArchive(m, ZipArchiveMode.Create, true))
                {
                    using (Stream s = z.CreateEntry(Rings).Open()) c.Write(s);
                    foreach (string name in used)
                    {
                        string file = Path.Combine(Icons, name);
                        if (Path.GetFileName(name) != name || !File.Exists(file)) continue;
                        byte[] b = File.ReadAllBytes(file);
                        using (Stream s = z.CreateEntry(Pictures + name).Open()) s.Write(b, 0, b.Length);
                    }
                }
                return m.ToArray();
            }
        }
        /// Reads the rings and settings, and puts pictures this PC doesn't have yet in place.
        public static Config Unpack(byte[] zip)
        {
            Config c = null;
            using (ZipArchive z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
                foreach (ZipArchiveEntry e in z.Entries)
                {
                    if (e.Length > 16 * 1024 * 1024) continue;
                    if (e.FullName == Rings) { using (Stream s = e.Open()) using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); m.Position = 0; c = Config.Read(m); } }
                    else if (e.FullName.StartsWith(Pictures) && Regex.IsMatch(e.Name, @"^my-[0-9a-f]+\.(png|jpe?g|bmp|gif|ico)$", RegexOptions.IgnoreCase))
                    {
                        string file = Path.Combine(Icons, e.Name);
                        if (File.Exists(file)) continue;
                        Directory.CreateDirectory(Icons);
                        using (Stream s = e.Open()) using (FileStream f = File.Create(file)) s.CopyTo(f);
                    }
                }
            if (c == null) throw new InvalidDataException("It isn't a Ring Menu backup.");
            return c;
        }
        /// Keeps the rings there are now before they are replaced. Returns the file.
        public static string SetAside(Config c, string why)
        {
            string file = Path.Combine(Config.Folder, "Rings " + why + " " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".zip");
            File.WriteAllBytes(file, Pack(c));
            return file;
        }
    }

    /// Keeps the rings the same on several PCs through a folder that something else syncs, such as OneDrive. There is no server.
    class Sync
    {
        public const string FileName = "Ring Menu sync.zip";
        readonly App app;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        bool busy;
        DateTime looked;                 // the file's time when its contents were last read
        string there;                    // and what they were

        public string Status = "";
        public event Action Changed;

        public Sync(App app) { this.app = app; timer.Tick += delegate { Look(); }; timer.Start(); }
        public static string PathIn(string folder) { return Path.Combine(folder, FileName); }

        /// Tells two sets of rings apart, whatever else is in the settings.
        public static string Mark(Config c)
        {
            Config only = new Config();
            only.Adopt(c, false);
            using (MemoryStream m = new MemoryStream())
            using (SHA256 h = SHA256.Create()) { only.Write(m); return Convert.ToBase64String(h.ComputeHash(m.ToArray())); }
        }
        void Say(string text) { if (Status == text) return; Status = text; if (Changed != null) Changed(); }

        public void Use(string folder)
        {
            app.Config.SyncFolder = folder; app.Config.Synced = null; looked = DateTime.MinValue; there = null;
            Status = "";
            app.Save();
            if (Changed != null) Changed();
            Look();
        }

        public void Look()
        {
            string folder = app.Config.SyncFolder;
            if (folder == null || busy) return;
            busy = true;
            string file = PathIn(folder), mine = Mark(app.Config), seen = app.Config.Synced, known = there;
            DateTime last = looked;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Config theirs = null; string problem = null, mark = known; DateTime at = DateTime.MinValue;
                try
                {
                    if (!Directory.Exists(folder)) throw new DirectoryNotFoundException();
                    if (File.Exists(file))
                    {
                        at = File.GetLastWriteTimeUtc(file);
                        if (at != last || known == null || known != seen) { theirs = Backup.Unpack(File.ReadAllBytes(file)); mark = Mark(theirs); }
                    }
                    else mark = null;
                }
                catch (Exception) { problem = "The sync folder can't be read right now. Your rings are safe on this PC."; }
                app.Dispatcher.BeginInvoke((Action)delegate { busy = false; Settle(folder, file, mine, theirs, mark, at, problem); });
            });
        }

        void Settle(string folder, string file, string mine, Config theirs, string mark, DateTime at, string problem)
        {
            if (folder != app.Config.SyncFolder) return;
            if (problem != null) { Say(problem); return; }
            looked = at; there = mark;
            if (Mark(app.Config) != mine) return;       // changed while we looked: next time
            string seen = app.Config.Synced;
            if (mark == mine) { Done(mine); return; }
            bool send = mark == null || mark == seen, both = !send && mine != seen && seen != null;
            if (both) send = File.GetLastWriteTimeUtc(Config.FilePath) > at;
            if (!send && !app.Free) { there = null; return; }     // never change rings under someone's hands
            if (both)
            {
                // Changed on both PCs. The later one stays, the other is kept in a file.
                string kept = Backup.SetAside(send ? theirs : app.Config, "replaced by sync");
                app.Notify("Your rings were changed on two PCs. The newer ones stay; the others are in " + Path.GetFileName(kept) + ".", delegate { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + kept + "\""); });
            }
            if (send)
            {
                try
                {
                    string tmp = file + ".tmp";
                    File.WriteAllBytes(tmp, Backup.Pack(app.Config));
                    if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
                    looked = File.GetLastWriteTimeUtc(file); there = mine;
                    Done(mine);
                }
                catch (Exception) { Say("The sync folder can't be written to right now. Your rings are safe on this PC."); }
                return;
            }
            app.Replace(theirs, false);
            Done(mark);
        }
        void Done(string mark)
        {
            if (app.Config.Synced != mark) { app.Config.Synced = mark; app.Save(); }
            Say("Up to date.");
        }
    }
}

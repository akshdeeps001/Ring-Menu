using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WF = System.Windows.Forms;

namespace RingMenu
{
    /// Work that waits for other apps runs away from the UI, so the ring never freezes. What goes wrong is told like any other failure.
    static class Jobs
    {
        static readonly BlockingCollection<Action> clipboard = new BlockingCollection<Action>();
        static Jobs()
        {
            Thread t = new Thread(delegate() { foreach (Action a in clipboard.GetConsumingEnumerable()) a(); });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);    // the clipboard needs this
            t.Start();
        }
        static Action Guarded(string name, Action work)
        {
            return delegate { try { work(); } catch (Exception ex) { Tell(delegate { App.Now.Failed(name, ex); }); } };
        }
        public static void Run(string name, Action work) { Action a = Guarded(name, work); ThreadPool.QueueUserWorkItem(delegate { a(); }); }
        /// One after another on one thread, so reading, copying and pasting never get in each other's way.
        public static void OnClipboard(string name, Action work) { clipboard.Add(Guarded(name, work)); }
        /// Back to the UI.
        public static void Tell(Action a) { App.Now.Dispatcher.BeginInvoke(a); }
    }

    /// One thing that was copied: text, files or a picture.
    class Clip
    {
        public int Id;
        public string Text, Html, Rtf;
        public string[] Files;
        public byte[] Picture, DropEffect;       // DropEffect: whether files were cut or copied
        public ImageSource Thumb;
        public int Width, Height;

        const string Hidden = "ExcludeClipboardContentFromMonitorProcessing", History = "CanIncludeInClipboardHistory", Ignore = "Clipboard Viewer Ignore", Effect = "Preferred DropEffect";
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
        [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();

        /// The number the clipboard had after we last wrote to it, so our own writes aren't taken for a copy.
        public static uint Own;

        public bool Empty { get { return string.IsNullOrEmpty(Text) && Files == null && Picture == null; } }

        static T Try<T>(Func<T> read)
        {
            for (int i = 1; ; i++)
                try { return read(); }
                catch (ExternalException) { if (i == 8) throw; Thread.Sleep(40); }     // another app is using it
        }

        /// Password managers mark what they copy with one of these.
        public static bool IsPrivate(WF.IDataObject d)
        {
            if (IsClipboardFormatAvailable(RegisterClipboardFormat(Hidden)) || IsClipboardFormatAvailable(RegisterClipboardFormat(Ignore))) return true;
            byte[] may = Bytes(d, History);
            return may != null && may.Length > 0 && may.All(delegate(byte b) { return b == 0; });
        }
        static byte[] Bytes(WF.IDataObject d, string format)
        {
            if (!d.GetDataPresent(format)) return null;
            MemoryStream m = d.GetData(format) as MemoryStream;
            return m == null ? null : m.ToArray();
        }

        /// What is on the clipboard now. Null when it is private and that matters, or when there is nothing we can keep.
        public static Clip Read(bool skipPrivate)
        {
            return Try(delegate
            {
                WF.IDataObject d = WF.Clipboard.GetDataObject();
                if (d == null || (skipPrivate && IsPrivate(d))) return null;
                Clip c = new Clip();
                if (d.GetDataPresent(WF.DataFormats.FileDrop)) { c.Files = d.GetData(WF.DataFormats.FileDrop) as string[]; c.DropEffect = Bytes(d, Effect); }
                else if (d.GetDataPresent(WF.DataFormats.UnicodeText))
                {
                    c.Text = d.GetData(WF.DataFormats.UnicodeText) as string;
                    c.Html = d.GetDataPresent(WF.DataFormats.Html) ? d.GetData(WF.DataFormats.Html) as string : null;
                    c.Rtf = d.GetDataPresent(WF.DataFormats.Rtf) ? d.GetData(WF.DataFormats.Rtf) as string : null;
                }
                else if (d.GetDataPresent(WF.DataFormats.Bitmap))
                    using (Bitmap b = d.GetData(WF.DataFormats.Bitmap) as Bitmap)
                        if (b != null)
                            using (MemoryStream m = new MemoryStream())
                            {
                                b.Save(m, System.Drawing.Imaging.ImageFormat.Png);
                                c.Picture = m.ToArray(); c.Width = b.Width; c.Height = b.Height;
                            }
                return c.Empty ? null : c;
            });
        }

        /// Puts it on the clipboard. hidden keeps passing content out of clipboard histories, ours and Windows'.
        public void Write(bool hidden)
        {
            WF.DataObject d = new WF.DataObject();
            Bitmap b = null;
            try
            {
                if (Files != null)
                {
                    d.SetData(WF.DataFormats.FileDrop, true, Files);
                    if (DropEffect != null) d.SetData(Effect, new MemoryStream(DropEffect));
                }
                else if (Picture != null) { b = new Bitmap(new MemoryStream(Picture)); d.SetData(WF.DataFormats.Bitmap, true, b); }
                else
                {
                    d.SetData(WF.DataFormats.UnicodeText, true, Text);
                    if (Html != null) d.SetData(WF.DataFormats.Html, Html);
                    if (Rtf != null) d.SetData(WF.DataFormats.Rtf, Rtf);
                }
                if (hidden) { d.SetData(Hidden, new MemoryStream(new byte[4])); d.SetData(History, new MemoryStream(new byte[4])); }
                WF.Clipboard.SetDataObject(d, true, 10, 50);
            }
            finally { if (b != null) b.Dispose(); }
            Own = GetClipboardSequenceNumber();
        }
        public static void Clear() { Try(delegate { WF.Clipboard.Clear(); return 0; }); Own = GetClipboardSequenceNumber(); }

        public bool Same(Clip o)
        {
            if (Files != null) return o.Files != null && Files.SequenceEqual(o.Files);
            if (Picture != null) return o.Picture != null && Picture.SequenceEqual(o.Picture);
            return o.Files == null && o.Picture == null && Text == o.Text;
        }

        public Shortcut Slice()
        {
            Shortcut s = new Shortcut { Target = Shortcut.ClipPrefix + Id };
            if (Files != null)
            {
                s.Name = Files.Length == 1 ? Path.GetFileName(Files[0].TrimEnd('\\')) : Files.Length + " files, " + Path.GetFileName(Files[0].TrimEnd('\\'));
                if (Files.Length == 1 && !Files[0].StartsWith(@"\\")) s.Icon = Files[0];
            }
            else if (Picture != null) { s.Name = "Picture, " + Width + " \u00D7 " + Height; s.Picture = Thumb; }
            else
            {
                string line = string.Join(" ", (Text.Length > 400 ? Text.Substring(0, 400) : Text).Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
                s.Name = line == "" ? "Blank text" : line.Length > 90 ? line.Substring(0, 90) + "\u2026" : line;
                s.Preview = line == "" ? null : line.Length > 40 ? line.Substring(0, 40) : line;
            }
            return s;
        }
    }

    /// The last things copied. They are only ever in memory: nothing is written to disk, and closing Ring Menu forgets them.
    static class Clips
    {
        const int Keep = 11, KeepPictures = 5, MaxText = 500000;
        public const string Clear = "clear";
        static readonly List<Clip> list = new List<Clip>();     // newest first; locked while used
        static bool on;
        static int next;

        [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

        /// Listens only while the user allows it and a ring has a slice that shows the history.
        public static void Follow(Config c, IntPtr window)
        {
            bool want = c.Clipboard && c.Uses(Kind.Clipboard);
            if (want == on) return;
            on = want;
            if (on) { AddClipboardFormatListener(window); Updated(); }
            else { RemoveClipboardFormatListener(window); Forget(); }
        }
        public static void Forget() { lock (list) list.Clear(); }

        /// The clipboard has changed.
        public static void Updated()
        {
            if (!on) return;
            Jobs.OnClipboard("Clipboard history", delegate
            {
                Thread.Sleep(30);       // some apps write it in several steps
                if (Clip.GetClipboardSequenceNumber() == Clip.Own) return;
                Clip c;
                try { c = Clip.Read(true); } catch (Exception) { return; }     // still busy: nobody asked for this, so say nothing
                if (c != null && on) Remember(c);
            });
        }
        static void Remember(Clip c)
        {
            if (c.Text != null && c.Text.Length > MaxText) return;
            c.DropEffect = null;        // a cut is over once it has been pasted
            if (c.Picture != null) c.Thumb = Small(c.Picture);
            c.Id = ++next;
            lock (list)
            {
                list.RemoveAll(delegate(Clip x) { return x.Same(c); });
                list.Insert(0, c);
                foreach (Clip old in list.Where(delegate(Clip x) { return x.Picture != null; }).Skip(KeepPictures).ToList()) list.Remove(old);
                if (list.Count > Keep) list.RemoveRange(Keep, list.Count - Keep);
            }
        }
        static ImageSource Small(byte[] png)
        {
            BitmapImage b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.DecodePixelWidth = 96;
            b.StreamSource = new MemoryStream(png);
            b.EndInit();
            b.Freeze();
            return b;
        }

        public static List<Shortcut> Ring()
        {
            lock (list)
            {
                List<Shortcut> r = list.Select(delegate(Clip c) { return c.Slice(); }).ToList();
                if (r.Count > 0) r.Add(new Shortcut("Clear history", Shortcut.ClipPrefix + Clear));
                return r;
            }
        }
        static Clip Find(string id) { lock (list) return list.FirstOrDefault(delegate(Clip c) { return c.Id.ToString() == id; }); }
        public static void Remove(string id) { lock (list) list.RemoveAll(delegate(Clip c) { return c.Id.ToString() == id; }); }

        /// Pastes an earlier copy, and makes it the current one. Without a window it is only copied.
        public static void Use(string id, IntPtr window)
        {
            if (id == Clear) { Forget(); return; }
            Clip c = Find(id);
            if (c == null) throw new InvalidOperationException("It's no longer in the history.");
            lock (list) { list.Remove(c); list.Insert(0, c); }
            Jobs.OnClipboard("Pasting", delegate
            {
                c.Write(false);
                if (window != IntPtr.Zero) Native.Paste(window);
                else Jobs.Tell(delegate { App.Now.Notify("Copied. Press Ctrl + V where you want it.", null); });
            });
        }
    }

    /// Does something with the text that is selected in the window in front.
    class TextTool
    {
        public string Id, Name, Icon;
        public Func<string, string> Change;      // what replaces the text; null for the two that open a page

        public static readonly TextTool[] All =
        {
            new TextTool { Id = "search", Name = "Search the web", Icon = "glyph:E721" },
            new TextTool { Id = "translate", Name = "Translate", Icon = "glyph:E8C1" },
            new TextTool { Id = "upper", Name = "CAPITALS", Icon = "letters:AB", Change = delegate(string s) { return s.ToUpper(); } },
            new TextTool { Id = "title", Name = "Capitalise Each Word", Icon = "letters:Ab", Change = delegate(string s) { return System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(s.ToLower()); } },
            new TextTool { Id = "lower", Name = "small letters", Icon = "letters:ab", Change = delegate(string s) { return s.ToLower(); } },
        };
        public static TextTool Find(string id) { return All.FirstOrDefault(delegate(TextTool t) { return t.Id.Equals(id, StringComparison.OrdinalIgnoreCase); }); }
        public Shortcut Slice() { return new Shortcut(Name, Shortcut.SelectPrefix + Id) { Icon = Icon }; }

        // Where a search goes: id, name, address.
        public static readonly string[,] Engines = { { "google", "Google", "https://www.google.com/search?q=" }, { "bing", "Bing", "https://www.bing.com/search?q=" }, { "duckduckgo", "DuckDuckGo", "https://duckduckgo.com/?q=" } };
        public static readonly string[,] Languages = { { "en", "English" }, { "hi", "Hindi" }, { "es", "Spanish" }, { "fr", "French" }, { "de", "German" }, { "pt", "Portuguese" },
            { "it", "Italian" }, { "ru", "Russian" }, { "ar", "Arabic" }, { "zh-CN", "Chinese" }, { "ja", "Japanese" }, { "ko", "Korean" } };

        /// The page for a text, and whether all of it fitted: Windows won't open addresses much longer than this.
        public static string Page(string id, string text, Config c, out bool whole)
        {
            const int Longest = 1800;
            string start = Engines[0, 2];
            for (int i = 0; i < Engines.GetLength(0); i++) if (Engines[i, 0] == c.SearchWith) start = Engines[i, 2];
            if (id == "translate") start = "https://translate.google.com/?sl=auto&tl=" + Uri.EscapeDataString(c.TranslateTo) + "&op=translate&text=";
            text = text.Trim();
            whole = true;
            StringBuilder q = new StringBuilder();
            System.Globalization.TextElementEnumerator e = System.Globalization.StringInfo.GetTextElementEnumerator(text.Length > Longest ? text.Substring(0, Longest) : text);
            while (e.MoveNext())
            {
                string next;
                try { next = Uri.EscapeDataString(e.GetTextElement()); } catch (UriFormatException) { continue; }    // half a character
                if (q.Length + next.Length > Longest) { whole = false; break; }
                q.Append(next);
            }
            return start + q;
        }

        public void Run(IntPtr window)
        {
            Config config = App.Now.Config;
            Jobs.OnClipboard(Name, delegate
            {
                // The only way that works in nearly every app: copy the selection, then put back what was on the clipboard.
                Clip before = Clip.Read(false);
                uint number = Clip.GetClipboardSequenceNumber();
                Native.Copy(window);
                for (int i = 0; i < 50 && Clip.GetClipboardSequenceNumber() == number; i++) Thread.Sleep(20);
                if (Clip.GetClipboardSequenceNumber() == number) throw new InvalidOperationException("Select some text first.");
                try
                {
                    Thread.Sleep(30);
                    Clip taken = Clip.Read(false);
                    string text = taken == null ? null : taken.Text;
                    if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("Select some text first.");
                    if (Change != null)
                    {
                        new Clip { Text = Change(text) }.Write(true);
                        Native.Paste(window);
                        Thread.Sleep(700);      // the app reads the clipboard in its own time
                        return;
                    }
                    bool whole;
                    using (Process.Start(new ProcessStartInfo(Page(Id, text, config, out whole)) { UseShellExecute = true })) { }
                    if (!whole) Jobs.Tell(delegate { App.Now.Notify("That's a long text, so only the first part was sent.", null); });
                }
                finally { if (before == null) Clip.Clear(); else before.Write(true); }
            });
        }
    }

    static partial class Native
    {
        // In a terminal Ctrl + C stops the running program and Ctrl + V may type a character. These older keys copy and paste there.
        static bool IsTerminal(IntPtr hwnd)
        {
            StringBuilder s = new StringBuilder(64);
            GetClassName(hwnd, s, 64);
            return new[] { "ConsoleWindowClass", "CASCADIA_HOSTING_WINDOW_CLASS", "mintty", "PuTTY" }.Contains(s.ToString());
        }
        static void MustBeInFront(IntPtr window) { if (GetForegroundWindow() != window) throw new InvalidOperationException("The window you were in is no longer in front."); }
        public static void Copy(IntPtr window) { MustBeInFront(window); SendCombo(new[] { 0x11, IsTerminal(window) ? 0x2D : 0x43 }); }
        public static void Paste(IntPtr window) { MustBeInFront(window); SendCombo(IsTerminal(window) ? new[] { 0x10, 0x2D } : new[] { 0x11, 0x56 }); }
    }
}

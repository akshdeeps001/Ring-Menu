using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows;

namespace RingMenu
{
    /// Where one window of a saved setup goes. The place is in parts of its screen, so it still fits after a change of screen.
    [DataContract]
    class Place
    {
        [DataMember(Name = "app", Order = 0)] public string App;           // as in AppInfo.Id
        [DataMember(Name = "open", Order = 1, EmitDefaultValue = false)] public string Open;     // what to start when it isn't open
        [DataMember(Name = "title", Order = 2, EmitDefaultValue = false)] public string Title;
        [DataMember(Name = "screen", Order = 3)] public int Screen;        // counted from the left
        [DataMember(Name = "x", Order = 4)] public double X;
        [DataMember(Name = "y", Order = 5)] public double Y;
        [DataMember(Name = "width", Order = 6)] public double W;
        [DataMember(Name = "height", Order = 7)] public double H;
        [DataMember(Name = "full", Order = 8, EmitDefaultValue = false)] public bool Full;
        public Rect Area { get { return Full ? new Rect(0, 0, 1, 1) : new Rect(X, Y, Math.Max(0, W), Math.Max(0, H)); } }
    }

    [DataContract]
    class Setup
    {
        [DataMember(Name = "id", Order = 0)] public string Id;
        [DataMember(Name = "name", Order = 1)] public string Name;
        [DataMember(Name = "windows", Order = 2)] public List<Place> Windows = new List<Place>();     // front one first
        public Shortcut Slice() { return new Shortcut(Name, Shortcut.SetupPrefix + Id); }
    }

    /// Moves windows: one to a half or corner, or several back to where they were saved.
    static class Layouts
    {
        public const string Save = "save";
        public const int MaxSetups = Config.MaxItems - 1;

        public class Spot
        {
            public string Id, Name; public Rect Area;
            public Shortcut Slice() { return new Shortcut(Name, Shortcut.LayoutPrefix + Id); }
        }
        static Spot S(string id, string name, double x, double y, double w, double h) { return new Spot { Id = id, Name = name, Area = new Rect(x, y, w, h) }; }
        // The first eight run clockwise from the top, so each lies on the side of the ring it sends the window to.
        public static readonly Spot[] Spots =
        {
            S("full", "Full screen", 0, 0, 1, 1), S("top-right", "Top right", .5, 0, .5, .5), S("right", "Right half", .5, 0, .5, 1), S("bottom-right", "Bottom right", .5, .5, .5, .5),
            S("bottom-left", "Bottom left", 0, .5, .5, .5), S("left", "Left half", 0, 0, .5, 1), S("top-left", "Top left", 0, 0, .5, .5),
            S("top", "Top half", 0, 0, 1, .5), S("bottom", "Bottom half", 0, .5, 1, .5), S("centre", "Centre", .15, .1, .7, .8),
        };
        public static Spot Find(string id) { return Spots.FirstOrDefault(delegate(Spot s) { return s.Id.Equals(id, StringComparison.OrdinalIgnoreCase); }); }
        static Setup FindSetup(string id) { return App.Now.Config.Setups.FirstOrDefault(delegate(Setup s) { return s.Id == id; }); }

        public static List<Shortcut> Ring()
        {
            List<Shortcut> r = Spots.Take(7).Select(delegate(Spot s) { return s.Slice(); }).ToList();
            r.Insert(4, new Shortcut("Setups", Shortcut.SetupsTarget));
            return r;
        }
        public static List<Shortcut> Setups()
        {
            List<Shortcut> r = new List<Shortcut>();
            if (App.Now.Config.Setups.Count < MaxSetups) r.Add(new Shortcut("Save the windows as they are now", Shortcut.SetupPrefix + Save));
            r.AddRange(App.Now.Config.Setups.Select(delegate(Setup s) { return s.Slice(); }));
            return r;
        }

        /// What to draw on a slice: a small screen with these parts filled in.
        public static List<Rect> Picture(Shortcut s)
        {
            Spot spot = s.Kind == Kind.Layout ? Find(s.Payload) : s.Kind == Kind.Layouts ? Find("left") : null;
            if (spot != null) return new List<Rect> { spot.Area };
            Setup setup = s.Kind == Kind.Setup ? FindSetup(s.Payload) : null;
            return setup == null ? null : setup.Windows.Select(delegate(Place p) { return p.Area; }).ToList();
        }

        // ---- One window ----

        public static void Snap(string id, IntPtr window)
        {
            Spot s = Find(id);
            if (s == null) throw new InvalidOperationException("Unknown place.");
            if (window == IntPtr.Zero || !Native.CanMove(window)) throw new InvalidOperationException("There's no window to move. Click the window first, then open the ring.");
            Jobs.Run(s.Name, delegate { Native.Arrange(window, s.Area, s.Id == "full", Native.WorkOf(window)); });
        }

        // ---- Setups ----

        public static void Use(string id)
        {
            if (id == Save) { Jobs.Run("Saving the setup", SaveNow); return; }
            Setup s = FindSetup(id);
            if (s == null) throw new InvalidOperationException("This setup has been removed.");
            Jobs.Run(s.Name, delegate { Restore(s); });
        }

        static void SaveNow()
        {
            List<Native.RECT> screens = Native.WorkAreas();
            Setup s = new Setup { Id = Guid.NewGuid().ToString("N").Substring(0, 8) };
            List<string> names = new List<string>();
            foreach (KeyValuePair<IntPtr, string> w in Native.OpenWindows())
            {
                if (Native.IsMinimised(w.Key) || s.Windows.Count == 12) continue;
                AppInfo a = Native.AppOf(w.Key);
                if (a == null) continue;
                Native.RECT f = Native.FrameOf(w.Key), work = Native.WorkOf(w.Key);
                double wide = work.Right - work.Left, high = work.Bottom - work.Top;
                s.Windows.Add(new Place
                {
                    App = a.Id, Open = a.IconKey, Title = w.Value, Full = Native.IsMaximised(w.Key),
                    Screen = Math.Max(0, screens.FindIndex(delegate(Native.RECT r) { return r.Left == work.Left && r.Top == work.Top; })),
                    X = Math.Round((f.Left - work.Left) / wide, 4), Y = Math.Round((f.Top - work.Top) / high, 4),
                    W = Math.Round((f.Right - f.Left) / wide, 4), H = Math.Round((f.Bottom - f.Top) / high, 4)
                });
                if (!names.Contains(a.Name)) names.Add(a.Name);
            }
            if (s.Windows.Count == 0) throw new InvalidOperationException("No windows are open.");
            s.Name = string.Join(" + ", names.Take(2).ToArray()) + (names.Count > 2 ? " + " + (names.Count - 2) + " more" : "");
            Jobs.Tell(delegate
            {
                App.Now.Config.Setups.Add(s);
                App.Now.Save();
                App.Now.Notify("Saved as \u201C" + s.Name + "\u201D. Click to rename it.", delegate { App.Now.ShowSettings("Setups"); });
            });
        }

        static void Restore(Setup s)
        {
            List<Native.RECT> screens = Native.WorkAreas();
            Dictionary<Place, IntPtr> found = new Dictionary<Place, IntPtr>();
            Match(s, found);
            List<string> failed = new List<string>();
            List<Place> missing = s.Windows.Where(delegate(Place p) { return !found.ContainsKey(p); }).ToList();
            foreach (Place p in missing)
            {
                try { if (p.Open == null) throw new InvalidOperationException(); new Shortcut("", p.Open).Launch(IntPtr.Zero); }
                catch (Exception) { failed.Add(p.App); }
            }
            Arrange(s, found, screens, found.Keys.ToList());
            // The rest are placed as they appear.
            for (DateTime limit = DateTime.UtcNow.AddSeconds(15); missing.Count > failed.Count && found.Count < s.Windows.Count - failed.Count && DateTime.UtcNow < limit; )
            {
                Thread.Sleep(300);
                List<Place> had = found.Keys.ToList();
                Match(s, found);
                List<Place> fresh = found.Keys.Except(had).ToList();
                if (fresh.Count == 0) continue;
                Thread.Sleep(700);      // a new window often moves itself once more
                Arrange(s, found, screens, fresh);
            }
            IntPtr front;
            if (s.Windows.Count > 0 && found.TryGetValue(s.Windows[0], out front)) Native.ShowWindowInFront(front);
            List<string> lost = s.Windows.Where(delegate(Place p) { return !found.ContainsKey(p); }).Select(delegate(Place p) { return p.App.Replace(".exe", ""); }).Distinct().ToList();
            if (lost.Count > 0) throw new InvalidOperationException("These didn't open: " + string.Join(", ", lost.ToArray()) + ".");
        }

        // Windows with the title they had go first, so two windows of one app don't swap places.
        static void Match(Setup s, Dictionary<Place, IntPtr> found)
        {
            List<KeyValuePair<IntPtr, string>> open = Native.OpenWindows().Where(delegate(KeyValuePair<IntPtr, string> w) { return !found.ContainsValue(w.Key); }).ToList();
            Dictionary<IntPtr, string> apps = new Dictionary<IntPtr, string>();
            foreach (KeyValuePair<IntPtr, string> w in open) { AppInfo a = Native.AppOf(w.Key); if (a != null) apps[w.Key] = a.Id; }
            for (int pass = 0; pass < 2; pass++)
                foreach (Place p in s.Windows)
                {
                    if (found.ContainsKey(p)) continue;
                    foreach (KeyValuePair<IntPtr, string> w in open)
                    {
                        string app;
                        if (found.ContainsValue(w.Key) || !apps.TryGetValue(w.Key, out app) || !app.Equals(p.App, StringComparison.OrdinalIgnoreCase) || (pass == 0 && w.Value != p.Title)) continue;
                        found[p] = w.Key;
                        break;
                    }
                }
        }
        static void Arrange(Setup s, Dictionary<Place, IntPtr> found, List<Native.RECT> screens, List<Place> which)
        {
            for (int i = s.Windows.Count - 1; i >= 0; i--)      // back to front
            {
                Place p = s.Windows[i];
                if (!which.Contains(p)) continue;
                try { Native.Arrange(found[p], p.Area, p.Full, screens[Math.Max(0, Math.Min(p.Screen, screens.Count - 1))]); }
                catch (InvalidOperationException) { }     // closed meanwhile, or not ours to move
            }
        }
    }

    static partial class Native
    {
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT value, int size);
        delegate bool MonitorProc(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc p, IntPtr l);

        public static bool IsMinimised(IntPtr hwnd) { return IsIconic(hwnd); }
        public static bool IsMaximised(IntPtr hwnd) { return IsZoomed(hwnd); }
        public static bool CanMove(IntPtr hwnd)
        {
            if (!IsWindow(hwnd) || !IsWindowVisible(hwnd)) return false;
            AppInfo a = AppOf(hwnd);
            return a == null || !IsDesktop(hwnd, a);
        }
        static RECT Work(IntPtr monitor)
        {
            MONITORINFO i = new MONITORINFO { Size = Marshal.SizeOf(typeof(MONITORINFO)) };
            GetMonitorInfo(monitor, ref i);
            return i.Work;
        }
        /// Usable area of the screen a window is on, in real pixels.
        public static RECT WorkOf(IntPtr hwnd) { return Work(MonitorFromWindow(hwnd, 2)); }
        /// The same for every screen, from left to right.
        public static List<RECT> WorkAreas()
        {
            List<RECT> r = new List<RECT>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr dc, IntPtr rect, IntPtr l) { r.Add(Work(m)); return true; }, IntPtr.Zero);
            return r.OrderBy(delegate(RECT x) { return x.Left; }).ThenBy(delegate(RECT x) { return x.Top; }).ToList();
        }
        /// The part of a window you can see. Windows 10 and 11 add invisible edges around it.
        public static RECT FrameOf(IntPtr hwnd)
        {
            RECT r;
            if (DwmGetWindowAttribute(hwnd, 9, out r, 16) != 0) GetWindowRect(hwnd, out r);
            return r;
        }
        /// Puts a window on part of a screen. Can wait for the app, so not for the UI thread.
        public static void Arrange(IntPtr hwnd, Rect part, bool full, RECT work)
        {
            if (!IsWindow(hwnd)) throw new InvalidOperationException("That window has been closed.");
            if (IsIconic(hwnd) || IsZoomed(hwnd)) ShowWindow(hwnd, 9);
            double w = work.Right - work.Left, h = work.Bottom - work.Top;
            int left = work.Left + (int)Math.Round(part.X * w), top = work.Top + (int)Math.Round(part.Y * h),
                right = work.Left + (int)Math.Round((part.X + part.Width) * w), bottom = work.Top + (int)Math.Round((part.Y + part.Height) * h);
            if (full) { right = left + (int)(w * .7); bottom = top + (int)(h * .7); }        // on that screen first, then maximised there
            for (int i = 0; i < 2; i++)     // again: on a screen with other scaling the first move changes the edges
            {
                RECT all, seen = FrameOf(hwnd);
                GetWindowRect(hwnd, out all);
                int l = seen.Left - all.Left, t = seen.Top - all.Top, r = all.Right - seen.Right, b = all.Bottom - seen.Bottom;
                if (!SetWindowPos(hwnd, IntPtr.Zero, left - l, top - t, right - left + l + r, bottom - top + t + b, 0x10))      // on top of the others, without taking focus
                    throw new InvalidOperationException("Windows doesn't let other apps move this window. The app may be running as administrator.");
                if (full) break;
            }
            if (full) ShowWindow(hwnd, 3);
        }
    }
}

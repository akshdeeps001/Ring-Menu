using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace RingMenu
{
    /// Counts down and says when time is up. A timer lasts as long as Ring Menu runs.
    static class Timers
    {
        class Running { public int Id, Minutes; public DateTime Start, End; }

        public const string Stop = "stop-";
        static readonly int[] choices = { 5, 10, 15, 25, 45, 60 };
        static readonly List<Running> running = new List<Running>();
        static readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        static int next;
        public static event Action Changed;

        static Timers() { tick.Tick += delegate { Tick(); }; }

        public static bool Any { get { return running.Count > 0 || Notice.Open; } }
        public static string Minutes(int n) { return n == 60 ? "1 hour" : n == 1 ? "1 minute" : n + " minutes"; }
        public static Shortcut Slice(int n) { return new Shortcut(Minutes(n), Shortcut.TimerPrefix + n); }
        static string Left(Running r)
        {
            TimeSpan t = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling((r.End - DateTime.UtcNow).TotalSeconds)));
            return (t.TotalHours >= 1 ? (int)t.TotalHours + ":" + t.Minutes.ToString("00") : t.Minutes.ToString()) + ":" + t.Seconds.ToString("00");
        }
        /// "4:59 left", for the middle of the ring and the tray. Null when nothing runs.
        public static string Soonest { get { Running r = running.OrderBy(delegate(Running x) { return x.End; }).FirstOrDefault(); return r == null ? null : Left(r) + " left"; } }

        public static List<Shortcut> Ring()
        {
            List<Shortcut> r = choices.Select(Slice).ToList();
            foreach (Running t in running.OrderBy(delegate(Running x) { return x.End; }).Take(4))
                r.Add(new Shortcut("Stop, " + Left(t) + " left", Shortcut.TimerPrefix + Stop + t.Id));
            return r;
        }

        public static void Use(string what)
        {
            int n;
            if (what.StartsWith(Stop)) running.RemoveAll(delegate(Running r) { return Stop + r.Id == what; });
            else if (int.TryParse(what, out n) && n > 0 && n <= 24 * 60) running.Add(new Running { Id = ++next, Minutes = n, Start = DateTime.UtcNow, End = DateTime.UtcNow.AddMinutes(n) });
            else throw new InvalidOperationException("Unknown timer.");
            Tick();
        }

        static void Tick()
        {
            foreach (Running r in running.Where(delegate(Running x) { return x.End <= DateTime.UtcNow; }).ToList())
            {
                running.Remove(r);
                new Notice(Minutes(r.Minutes) + (r.Minutes == 1 || r.Minutes == 60 ? " is up" : " are up"), "Started at " + r.Start.ToLocalTime().ToShortTimeString());
            }
            tick.IsEnabled = running.Count > 0;
            if (Changed != null) Changed();
        }
    }

    /// The reminder. It stays in the corner until it is answered, and never takes the keyboard.
    class Notice
    {
        static readonly List<Window> shown = new List<Window>();
        public static bool Open { get { return shown.Count > 0; } }

        public Notice(string title, string detail)
        {
            Window w;
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Notice.xaml")) w = (Window)XamlReader.Load(s);
            Theme.For(App.Now.Config).Paint(w.Resources);
            ((TextBlock)w.FindName("Title")).Text = title;
            ((TextBlock)w.FindName("Detail")).Text = detail;
            ((Button)w.FindName("Ok")).Click += delegate { w.Close(); };
            ((Button)w.FindName("More")).Click += delegate { w.Close(); Timers.Use("5"); };
            w.SourceInitialized += delegate { Native.StayInBackground(new WindowInteropHelper(w).Handle); };
            w.Loaded += delegate
            {
                Rect area = SystemParameters.WorkArea;
                w.Left = area.Right - w.ActualWidth - 4;
                w.Top = area.Bottom - w.ActualHeight * (1 + shown.IndexOf(w)) - 4;
            };
            w.Closed += delegate { shown.Remove(w); };
            shown.Add(w);
            w.Show();
            Ring();
        }
        static void Ring()
        {
            try
            {
                string sound = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", "Alarm01.wav");
                if (File.Exists(sound)) new System.Media.SoundPlayer(sound).Play(); else System.Media.SystemSounds.Exclamation.Play();
            }
            catch (Exception) { }
        }
    }

    static partial class Native
    {
        /// Clicks still work, but it never becomes the window in front, and Alt+Tab doesn't list it.
        public static void StayInBackground(IntPtr hwnd) { SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | 0x08000080); }
    }
}

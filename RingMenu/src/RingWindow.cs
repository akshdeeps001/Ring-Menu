using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace RingMenu
{
    /// The popup. Tap the hotkey or mouse button and click a slice, or hold it, point, and let go.
    /// A slice that leads to another ring opens it around the pointer; while holding, resting on it is enough.
    class RingWindow : Window
    {
        public const int TapMs = 220;   // released sooner than this, it was a tap: the ring stays open
        const int DwellMs = 350, VolumeMs = 1200;
        const double VolumeStep = 0.04;

        class Level { public IList<Shortcut> Items; public string Title, Empty = "Nothing here yet", Query; public Kind Kind; }

        readonly App app;
        readonly RingView view;
        readonly ScaleTransform grow = new ScaleTransform(1, 1, RingView.Extent / 2, RingView.Extent / 2), fit = new ScaleTransform();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Input);
        readonly Stack<Level> back = new Stack<Level>();
        Level now = new Level();
        List<Shortcut> first = new List<Shortcut>();      // the ring it opened with
        DateTime nextLook;                                // when to look again at what is playing or how much time is left
        bool open, moved;
        Func<bool> held;             // is the key or button that opened the ring still down? null once released
        int minHold;
        DateTime openedAt, hotSince, volumeUntil;
        Native.POINT lastCursor, corner;   // corner: the window's top left, in real pixels
        double pixels = 1;                 // real pixels per ring unit
        IntPtr previous, handle;

        public RingWindow(App app)
        {
            this.app = app;
            view = new RingView(Theme.For(app.Config));
            Title = "Ring Menu";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            UseLayoutRounding = false;
            view.RenderTransform = grow;
            view.LayoutTransform = fit;
            view.HorizontalAlignment = HorizontalAlignment.Left;
            view.VerticalAlignment = VerticalAlignment.Top;
            Content = view;
            timer.Interval = TimeSpan.FromMilliseconds(15);
            timer.Tick += delegate { Track(); };
            Icons.Changed += delegate { if (open) view.InvalidateVisual(); };
            Deactivated += delegate { CloseRing(false); };
            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { if (!app.Quitting) { e.Cancel = true; CloseRing(false); } };
            handle = new WindowInteropHelper(this).EnsureHandle();
            Native.HideFromAltTab(handle);
        }

        public bool IsOpen { get { return open; } }

        public void OpenRing(Func<bool> stillHeld, int minHoldMs)
        {
            if (open) return;
            previous = Native.GetForegroundWindow();
            back.Clear();
            view.Theme = Theme.For(app.Config);
            Native.POINT p;
            Native.GetCursorPos(out p);
            first = app.Config.RingFor(previous);
            Fill(new Level { Items = first });

            open = true; held = stillHeld; minHold = minHoldMs; openedAt = DateTime.UtcNow;
            view.Opacity = 0;
            PlaceAt(p);
            Show();
            PlaceAt(p);              // again: showing it on a screen with other scaling can resize it
            FadeIn();
            Activate();
            Native.TakeFocus(handle);
            app.WheelToRing(true);
            timer.Start();
            if (app.RingOpened != null) app.RingOpened();
        }

        public void CloseRing(bool restoreFocus)
        {
            if (!open) return;
            open = false;
            timer.Stop();
            app.WheelToRing(false);
            Hide();
            if (restoreFocus && previous != IntPtr.Zero) Native.SetForegroundWindow(previous);
        }

        // ---- Size and place ----

        /// Centres the ring on a point, sized for that screen and kept fully inside it.
        void PlaceAt(Native.POINT p)
        {
            double dpi;
            Native.RECT area = Native.ScreenAt(p, out dpi);
            int w = area.Right - area.Left, h = area.Bottom - area.Top;
            double room = Math.Min(w, h) / dpi, reach = view.Outer + RingView.Pop + 6;
            double scale = app.Config.SizeFactor * Math.Max(0.8, Math.Min(1.6, room / 820));
            scale = Math.Min(scale, room / (2 * reach));      // small or split screens
            pixels = scale * dpi;

            int size = (int)Math.Ceiling(RingView.Extent * pixels);
            double keep = reach * pixels;                     // the shadow may run off screen, slices may not
            corner.X = (int)Math.Round(Clamp(p.X, area.Left + keep, area.Right - keep) - size / 2.0);
            corner.Y = (int)Math.Round(Clamp(p.Y, area.Top + keep, area.Bottom - keep) - size / 2.0);
            Native.Place(handle, corner.X, corner.Y, size);
            fit.ScaleX = fit.ScaleY = pixels / VisualTreeHelper.GetDpi(this).DpiScaleX;

            lastCursor = p;
            moved = false;           // nothing is picked until the mouse moves
        }
        static double Clamp(double v, double lo, double hi) { return hi < lo ? (lo + hi) / 2 : Math.Max(lo, Math.Min(hi, v)); }

        void FadeIn()
        {
            view.Opacity = 1;
            if (!SystemParameters.ClientAreaAnimation) { view.BeginAnimation(OpacityProperty, null); return; }
            Duration d = new Duration(TimeSpan.FromMilliseconds(130));
            DoubleAnimation bigger = new DoubleAnimation(0.82, 1, d) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            grow.BeginAnimation(ScaleTransform.ScaleXProperty, bigger);
            grow.BeginAnimation(ScaleTransform.ScaleYProperty, bigger);
            view.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, d));
        }

        // ---- Rings inside rings ----

        void Fill(Level l)
        {
            now = l;
            view.Items = l.Items;
            view.Title = l.Title;
            view.EmptyText = l.Empty;
            view.Query = l.Query;
            view.Song = l.Kind == Kind.Music ? Music.Now : null;
            view.Note = l.Kind == Kind.Timers ? Timers.Soonest : null;
            view.Reset();
            hotSince = DateTime.UtcNow;
            nextLook = DateTime.MinValue;
        }
        /// Shows the same ring again after something in it changed, without moving it.
        void Refill()
        {
            view.Items = now.Items = Live.For(now.Kind, app.Config, out now.Empty);
            view.EmptyText = now.Empty;
            view.Song = now.Kind == Kind.Music ? Music.Now : null;
            view.Note = now.Kind == Kind.Timers ? Timers.Soonest : null;
            if (view.Hot >= now.Items.Count) view.Hot = RingView.None;
            view.InvalidateVisual();
        }

        void Enter(Shortcut s, bool aroundPointer)
        {
            Level l = new Level { Title = s.Name, Kind = s.Kind };
            if (s.FillsItself) l.Items = Live.For(s.Kind, app.Config, out l.Empty);
            else l.Items = s.Kind == Kind.Main ? app.Config.Items : s.Items;
            back.Push(now);
            Fill(l);
            Redraw(aroundPointer);
        }
        void Back()
        {
            if (back.Count == 0) { CloseRing(true); return; }
            Fill(back.Pop());
            Redraw(true);
        }

        // ---- Finding by typing ----

        void Type(string typed)
        {
            if (now.Query == null)
            {
                if (typed.Trim() == "") return;
                back.Push(now);
                now = new Level { Query = "" };
            }
            Find(now.Query + typed);
        }
        void Find(string query)
        {
            if (query == "") { Fill(back.Pop()); Resize(); return; }
            Fill(new Level { Query = query, Items = Live.Find(query, first, app.Config) });
            Resize();
            if (view.Items.Count > 0) view.Hot = 0;
        }
        // Another number of slices needs more or less room; the middle stays where it is unless an edge is in the way.
        void Resize()
        {
            int half = (int)Math.Ceiling(RingView.Extent * pixels) / 2;
            PlaceAt(new Native.POINT { X = corner.X + half, Y = corner.Y + half });
            Native.GetCursorPos(out lastCursor);
        }
        /// Songs move on and time runs while the ring is open.
        void Look(DateTime at)
        {
            if (at < nextLook) return;
            nextLook = at.AddMilliseconds(now.Kind == Kind.Music ? 600 : 250);
            if (now.Kind == Kind.Music) Music.Refresh(delegate { if (open && now.Kind == Kind.Music) Refill(); });
            else if (now.Kind == Kind.Timers && Timers.Soonest != view.Note) Refill();
        }
        void Redraw(bool aroundPointer)
        {
            Native.POINT p;
            Native.GetCursorPos(out p);
            if (aroundPointer) PlaceAt(p); else { lastCursor = p; moved = false; }
            FadeIn();
        }

        // ---- Pointing and choosing ----

        void Track()
        {
            DateTime time = DateTime.UtcNow;
            if (view.Volume >= 0 && time > volumeUntil) view.Volume = -1;
            Look(time);

            Native.POINT p;
            Native.GetCursorPos(out p);
            if (!moved && Math.Abs(p.X - lastCursor.X) + Math.Abs(p.Y - lastCursor.Y) > 5) moved = true;
            if (moved && (p.X != lastCursor.X || p.Y != lastCursor.Y))
            {
                lastCursor = p;
                // While the key or button is held only the direction matters, so a quick flick is enough.
                int hit = view.HitTest(new Point((p.X - corner.X) / pixels, (p.Y - corner.Y) / pixels), held != null);
                if (hit != view.Hot) { view.Hot = hit; hotSince = time; }
            }
            if (held == null) return;
            if (!held())
            {
                held = null;
                if ((time - openedAt).TotalMilliseconds <= minHold) return;
                if (view.Hot >= 0) Choose(view.Hot, true, false);
                // The middle button only ever opens the ring by being held, so letting go of it without a choice puts the ring away.
                // A ring that was opened by resting on a slice stays, to click in, and so does an empty one, which says how to fill it.
                else if (minHold == 0 && back.Count == 0 && view.Items.Count > 0) CloseRing(true);
            }
            else if (view.Hot >= 0 && view.Items[view.Hot].OpensRing && (time - hotSince).TotalMilliseconds > DwellMs) Enter(view.Items[view.Hot], true);
        }

        void Choose(int i, bool withPointer) { Choose(i, withPointer, true); }
        void Choose(int i, bool withPointer, bool mayStay)
        {
            if (i < 0 || i >= view.Items.Count) return;
            Shortcut s = view.Items[i];
            if (s.OpensRing) { Enter(s, withPointer); return; }
            if (mayStay && now.Kind == Kind.Music && !app.Practising)
            {
                // Skipping often takes more than one click, so this ring stays until it is closed.
                app.LaunchNow(s, previous);
                nextLook = DateTime.UtcNow.AddMilliseconds(250);
                return;
            }
            CloseRing(true);
            if (app.RingChose != null) app.RingChose(s);
            if (!app.Practising) app.Launch(s, previous);
        }

        public void Scroll(int delta)
        {
            if (!open) return;
            double v = Native.ChangeVolume(VolumeStep * delta / 120.0);
            if (v < 0) return;
            view.Volume = v;
            volumeUntil = DateTime.UtcNow.AddMilliseconds(VolumeMs);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            int hit = view.HitTest(e.GetPosition(view), false);
            if (hit >= 0) Choose(hit, true);
            else if (hit == RingView.Center)
            {
                if (view.Items.Count == 0 && back.Count == 0) { CloseRing(false); app.ShowEditor(null); }
                else Back();
            }
        }
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
        {
            int hit = view.HitTest(e.GetPosition(view), false);
            Shortcut s = hit >= 0 ? view.Items[hit] : null;
            if (s != null && s.Kind == Kind.Clip) { Clips.Remove(s.Payload); if (now.Kind == Kind.Clipboard) Refill(); return; }
            CloseRing(false);
            app.ShowEditor(s);
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            Key k = e.Key == Key.System ? e.SystemKey : e.Key;
            int n = view.Items.Count, hot = view.Hot;
            bool typing = now.Query != null;
            e.Handled = true;
            if (k == Key.Escape) CloseRing(true);
            else if (k == Key.Back) { if (typing) Find(now.Query.Substring(0, now.Query.Length - LastLetter(now.Query))); else Back(); }
            else if (k == Key.Enter || (k == Key.Space && !typing)) { if (hot >= 0) Choose(hot, false); }
            else if (!typing && (k == Key.OemPlus || k == Key.Add)) Scroll(120);
            else if (!typing && (k == Key.OemMinus || k == Key.Subtract)) Scroll(-120);
            else if (n > 0 && (k == Key.Right || k == Key.Down || (k == Key.Tab && !Shift()))) view.Hot = hot < 0 ? 0 : (hot + 1) % n;
            else if (n > 0 && (k == Key.Left || k == Key.Up || k == Key.Tab)) view.Hot = hot < 0 ? n - 1 : (hot + n - 1) % n;
            else if (!typing && k >= Key.D1 && k <= Key.D9) Choose(k - Key.D1, false);
            else if (!typing && k >= Key.NumPad1 && k <= Key.NumPad9) Choose(k - Key.NumPad1, false);
            // Anything else is text for finding, except the tail of a held hotkey such as Alt + Q.
            else if (e.Key != Key.System && !(e.IsRepeat && !typing)) e.Handled = false;
        }
        static int LastLetter(string s) { int[] starts = System.Globalization.StringInfo.ParseCombiningCharacters(s); return s.Length - starts[starts.Length - 1]; }
        protected override void OnPreviewTextInput(TextCompositionEventArgs e)
        {
            e.Handled = true;
            if (open && e.Text != "" && !char.IsControl(e.Text[0])) Type(e.Text);
        }
        static bool Shift() { return (Keyboard.Modifiers & ModifierKeys.Shift) != 0; }
        protected override void OnPreviewKeyUp(KeyEventArgs e) { e.Handled = true; }  // Alt on its own must not open a menu
    }
}

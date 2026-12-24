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

        class Level { public IList<Shortcut> Items; public string Title; }

        readonly App app;
        readonly RingView view;
        readonly ScaleTransform grow = new ScaleTransform(1, 1, RingView.Extent / 2, RingView.Extent / 2), fit = new ScaleTransform();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Input);
        readonly Stack<Level> back = new Stack<Level>();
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
            Fill(app.Config.RingFor(previous), null);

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

        void Fill(IList<Shortcut> items, string title)
        {
            view.Items = items;
            view.Title = title;
            view.Reset();
            hotSince = DateTime.UtcNow;
        }

        void Enter(Shortcut s, bool aroundPointer)
        {
            IList<Shortcut> items;
            view.EmptyText = "Nothing here yet";
            switch (s.Kind)
            {
                case Kind.Main: items = app.Config.Items; break;
                case Kind.Windows: items = Live.Windows(); view.EmptyText = "No open windows"; break;
                case Kind.Recent: items = Live.Recent(); view.EmptyText = "No recent files"; break;
                default: items = s.Items; break;
            }
            back.Push(new Level { Items = view.Items, Title = view.Title });
            Fill(items, s.Name);
            Redraw(aroundPointer);
        }
        void Back()
        {
            if (back.Count == 0) { CloseRing(true); return; }
            Level l = back.Pop();
            Fill(l.Items, l.Title);
            Redraw(true);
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
            DateTime now = DateTime.UtcNow;
            if (view.Volume >= 0 && now > volumeUntil) view.Volume = -1;

            Native.POINT p;
            Native.GetCursorPos(out p);
            if (!moved && Math.Abs(p.X - lastCursor.X) + Math.Abs(p.Y - lastCursor.Y) > 5) moved = true;
            if (moved && (p.X != lastCursor.X || p.Y != lastCursor.Y))
            {
                lastCursor = p;
                // While the key or button is held only the direction matters, so a quick flick is enough.
                int hit = view.HitTest(new Point((p.X - corner.X) / pixels, (p.Y - corner.Y) / pixels), held != null);
                if (hit != view.Hot) { view.Hot = hit; hotSince = now; }
            }
            if (held == null) return;
            if (!held())
            {
                held = null;
                if ((now - openedAt).TotalMilliseconds > minHold && view.Hot >= 0) Choose(view.Hot, true);
            }
            else if (view.Hot >= 0 && view.Items[view.Hot].OpensRing && (now - hotSince).TotalMilliseconds > DwellMs) Enter(view.Items[view.Hot], true);
        }

        void Choose(int i, bool withPointer)
        {
            if (i < 0 || i >= view.Items.Count) return;
            Shortcut s = view.Items[i];
            if (s.OpensRing) { Enter(s, withPointer); return; }
            CloseRing(true);
            app.Launch(s, previous);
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
            CloseRing(false);
            app.ShowEditor(s);
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            Key k = e.Key == Key.System ? e.SystemKey : e.Key;
            int n = view.Items.Count, hot = view.Hot;
            e.Handled = true;
            if (k == Key.Escape) CloseRing(true);
            else if (k == Key.Back) Back();
            else if (k == Key.Enter || k == Key.Space) { if (hot >= 0) Choose(hot, false); }
            else if (k == Key.OemPlus || k == Key.Add) Scroll(120);
            else if (k == Key.OemMinus || k == Key.Subtract) Scroll(-120);
            else if (n > 0 && (k == Key.Right || k == Key.Down || (k == Key.Tab && !Shift()))) view.Hot = hot < 0 ? 0 : (hot + 1) % n;
            else if (n > 0 && (k == Key.Left || k == Key.Up || k == Key.Tab)) view.Hot = hot < 0 ? n - 1 : (hot + n - 1) % n;
            else if (k >= Key.D1 && k <= Key.D9) Choose(k - Key.D1, false);
            else if (k >= Key.NumPad1 && k <= Key.NumPad9) Choose(k - Key.NumPad1, false);
        }
        static bool Shift() { return (Keyboard.Modifiers & ModifierKeys.Shift) != 0; }
        protected override void OnPreviewKeyUp(KeyEventArgs e) { e.Handled = true; }  // Alt on its own must not open a menu
    }
}

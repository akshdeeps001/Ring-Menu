using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace RingMenu
{
    class Theme
    {
        public bool Dark;
        public Color Slice, Center, Edge, Text, Dim, Accent, OnAccent, Page, Field;

        public static Theme For(Config c)
        {
            Theme t = new Theme();
            object v = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            t.Dark = c.Theme == "dark" || (c.Theme != "light" && v is int && (int)v == 0);
            t.Slice = t.Dark ? C(0x2B2D31) : C(0xFBFBFC);
            t.Center = t.Dark ? C(0x1E1F22) : C(0xFFFFFF);
            t.Edge = t.Dark ? C(0x45484E) : C(0xCDD0D6);
            t.Text = t.Dark ? C(0xF2F3F5) : C(0x1B1D21);
            t.Dim = t.Dark ? C(0xA3A7AF) : C(0x5D626B);
            t.Page = t.Dark ? C(0x1E1F22) : C(0xF1F2F4);
            t.Field = t.Dark ? C(0x2B2D31) : C(0xFFFFFF);
            Color a = Parse(c.Accent) ?? SystemParameters.WindowGlassColor; a.A = 255;
            t.Accent = a;
            t.OnAccent = InkOn(a);
            return t;
        }
        /// Gives a window's styles their colours.
        public void Paint(ResourceDictionary r)
        {
            r["Page"] = new SolidColorBrush(Page); r["Text"] = new SolidColorBrush(Text); r["Dim"] = new SolidColorBrush(Dim); r["Edge"] = new SolidColorBrush(Edge);
            r["Field"] = new SolidColorBrush(Field); r["Accent"] = new SolidColorBrush(Accent); r["OnAccent"] = new SolidColorBrush(OnAccent);
        }
        static Color C(int rgb) { return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb); }

        public static Color? Parse(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return null;
            try { return (Color)ColorConverter.ConvertFromString(hex); } catch (Exception) { return null; }
        }
        public static Color InkOn(Color c)
        {
            double l = 0.2126 * Math.Pow(c.R / 255.0, 2.2) + 0.7152 * Math.Pow(c.G / 255.0, 2.2) + 0.0722 * Math.Pow(c.B / 255.0, 2.2);
            return l > 0.3 ? C(0x101114) : Colors.White;
        }
        public static Color Mix(Color a, Color b, double t)
        {
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }
    }

    /// Draws a ring in its own fixed units; whoever shows it scales it. The popup and the editor both use it,
    /// so the editor is a true preview.
    class RingView : FrameworkElement
    {
        public const double Extent = 416, Pop = 7;
        public const int None = -2, Center = -1;

        public IList<Shortcut> Items = new List<Shortcut>();
        public bool Editing;
        public Theme Theme;
        public string Title;              // name of a nested ring; null for the first one
        public string EmptyText = "Nothing here yet";
        public string Query;              // what has been typed to find a shortcut; null when not finding
        public string Note;               // shown in the middle instead of the title, such as the time left
        public Song Song;                 // shown in the middle of the music ring

        int hot = None, selected = -1;
        double volume = -1;
        double[] heat = new double[0];
        bool animating;
        static readonly Typeface TextFace = new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        static readonly Typeface GlyphFace = new Typeface(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        public RingView(Theme theme) { Theme = theme; Width = Height = Extent; UseLayoutRounding = false; }

        // A few shortcuts make a tight ring, many make a wider one, so slices stay easy to hit.
        public double Outer { get { int n = Items.Count; return n == 0 ? 150 : n <= 5 ? 138 : n <= 8 ? 150 : n <= 10 ? 162 : 174; } }
        public double Inner { get { int n = Items.Count; return n == 0 ? 62 : n <= 5 ? 58 : n <= 8 ? 62 : n <= 10 ? 72 : 82; } }

        /// Slice under the pointer, -1 for the middle, -2 for nothing.
        public int Hot { get { return hot; } set { if (hot != value) { hot = value; Animate(); InvalidateVisual(); } } }
        public int Selected { get { return selected; } set { if (selected != value) { selected = value; Animate(); InvalidateVisual(); } } }
        /// 0 to 1 shows the volume in the middle; -1 hides it.
        public double Volume { get { return volume; } set { volume = value; InvalidateVisual(); } }

        public void Reset()
        {
            hot = None;
            volume = -1;
            heat = new double[Items.Count];
            InvalidateVisual();
        }

        public int HitTest(Point p, bool anyDistance)
        {
            double dx = p.X - Extent / 2, dy = p.Y - Extent / 2, d = Math.Sqrt(dx * dx + dy * dy);
            if (d < Inner) return Center;
            if ((!anyDistance && d > Outer + 8) || Items.Count == 0) return None;
            double step = 360.0 / Items.Count;
            double a = Math.Atan2(dy, dx) * 180 / Math.PI + 90 + step / 2;
            return (int)(((a % 360 + 360) % 360) / step) % Items.Count;
        }

        double Goal(int i) { return i == hot || (Editing && i == selected) ? 1 : 0; }

        void Animate()
        {
            if (animating) return;
            animating = true;
            CompositionTarget.Rendering += Step;
        }
        void Step(object s, EventArgs e)
        {
            bool busy = false;
            Fit();
            for (int i = 0; i < heat.Length; i++)
            {
                double gap = Goal(i) - heat[i];
                if (Math.Abs(gap) < 0.02 || !SystemParameters.ClientAreaAnimation) heat[i] = Goal(i);
                else { heat[i] += gap * 0.35; busy = true; }
            }
            InvalidateVisual();
            if (!busy) { CompositionTarget.Rendering -= Step; animating = false; }
        }
        void Fit() { if (heat.Length != Items.Count) Array.Resize(ref heat, Items.Count); }

        protected override void OnRender(DrawingContext dc)
        {
            Fit();
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            Point c = new Point(Extent / 2, Extent / 2);
            if (Editing) dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Extent, Extent));
            else DrawShadow(dc, c);

            for (int pass = 0; pass < 2; pass++)       // raised slices go on top
                for (int i = 0; i < Items.Count; i++)
                    if ((heat[i] > 0) == (pass == 1)) DrawSlice(dc, c, i);

            if (Items.Count == 0)
                dc.DrawEllipse(Editing ? null : new SolidColorBrush(Theme.Slice), new Pen(new SolidColorBrush(Theme.Edge), 1.5) { DashStyle = new DashStyle(new double[] { 4, 4 }, 0) }, c, Outer - 6, Outer - 6);

            DrawCenter(dc, c);
        }

        // Soft shadow so the ring reads over any wallpaper or window.
        void DrawShadow(DrawingContext dc, Point c)
        {
            double r = Outer + 28;
            byte strength = (byte)(Theme.Dark ? 120 : 70);
            RadialGradientBrush shade = new RadialGradientBrush();
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(strength, 0, 0, 0), 0));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(strength, 0, 0, 0), (Outer - 8) / r));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(strength / 4), 0, 0, 0), (Outer + 9) / r));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
            dc.DrawEllipse(shade, null, c, r, r);
        }

        void DrawSlice(DrawingContext dc, Point c, int i)
        {
            Shortcut s = Items[i];
            double step = 360.0 / Items.Count, mid = (i * step - 90) * Math.PI / 180, h = heat[i];
            Vector dir = new Vector(Math.Cos(mid), Math.Sin(mid));
            bool lone = Items.Count == 1;
            Vector push = lone ? new Vector() : dir * Pop * h;

            Color? own = Theme.Parse(s.Color);
            Color rest = own == null ? Theme.Slice : Theme.Mix(Theme.Slice, own.Value, 0.5), lit = own ?? Theme.Accent;
            Brush fill = new SolidColorBrush(Theme.Mix(rest, lit, h));
            Color ink = Theme.Mix(own == null ? Theme.Text : Theme.InkOn(rest), Theme.InkOn(lit), h);

            const double corner = 6;
            dc.PushTransform(new TranslateTransform(push.X, push.Y));
            Geometry g = lone ? Annulus(c, corner) : Sector(c, mid, step * Math.PI / 180, corner);
            Pen edge = new Pen(new SolidColorBrush(Theme.Mix(own == null ? Theme.Edge : own.Value, lit, h)), corner * 2 + 2) { LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(null, edge, g);
            dc.DrawGeometry(fill, new Pen(fill, corner * 2) { LineJoin = PenLineJoin.Round }, g);

            // A short bar on the outer edge means "there's another ring behind this".
            if (s.OpensRing)
            {
                double r = Outer - 9, half = 9 / r;
                StreamGeometry bar = new StreamGeometry();
                using (StreamGeometryContext x = bar.Open())
                {
                    x.BeginFigure(Polar(c, r, mid - half), false, false);
                    x.ArcTo(Polar(c, r, mid + half), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                }
                dc.DrawGeometry(null, new Pen(new SolidColorBrush(ink), 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, bar);
            }

            Point at = c + dir * ((Outer + Inner) / 2);
            double size = 34 * (1 + 0.1 * h);
            List<Rect> screen = string.IsNullOrEmpty(s.Icon) ? Layouts.Picture(s) : null;
            ImageSource img = s.Picture ?? (s.IconKey == null ? null : Icons.Get(s.IconKey));
            if (s.Preview != null) DrawText(dc, s.Preview, TextFace, 10 * (1 + 0.06 * h), ink, at, 62, 3);
            else if (screen != null) DrawScreen(dc, screen, ink, Theme.Mix(rest, lit, h), at, 1 + 0.1 * h);
            else if (img != null)
            {
                if (s.Kind == Kind.Web && string.IsNullOrEmpty(s.Icon))
                {
                    // Site icons are often plain black or white; a light tile keeps them visible.
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0xF4, 0xF5, 0xF7)), null, new Rect(at.X - size / 2, at.Y - size / 2, size, size), 8, 8);
                    size *= 0.7;
                }
                double k = size / Math.Max(img.Width, img.Height), w = img.Width * k, t = img.Height * k;
                dc.DrawImage(img, new Rect(at.X - w / 2, at.Y - t / 2, w, t));
            }
            else if (!string.IsNullOrEmpty(s.Letters)) DrawText(dc, s.Letters, TextFace, (s.Letters.Length < 3 ? 20 : 16) * (1 + 0.1 * h), ink, at, 60, 1);
            else if (s.Glyph != null) DrawText(dc, s.Glyph, GlyphFace, 25 * (1 + 0.1 * h), ink, at, 60, 1);
            else
            {
                string letter = s.Name.Trim() == "" ? "?" : StringInfo.GetNextTextElement(s.Name.Trim()).ToUpper();
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(ink), 1.5), at, size / 2 - 1, size / 2 - 1);
                DrawText(dc, letter, TextFace, 16, ink, at, 40, 1);
            }
            dc.Pop();
        }

        // A small screen with windows on it. The one drawn last is in front.
        void DrawScreen(DrawingContext dc, List<Rect> windows, Color ink, Color back, Point at, double k)
        {
            const double wide = 36, high = 24;
            Rect all = new Rect(at.X - wide * k / 2, at.Y - high * k / 2, wide * k, high * k);
            Pen line = new Pen(new SolidColorBrush(ink), 1.6);
            dc.DrawRoundedRectangle(null, line, all, 4, 4);
            dc.PushClip(new RectangleGeometry(all, 4, 4));
            for (int i = windows.Count - 1; i >= 0; i--)
            {
                Rect r = new Rect(all.X + windows[i].X * all.Width, all.Y + windows[i].Y * all.Height, windows[i].Width * all.Width, windows[i].Height * all.Height);
                r.Inflate(-Math.Min(2.6, r.Width / 2), -Math.Min(2.6, r.Height / 2));
                dc.DrawRoundedRectangle(new SolidColorBrush(windows.Count == 1 ? ink : Theme.Mix(back, ink, i == 0 ? 0.9 : 0.35)), windows.Count == 1 ? null : new Pen(new SolidColorBrush(back), 1.5), r, 2, 2);
            }
            dc.Pop();
        }

        /// The cover fills the middle, darkened so the title reads on any picture.
        void DrawSong(DrawingContext dc, Point c, double r, double width)
        {
            Color ink = Theme.Text, dim = Theme.Dim;
            if (Song.Cover != null)
            {
                dc.DrawEllipse(new ImageBrush(Song.Cover) { Stretch = Stretch.UniformToFill }, null, c, r, r);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(165, 0, 0, 0)), new Pen(new SolidColorBrush(Theme.Edge), 1), c, r, r);
                ink = Colors.White; dim = Color.FromRgb(0xDD, 0xDD, 0xDD);
            }
            bool artist = Song.Artist != "";
            FormattedText title = Lay(Song.Title, TextFace, 12.5, ink, width, artist ? 3 : 4), by = artist ? Lay(Song.Artist, TextFace, 10.5, dim, width - 14, 1) : null;
            double tall = title.Height + (artist ? by.Height + 3 : 0);
            dc.DrawText(title, new Point(c.X - width / 2, c.Y - tall / 2));
            if (artist) dc.DrawText(by, new Point(c.X - width / 2 + 7, c.Y - tall / 2 + title.Height + 3));
        }

        void DrawCenter(DrawingContext dc, Point c)
        {
            bool over = hot == Center;
            double r = Inner - 7, width = r * 2 - 18;
            Color fill = Editing && over ? Theme.Accent : Theme.Center;
            dc.DrawEllipse(new SolidColorBrush(fill), new Pen(new SolidColorBrush(Theme.Edge), 1), c, r, r);
            if (volume >= 0) { DrawVolume(dc, c, r); return; }
            if (Song != null) { DrawSong(dc, c, r, width); return; }
            if (Query != null)
            {
                DrawText(dc, Query, TextFace, 15, Theme.Text, c + new Vector(0, -15), width - 4, 1);
                DrawText(dc, hot >= 0 && hot < Items.Count ? Items[hot].Name : Items.Count == 0 ? "Nothing found" : "", TextFace, 11.5, Theme.Dim, c + new Vector(0, 12), width, 2);
                return;
            }
            if (hot >= 0 && hot < Items.Count)
            {
                DrawText(dc, Items[hot].Name, TextFace, 13.5, Theme.Text, c, width, 3);
                return;
            }
            Color ink = over ? (Editing ? Theme.OnAccent : Theme.Text) : (Editing ? Theme.Text : Theme.Dim);
            if (Editing)
            {
                DrawText(dc, "\uE710", GlyphFace, 18, ink, c + new Vector(0, -10), 60, 1);
                DrawText(dc, "Add", TextFace, 13, ink, c + new Vector(0, 14), 80, 1);
            }
            else if (Title != null)
            {
                DrawText(dc, "\uE72B", GlyphFace, 14, ink, c + new Vector(0, -16), 60, 1);
                DrawText(dc, Items.Count == 0 ? EmptyText : Note ?? Title, TextFace, 12.5, ink, c + new Vector(0, 10), width, 2);
            }
            else DrawText(dc, "\uE711", GlyphFace, 14, ink, c, 60, 1);
        }

        void DrawVolume(DrawingContext dc, Point c, double r)
        {
            double track = r - 6;
            dc.DrawEllipse(null, new Pen(new SolidColorBrush(Theme.Edge), 4), c, track, track);
            Pen level = new Pen(new SolidColorBrush(Theme.Accent), 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            if (volume >= 0.995) dc.DrawEllipse(null, level, c, track, track);
            else if (volume > 0.005)
            {
                double from = -Math.PI / 2, to = from + volume * 2 * Math.PI;
                StreamGeometry g = new StreamGeometry();
                using (StreamGeometryContext x = g.Open())
                {
                    x.BeginFigure(Polar(c, track, from), false, false);
                    x.ArcTo(Polar(c, track, to), new Size(track, track), 0, volume > 0.5, SweepDirection.Clockwise, true, false);
                }
                dc.DrawGeometry(null, level, g);
            }
            DrawText(dc, volume <= 0.005 ? "\uE74F" : "\uE767", GlyphFace, 18, Theme.Text, c + new Vector(0, -11), 60, 1);
            DrawText(dc, Math.Round(volume * 100) + "%", TextFace, 14, Theme.Text, c + new Vector(0, 13), 80, 1);
        }

        void DrawText(DrawingContext dc, string text, Typeface face, double size, Color color, Point at, double width, int lines)
        {
            FormattedText f = Lay(text, face, size, color, width, lines);
            dc.DrawText(f, new Point(at.X - width / 2, at.Y - f.Height / 2));
        }
        FormattedText Lay(string text, Typeface face, double size, Color color, double width, int lines)
        {
            FormattedText f = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size,
                new SolidColorBrush(color), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            f.TextAlignment = TextAlignment.Center;
            f.MaxTextWidth = width;
            f.MaxLineCount = lines;
            f.Trimming = TextTrimming.CharacterEllipsis;
            return f;
        }

        Geometry Annulus(Point c, double corner)
        {
            return new CombinedGeometry(GeometryCombineMode.Exclude,
                new EllipseGeometry(c, Outer - corner, Outer - corner), new EllipseGeometry(c, Inner + corner, Inner + corner));
        }

        // Inset by the corner radius; the round-joined pen grows it back, which rounds the corners.
        Geometry Sector(Point c, double mid, double sweep, double corner)
        {
            const double gap = 5;
            double ro = Outer - corner, ri = Inner + corner, edge = gap / 2 + corner;
            double ao = sweep / 2 - Math.Asin(edge / ro), ai = Math.Max(0.001, sweep / 2 - Math.Asin(edge / ri));
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext x = g.Open())
            {
                x.BeginFigure(Polar(c, ro, mid - ao), true, true);
                x.ArcTo(Polar(c, ro, mid + ao), new Size(ro, ro), 0, ao * 2 > Math.PI, SweepDirection.Clockwise, true, true);
                x.LineTo(Polar(c, ri, mid + ai), true, true);
                x.ArcTo(Polar(c, ri, mid - ai), new Size(ri, ri), 0, ai * 2 > Math.PI, SweepDirection.Counterclockwise, true, true);
            }
            g.Freeze();
            return g;
        }
        static Point Polar(Point c, double r, double a) { return new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); }
    }
}

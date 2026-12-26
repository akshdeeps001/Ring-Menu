using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;

namespace RingMenu
{
    /// One row in the list on the right.
    class Pick : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        public string Name { get; set; }
        public string Detail { get; set; }
        public string Glyph { get; set; }
        public string IconKey;
        public Action Chosen;
        public ImageSource Icon { get { return Glyph == null && IconKey != null ? Icons.Get(IconKey) : null; } }   // loads only when scrolled into view
        public void Refresh() { if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs("Icon")); }
        public override string ToString() { return Name; }   // what screen readers announce
    }

    partial class Editor
    {
        class Level { public List<Shortcut> Items; public string Title; public bool Multi; }

        static readonly string[,] Palette = { { "#E5484D", "Red" }, { "#F76B15", "Orange" }, { "#E2A300", "Amber" }, { "#30A46C", "Green" },
            { "#0E9AA7", "Teal" }, { "#3E63DD", "Blue" }, { "#8E4EC6", "Purple" }, { "#D6409F", "Pink" } };

        readonly App app;
        readonly Window win;
        readonly RingView ring;
        readonly TextBox search, nameBox, targetBox, argsBox, keysBox, textBody, hotkey;
        readonly ListBox results;
        readonly TextBlock empty, kindText, hotkeyNote, addTitle, where, howTo;
        readonly FrameworkElement addPanel, editPanel, settingsPanel, sharePanel, guidePanel, targetPart, argsPart, keysPart, textPart;
        readonly Panel rings, sliceColors;
        readonly Button inside, tryIt, resetIcon, up, removeRing, addFolder, addCancel;
        readonly CheckBox startup;
        List<KeyValuePair<string, string>> apps;             // name and target; null until the list has loaded
        readonly Stack<Level> path = new Stack<Level>();     // the ring being edited is on top
        AppRing appRing;                                     // null while editing the main ring
        bool filling, dragging, choosingApp;
        const int MaxTabs = 3;                               // more app rings than this and they move into the list
        int pressed = -1;

        public Window Window { get { return win; } }
        List<Shortcut> Items { get { return path.Peek().Items; } }
        Shortcut Current { get { return ring.Selected >= 0 && ring.Selected < Items.Count ? Items[ring.Selected] : null; } }
        T Find<T>(string name) where T : class { return (T)win.FindName(name); }

        public Editor(App app)
        {
            this.app = app;
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Editor.xaml"))
                win = (Window)XamlReader.Load(s);
            ring = new RingView(Theme.For(app.Config)) { Editing = true };

            search = Find<TextBox>("Search"); nameBox = Find<TextBox>("NameBox"); targetBox = Find<TextBox>("TargetBox"); argsBox = Find<TextBox>("ArgsBox");
            keysBox = Find<TextBox>("KeysBox"); textBody = Find<TextBox>("TextBody"); hotkey = Find<TextBox>("Hotkey"); results = Find<ListBox>("Results");
            empty = Find<TextBlock>("Empty"); kindText = Find<TextBlock>("KindText"); hotkeyNote = Find<TextBlock>("HotkeyNote");
            addTitle = Find<TextBlock>("AddTitle"); where = Find<TextBlock>("Where"); howTo = Find<TextBlock>("HowTo");
            addPanel = Find<FrameworkElement>("AddPanel"); editPanel = Find<FrameworkElement>("EditPanel"); settingsPanel = Find<FrameworkElement>("SettingsPanel");
            targetPart = Find<FrameworkElement>("TargetPart"); argsPart = Find<FrameworkElement>("ArgsPart"); keysPart = Find<FrameworkElement>("KeysPart");
            textPart = Find<FrameworkElement>("TextPart");
            sharePanel = Find<FrameworkElement>("SharePanel"); guidePanel = Find<FrameworkElement>("GuidePanel");
            rings = Find<Panel>("Rings"); sliceColors = Find<Panel>("SliceColors");
            inside = Find<Button>("Inside"); tryIt = Find<Button>("Try"); resetIcon = Find<Button>("ResetIcon"); up = Find<Button>("Up");
            removeRing = Find<Button>("RemoveRing"); addFolder = Find<Button>("AddFolder"); addCancel = Find<Button>("AddCancel");
            startup = Find<CheckBox>("Startup");
            foreach (KeyValuePair<Control, string> n in new Dictionary<Control, string> {
                { search, "Search" }, { nameBox, "Name" }, { targetBox, "Opens" }, { argsBox, "Arguments" }, { keysBox, "Keys to press" },
                { textBody, "Text to type" }, { hotkey, "Hotkey" }, { results, "Results" } })
                AutomationProperties.SetName(n.Key, n.Value);
            ApplyTheme();

            Find<Border>("RingHost").Child = ring;
            WireRing();
            WireAdding();
            WireEditing();
            WireSettings();
            WireSharing();
            WireMoreSettings();
            WireGuide();

            win.SourceInitialized += delegate { TitleBar(); };
            Action<string> iconReady = delegate(string key)
            {
                ring.InvalidateVisual();
                foreach (ListBox list in new[] { results, Find<ListBox>("ShareList") })
                {
                    IEnumerable<Pick> shown = list.ItemsSource as IEnumerable<Pick>;
                    if (shown != null) foreach (Pick p in shown) if (p.IconKey == key) p.Refresh();
                }
                ShowGuideIcon(key);
            };
            Icons.Changed += iconReady;
            win.Closing += delegate { Commit(); };
            app.Updates.Changed += ShowUpdates;
            app.Sync.Changed += ShowSync;
            win.Closed += delegate { Icons.Changed -= iconReady; app.Updates.Changed -= ShowUpdates; app.Sync.Changed -= ShowSync; EndGuide(); app.ResumeHotkey(); };

            path.Push(new Level { Items = app.Config.Items, Title = "My ring" });
            ShowRing();
            ShowHowTo();
            LoadApps();
        }

        void ApplyTheme()
        {
            Theme t = Theme.For(app.Config);
            ring.Theme = t;
            t.Paint(win.Resources);
            ring.InvalidateVisual();
            TitleBar();
        }
        void TitleBar()
        {
            IntPtr h = new WindowInteropHelper(win).Handle;
            if (h != IntPtr.Zero) Native.DarkTitleBar(h, ring.Theme.Dark);
        }
        static Visibility If(bool shown) { return shown ? Visibility.Visible : Visibility.Collapsed; }
        void ShowPanel(FrameworkElement p)
        {
            foreach (FrameworkElement f in new[] { addPanel, editPanel, settingsPanel, sharePanel, guidePanel }) f.Visibility = If(f == p);
            if (p != guidePanel) EndGuide();
        }

        // ---- Which ring is being edited ----

        void OpenRoot(AppRing r)
        {
            Commit();
            appRing = r;
            path.Clear();
            path.Push(r == null ? new Level { Items = app.Config.Items, Title = "My ring" } : new Level { Items = r.Items, Title = r.Name });
            ShowRing();
        }
        void GoInside(Shortcut s)
        {
            Commit();
            if (s.Items == null) s.Items = new List<Shortcut>();
            path.Push(new Level { Items = s.Items, Title = s.Name == "" ? "Ring" : s.Name, Multi = s.Kind == Kind.Multi });
            ShowRing();
        }
        void GoUp()
        {
            Commit();
            if (path.Count > 1) path.Pop();
            ShowRing();
        }

        void ShowRing()
        {
            choosingApp = false;
            ring.Selected = -1;
            ring.Items = Items;
            ring.Reset();

            rings.Children.Clear();
            AddRingTab("My ring", null);
            bool many = app.Config.AppRings.Count > MaxTabs;
            foreach (AppRing r in app.Config.AppRings) if (!many || r == appRing) AddRingTab(r.Name, r);
            Button add = new Button { Content = many ? "App rings (" + app.Config.AppRings.Count + ")" : "+ App ring", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 0, 6), ToolTip = "A different ring while one app is in front" };
            AutomationProperties.SetAutomationId(add, "AddAppRing");
            add.Click += delegate { ChooseApp(); };
            rings.Children.Add(add);

            bool nested = path.Count > 1;
            up.Visibility = If(nested);
            removeRing.Visibility = If(!nested && appRing != null);
            where.Text = nested ? string.Join("  \u203A  ", path.Reverse().Select(delegate(Level l) { return l.Title; }).ToArray())
                : appRing != null ? "Replaces My ring in " + appRing.Name : "Opens everywhere" + (app.Config.AppRings.Count > 0 ? " else" : "");
            Select(-1);
        }
        void AddRingTab(string name, AppRing r)
        {
            RadioButton tab = new RadioButton { Content = name, GroupName = "Rings", IsChecked = r == appRing, Margin = new Thickness(0, 0, 6, 6) };
            tab.Click += delegate { OpenRoot(r); };
            rings.Children.Add(tab);
        }

        /// Shows a shortcut wherever it lives; used when a slice is right-clicked in the popup.
        public void Reveal(Shortcut s)
        {
            Commit();
            foreach (AppRing r in new AppRing[] { null }.Concat(app.Config.AppRings))
            {
                List<Shortcut> trail = new List<Shortcut>();
                if (!Trail(r == null ? app.Config.Items : r.Items, s, trail)) continue;
                OpenRoot(r);
                for (int i = 0; i < trail.Count - 1; i++) GoInside(trail[i]);
                Select(Items.IndexOf(s));
                return;
            }
        }
        static bool Trail(List<Shortcut> list, Shortcut s, List<Shortcut> trail)
        {
            foreach (Shortcut x in list)
            {
                trail.Add(x);
                if (x == s || (x.Items != null && Trail(x.Items, s, trail))) return true;
                trail.RemoveAt(trail.Count - 1);
            }
            return false;
        }

        // ---- The ring itself ----

        void WireRing()
        {
            ring.MouseMove += RingMove;
            ring.MouseLeave += delegate { if (pressed < 0) ring.Hot = RingView.None; };
            ring.MouseLeftButtonDown += RingDown;
            ring.MouseLeftButtonUp += delegate
            {
                if (pressed < 0) return;
                pressed = -1;
                ring.ReleaseMouseCapture();
                if (dragging) app.Save();
                dragging = false;
            };
            up.Click += delegate { GoUp(); };
            removeRing.Click += delegate
            {
                if (!Sure("Remove the " + appRing.Name + " ring and its shortcuts?")) return;
                app.Config.AppRings.Remove(appRing);
                app.Save();
                path.Clear();
                appRing = null;
                path.Push(new Level { Items = app.Config.Items, Title = "My ring" });
                ShowRing();
            };

            win.PreviewDragOver += delegate(object s, DragEventArgs e) { e.Effects = Dropped(e.Data).Any() ? DragDropEffects.Copy | DragDropEffects.Link : DragDropEffects.None; e.Handled = true; };
            win.PreviewDrop += delegate(object s, DragEventArgs e)
            {
                e.Handled = true;
                foreach (string t in Dropped(e.Data))
                {
                    if (t.EndsWith(SharedRing.Extension, StringComparison.OrdinalIgnoreCase)) { ReceiveFile(t); break; }
                    if (SharedRing.IsLink(t)) { Receive(t); break; }
                    if (!Add(Shortcut.From(t))) break;
                }
            };
        }
        bool Sure(string question) { return MessageBox.Show(win, question, "Ring Menu", MessageBoxButton.OKCancel) == MessageBoxResult.OK; }

        void RingDown(object sender, MouseButtonEventArgs e)
        {
            int hit = ring.HitTest(e.GetPosition(ring), false);
            Keyboard.ClearFocus();
            if (hit < 0) { Select(-1); return; }
            if (e.ClickCount == 2 && Items[hit].HasItems) { GoInside(Items[hit]); return; }
            Select(hit);
            pressed = hit;
            dragging = false;
            ring.CaptureMouse();
        }
        void RingMove(object sender, MouseEventArgs e)
        {
            int hit = ring.HitTest(e.GetPosition(ring), pressed >= 0);
            if (pressed >= 0 && e.LeftButton == MouseButtonState.Pressed)
            {
                if (hit >= 0 && hit != pressed)
                {
                    Shortcut s = Items[pressed];
                    Items.RemoveAt(pressed);
                    Items.Insert(hit, s);
                    pressed = hit;
                    dragging = true;
                    ring.Selected = hit;
                }
                ring.Hot = pressed;
                ring.InvalidateVisual();
                return;
            }
            ring.Hot = hit;
            ring.Cursor = hit >= RingView.Center ? Cursors.Hand : null;
        }

        // ---- Adding ----

        void WireAdding()
        {
            search.TextChanged += delegate { Filter(); };
            search.PreviewKeyDown += SearchKeys;
            results.PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                FrameworkElement hit = e.OriginalSource as FrameworkElement;
                Pick p = hit == null ? null : hit.DataContext as Pick;
                if (p != null) p.Chosen();
            };
            results.KeyDown += delegate(object s, KeyEventArgs e) { Pick p = results.SelectedItem as Pick; if (e.Key == Key.Enter && p != null) p.Chosen(); };
            addCancel.Click += delegate { ShowRing(); };
            Find<Button>("AddFile").Click += delegate
            {
                Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog { Title = choosingApp ? "Choose a program" : "Choose a file or program", DereferenceLinks = choosingApp };
                if (choosingApp) d.Filter = "Programs|*.exe";
                if (d.ShowDialog(win) != true) return;
                if (choosingApp) AddAppRing(Shortcut.ProgramName(d.FileName) ?? Path.GetFileNameWithoutExtension(d.FileName), Path.GetFileName(d.FileName));
                else if (d.FileName.EndsWith(SharedRing.Extension, StringComparison.OrdinalIgnoreCase)) ReceiveFile(d.FileName);
                else Add(Shortcut.From(d.FileName));
            };
            addFolder.Click += delegate
            {
                string f = Native.PickFolder(new WindowInteropHelper(win).Handle);
                if (f != null) Add(Shortcut.From(f));
            };
        }

        bool Add(Shortcut s)
        {
            if (Items.Count >= Config.MaxItems)
            {
                Select(-1);
                ShowEmpty("This ring is full at " + Config.MaxItems + " shortcuts. Remove one, or put some in a ring inside it.");
                return false;
            }
            Commit();
            Items.Add(s);
            app.Save();
            Select(Items.Count - 1);
            return true;
        }

        void ChooseApp()
        {
            Select(-1);
            choosingApp = true;
            search.Text = "";
            ShowAddPanel();
        }
        void AddAppRing(string name, string exe)
        {
            AppRing r = app.Config.AppRings.FirstOrDefault(delegate(AppRing x) { return x.IsFor(exe); });
            if (r == null)
            {
                r = ReadyRing.Make(name, exe);
                app.Config.AppRings.Add(r);
                app.Save();
            }
            OpenRoot(r);
        }

        void ShowAddPanel()
        {
            addTitle.Text = choosingApp ? app.Config.AppRings.Count > 0 ? "Open or add an app ring" : "Which app is this ring for?" : path.Peek().Multi ? "Add something to open" : "Add a shortcut";
            search.Tag = choosingApp ? "Search apps" : "Search apps, or type a web address";
            Find<Button>("AddFile").Content = choosingApp ? "Choose a program" : "Choose a file";
            addFolder.Visibility = If(!choosingApp);
            addCancel.Visibility = If(choosingApp);
            ShowPanel(addPanel);
            Filter();
            win.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, (Action)delegate { if (addPanel.IsVisible) search.Focus(); });
        }

        Pick NewKind(string name, string detail, string target)
        {
            return new Pick { Name = name, Detail = detail, Glyph = new Shortcut("", target).Glyph, Chosen = delegate { Add(new Shortcut(name, target)); } };
        }
        Pick Gallery() { return new Pick { Name = "Rings from the gallery", Detail = "Opens the website", Glyph = "\uE774", Chosen = delegate { App.OpenGallery(); } }; }
        IEnumerable<Pick> Kinds()
        {
            yield return NewKind("New ring", "Opens another ring", Shortcut.RingTarget);
            yield return Gallery();
            yield return NewKind("Open together", "Opens several at once", Shortcut.MultiTarget);
            yield return NewKind("Press keys", "Such as Ctrl + C", Shortcut.KeysPrefix);
            yield return NewKind("Type text", "Such as a common reply", Shortcut.TextPrefix);
            yield return NewKind("Clipboard history", "Paste what you copied", Shortcut.ClipboardTarget);
            yield return NewKind("Window layouts", "Halves, corners, setups", Shortcut.LayoutsTarget);
            yield return NewKind("Selected text", "Search, translate, capitals", Shortcut.SelectionTarget);
            yield return NewKind("Music", "What's playing, with controls", Shortcut.MusicTarget);
            yield return NewKind("Timer", "5 minutes to an hour", Shortcut.TimersTarget);
            yield return NewKind("Open windows", "Fills itself", Shortcut.WindowsTarget);
            yield return NewKind("Recent files", "Fills itself", Shortcut.RecentTarget);
            if (appRing != null) yield return NewKind("My ring", "Your main ring", Shortcut.MainTarget);
        }
        /// The rings there are, then ready-made ones for installed apps, then any other app that is open.
        IEnumerable<Pick> AppRings()
        {
            foreach (AppRing x in app.Config.AppRings)
            {
                AppRing r = x;
                ReadyRing made = ReadyRing.For(r.App.Split(';')[0]);
                string icon = made == null || apps == null ? null : made.InstalledAs(apps);
                yield return new Pick { Name = r.Name, Detail = r.Items.Count + (r.Items.Count == 1 ? " shortcut" : " shortcuts"), IconKey = icon, Glyph = icon == null ? "\uEA3A" : null, Chosen = delegate { OpenRoot(r); } };
            }
            List<ReadyRing> ready = apps == null ? new List<ReadyRing>() : ReadyRing.All.Where(delegate(ReadyRing r) { return r.InstalledAs(apps) != null && !HasRing(r.Exes.Split(';')[0]); }).ToList();
            if (ready.Count > 1)
                yield return new Pick { Name = "Add all " + ready.Count + " ready-made rings", Detail = "For apps on this PC", Glyph = "\uE710", Chosen = delegate
                {
                    foreach (ReadyRing r in ready) app.Config.AppRings.Add(ReadyRing.Make(r.Name, r.Exes.Split(';')[0]));
                    app.Save();
                    ShowRing();
                    ChooseApp();
                } };
            yield return Gallery();
            foreach (ReadyRing x in ready)
            {
                ReadyRing r = x;
                yield return new Pick { Name = r.Name, Detail = "Add, ready-made", IconKey = r.InstalledAs(apps), Chosen = delegate { AddAppRing(r.Name, r.Exes.Split(';')[0]); } };
            }
            foreach (Pick p in RunningApps(ready)) yield return p;
        }
        bool HasRing(string exe) { return app.Config.AppRings.Any(delegate(AppRing r) { return r.IsFor(exe); }); }
        IEnumerable<Pick> RunningApps(List<ReadyRing> listed)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<IntPtr, string> w in Native.OpenWindows())
            {
                AppInfo a = Native.AppOf(w.Key);
                if (a == null || !seen.Add(a.Id) || HasRing(a.Id) || listed.Contains(ReadyRing.For(a.Id))) continue;
                yield return new Pick { Name = a.Name, Detail = "Add, open now", IconKey = a.IconKey, Chosen = delegate { AddAppRing(a.Name, a.Id); } };
            }
        }

        void Filter()
        {
            string q = search.Text.Trim();
            List<Pick> list = new List<Pick>();
            IEnumerable<Pick> all;
            if (choosingApp) all = AppRings();
            else
            {
                string url = Shortcut.ParseAddress(q);
                if (SharedRing.IsLink(q)) list.Add(new Pick { Name = "Add the ring in this link", Detail = "Shared ring", Glyph = "\uEA3A", Chosen = delegate { Receive(q); } });
                else if (url != null) list.Add(new Pick { Name = url, Detail = "Website", Glyph = "\uE774", Chosen = delegate { Add(Shortcut.From(url)); } });
                IEnumerable<Pick> actions = SystemAction.All.Select(delegate(SystemAction a) { return new Pick { Name = a.Name, Detail = "Action", Glyph = a.Glyph, Chosen = delegate { Add(new Shortcut(a.Name, Shortcut.ActionPrefix + a.Id)); } }; });
                IEnumerable<Pick> installed = apps == null ? new Pick[0] : apps.Select(delegate(KeyValuePair<string, string> a) { return new Pick { Name = a.Key, Detail = "App", IconKey = a.Value, Chosen = delegate { Add(new Shortcut(a.Key, a.Value)); } }; });
                IEnumerable<Pick> kinds = path.Peek().Multi ? new Pick[0] : Kinds();
                // Single tools only turn up when looked for: the rings they come from are enough to scroll past.
                IEnumerable<Pick> tools = path.Peek().Multi ? new Pick[0] : Live.Tools().Where(delegate(Shortcut s) { return s.Kind != Kind.Action; }).Select(delegate(Shortcut s)
                    { return new Pick { Name = s.Name, Detail = s.Kind == Kind.Timer ? "Timer" : s.Kind == Kind.Select ? "Selected text" : "Window layout", Glyph = s.Glyph, Chosen = delegate { Add(s); } }; });
                all = q == "" ? kinds.Concat(installed).Concat(actions) : kinds.Concat(actions).Concat(tools).Concat(installed);
            }
            list.AddRange(all.Where(delegate(Pick p) { return !SharedRing.IsLink(q) && p.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0; })
                .OrderBy(delegate(Pick p) { return q == "" || p.Name.StartsWith(q, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1; }));
            results.ItemsSource = list;
            if (list.Count > 0) { results.SelectedIndex = q == "" ? -1 : 0; results.ScrollIntoView(list[0]); }
            ShowEmpty(list.Count > 0 ? null
                : choosingApp ? "Nothing matches. Start the app first, or choose its program below."
                : apps == null ? "Loading your apps\u2026" : "Nothing matches. You can also choose a file or folder below.");
        }
        void ShowEmpty(string text)
        {
            empty.Text = text ?? "";
            empty.Visibility = If(text != null);
            results.Visibility = text == null ? Visibility.Visible : Visibility.Hidden;
        }

        void SearchKeys(object sender, KeyEventArgs e)
        {
            int n = results.Items.Count, i = results.SelectedIndex;
            Pick p = results.SelectedItem as Pick;
            if (e.Key == Key.Down && n > 0) results.SelectedIndex = Math.Min(n - 1, i + 1);
            else if (e.Key == Key.Up && n > 0) results.SelectedIndex = Math.Max(0, i - 1);
            else if (e.Key == Key.Enter) { e.Handled = true; if (p != null) p.Chosen(); return; }
            else return;
            results.ScrollIntoView(results.SelectedItem);
            e.Handled = true;
        }

        // The Apps folder lists desktop and Store apps alike.
        void LoadApps()
        {
            Thread t = new Thread(delegate()
            {
                List<KeyValuePair<string, string>> found = new List<KeyValuePair<string, string>>();
                try
                {
                    dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                    foreach (dynamic item in shell.NameSpace("shell:AppsFolder").Items())
                    {
                        string name = item.Name, id = item.Path;
                        if (string.IsNullOrEmpty(name) || name.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        found.Add(new KeyValuePair<string, string>(name, Shortcut.AppPrefix + id));
                    }
                }
                catch (Exception) { }   // actions, files and addresses still work without the list
                found.Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> b) { return string.Compare(a.Key, b.Key, StringComparison.CurrentCultureIgnoreCase); });
                win.Dispatcher.BeginInvoke((Action)delegate { apps = found; Filter(); });
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        static List<string> Dropped(IDataObject d)
        {
            List<string> r = new List<string>();
            if (d.GetDataPresent(DataFormats.FileDrop)) r.AddRange((string[])d.GetData(DataFormats.FileDrop));
            else if (d.GetDataPresent(DataFormats.UnicodeText))
            {
                string t = ((string)d.GetData(DataFormats.UnicodeText) ?? "").Trim();
                if (Shortcut.Web(t) != null) r.Add(t);
            }
            return r;
        }

        // ---- Editing one shortcut ----

        void WireEditing()
        {
            nameBox.TextChanged += delegate { if (!filling && Current != null) { Current.Name = nameBox.Text; ring.InvalidateVisual(); } };
            foreach (TextBox t in new[] { nameBox, targetBox, argsBox, textBody }) t.LostKeyboardFocus += delegate { Commit(); };
            foreach (TextBox t in new[] { nameBox, targetBox, argsBox }) t.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) Commit(); };
            keysBox.GotKeyboardFocus += delegate { app.SuspendHotkey(); };
            keysBox.LostKeyboardFocus += delegate { app.ResumeHotkey(); };
            keysBox.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                Key k; ModifierKeys m;
                ReadKeys(e, out k, out m);
                if (k == Key.Tab && (m & ~ModifierKeys.Shift) == 0) return;     // plain Tab still moves on
                e.Handled = true;
                if (Combo.IsModifier(k) || Current == null) return;
                Combo c = new Combo(m, k);
                Current.Target = Shortcut.KeysPrefix + c.Save();
                keysBox.Text = c.ToString();
                app.Save();
            };
            inside.Click += delegate { if (Current != null) GoInside(Current); };
            tryIt.Click += delegate { Commit(); if (Current != null) app.Launch(Current, IntPtr.Zero); };
            Find<Button>("Done").Click += delegate { Select(-1); };
            Find<Button>("Remove").Click += delegate
            {
                Shortcut s = Current;
                if (s == null || (s.Items != null && s.Items.Count > 0 && !Sure("Remove " + (s.Name == "" ? "this" : s.Name) + " and the " + s.Items.Count + " shortcuts inside it?"))) return;
                Items.Remove(s);
                app.Save();
                ring.Selected = -1;
                Select(-1);
                ring.Reset();
            };
            Find<Button>("PickIcon").Click += delegate
            {
                Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog { Title = "Choose an icon", Filter = "Pictures and programs|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico;*.exe;*.lnk" };
                if (Current == null || d.ShowDialog(win) != true) return;
                try { Current.Icon = Icons.Import(d.FileName); }
                catch (Exception ex) { MessageBox.Show(win, "That icon couldn't be used. " + ex.Message, "Ring Menu"); return; }
                IconChanged();
            };
            resetIcon.Click += delegate { if (Current != null) { Current.Icon = null; IconChanged(); } };
        }
        void IconChanged()
        {
            app.Save();
            resetIcon.Visibility = If(!string.IsNullOrEmpty(Current.Icon));
            ring.InvalidateVisual();
        }
        static void ReadKeys(KeyEventArgs e, out Key k, out ModifierKeys m)
        {
            k = e.Key == Key.System ? e.SystemKey : e.Key;
            m = Keyboard.Modifiers;
            if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) m |= ModifierKeys.Windows;
        }

        void Select(int i)
        {
            Commit();
            ring.Selected = i;
            Shortcut s = Current;
            if (s == null)
            {
                choosingApp = false;
                search.Text = "";
                ShowAddPanel();
                return;
            }
            filling = true;
            nameBox.Text = s.Name;
            targetBox.Text = s.Target;
            argsBox.Text = s.Args ?? "";
            textBody.Text = s.Kind == Kind.Text ? s.Payload : "";
            keysBox.Text = "";
            if (s.Kind == Kind.Keys) try { keysBox.Text = Combo.Describe(s.Payload); } catch (InvalidOperationException) { }
            filling = false;
            resetIcon.Visibility = If(!string.IsNullOrEmpty(s.Icon));
            Swatches(sliceColors, "Slice", s.Color, "No colour", delegate(string c) { s.Color = c; app.Save(); ring.InvalidateVisual(); });
            ShowKind(s);
            ShowPanel(editPanel);
        }

        void ShowKind(Shortcut s)
        {
            Kind k = s.Kind;
            targetPart.Visibility = If(k == Kind.Open || k == Kind.Web);
            argsPart.Visibility = If(k == Kind.Open && !Directory.Exists(s.Target));
            keysPart.Visibility = If(k == Kind.Keys);
            textPart.Visibility = If(k == Kind.Text);
            inside.Visibility = If(s.HasItems);
            inside.Content = k == Kind.Multi ? "Choose what opens" : "Edit the ring inside";
            tryIt.Visibility = If(!s.NeedsWindow && !s.OpensRing);

            string path = Environment.ExpandEnvironmentVariables(s.Target);
            bool missing = k == Kind.Open && path.Length > 2 && path[1] == ':' && !File.Exists(path) && !Directory.Exists(path);
            kindText.Text = k == Kind.App ? "Installed app" : k == Kind.Action ? "Windows action" : missing ? "Nothing found at this location."
                : k == Kind.Ring ? Count(s, "Another ring with ") : k == Kind.Multi ? Count(s, "Opens at once: ")
                : k == Kind.Windows ? "Shows the windows you have open." : k == Kind.Recent ? "Shows the files you opened last." : k == Kind.Main ? "Takes you to your main ring."
                : k == Kind.Clipboard ? "Shows what you copied last. Point at something to paste it, or right-click it to forget it." + (app.Config.Clipboard ? "" : " Turned off in Settings.")
                : k == Kind.Layouts ? "Sends the window you were in to a half or corner. Setups remembers where all your windows are and puts them back."
                : k == Kind.Setups ? "Saves where your windows are and puts them back later." : k == Kind.Setup ? "Puts your windows back where they were saved."
                : k == Kind.Layout ? "Moves the window you were in." : k == Kind.Selection ? "Select text anywhere first. Searches it, translates it or changes its capitals."
                : k == Kind.Select ? "Select text anywhere first." : k == Kind.Music ? "Shows what's playing. Click to play, pause or skip."
                : k == Kind.Timers ? "Pick a time and a reminder comes up when it's over." : k == Kind.Timer ? "Starts a timer. A reminder comes up when it's over."
                : k == Kind.Text ? "Typed into the window you were in. Don't store passwords here: the file isn't encrypted." : k == Kind.Keys ? "Pressed in the window you were in." : "";
            kindText.Visibility = If(kindText.Text != "");
        }
        static string Count(Shortcut s, string before)
        {
            int n = s.Items == null ? 0 : s.Items.Count;
            return n == 0 ? "Nothing in it yet." : before + n + (n == 1 ? " shortcut" : " shortcuts");
        }

        void Commit()
        {
            Shortcut s = Current;
            if (s == null || filling || editPanel.Visibility != Visibility.Visible) return;
            Kind k = s.Kind;
            if (k == Kind.Open || k == Kind.Web)
            {
                string target = targetBox.Text.Trim().Trim('"'), full = Environment.ExpandEnvironmentVariables(target);
                if (!File.Exists(full) && !Directory.Exists(full)) target = Shortcut.ParseAddress(target) ?? target;
                if (target != targetBox.Text) targetBox.Text = target;
                s.Target = target;
                s.Args = argsBox.Text.Trim() == "" ? null : argsBox.Text.Trim();
            }
            else if (k == Kind.Text) s.Target = Shortcut.TextPrefix + textBody.Text.Replace("\r\n", "\n");
            s.Name = nameBox.Text;
            ShowKind(s);
            ring.InvalidateVisual();
            app.Save();
        }

        // ---- Settings ----

        void WireSettings()
        {
            Find<Button>("SettingsButton").Click += delegate
            {
                if (settingsPanel.IsVisible) Select(-1); else ShowSettings(null);
            };
            Choices("UpdateModes", app.Config.Updates, delegate(string v) { app.Config.Updates = v; app.Save(); if (v != Updater.Off) app.Updates.Check(true); });
            Find<Button>("CheckUpdates").Click += delegate { if (app.Updates.Found == null) app.Updates.Check(true); else app.Updates.UpdateNow(); };
            Find<Button>("UpdateButton").Click += delegate { ShowSettings("Updates"); };
            ShowUpdates();
            Find<Button>("SettingsDone").Click += delegate { Select(-1); };
            Choices("MouseModes", app.Config.Mouse, delegate(string v) { app.SetMouse(v); ShowHowTo(); });
            Choices("Themes", app.Config.Theme, delegate(string v) { app.Config.Theme = v; app.Save(); ApplyTheme(); });
            Choices("Sizes", app.Config.Size, delegate(string v) { app.Config.Size = v; app.Save(); });
            Swatches(Find<Panel>("AccentColors"), "Accent", app.Config.Accent, "Same as Windows", delegate(string c) { app.Config.Accent = c; app.Save(); ApplyTheme(); });

            hotkey.Text = app.Config.HotkeyText;
            hotkeyNote.Text = HotkeyState();
            hotkey.GotKeyboardFocus += delegate { app.SuspendHotkey(); hotkey.Text = "Press keys"; hotkeyNote.Text = "Esc to cancel"; };
            hotkey.LostKeyboardFocus += delegate { app.ResumeHotkey(); hotkey.Text = app.Config.HotkeyText; hotkeyNote.Text = HotkeyState(); ShowHowTo(); };
            hotkey.PreviewKeyDown += CaptureHotkey;

            startup.IsChecked = app.StartsWithWindows;
            startup.Click += delegate { app.StartsWithWindows = startup.IsChecked == true; startup.IsChecked = app.StartsWithWindows; };
        }
        /// part: a heading to start at, such as "Updates" or "Setups".
        public void ShowSettings(string part)
        {
            Select(-1);
            FillSettings();
            ShowPanel(settingsPanel);
            win.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, (Action)delegate
            {
                ScrollViewer all = (ScrollViewer)settingsPanel;
                if (part == null) all.ScrollToTop();
                else all.ScrollToVerticalOffset(Find<FrameworkElement>(part + "Heading").TranslatePoint(new Point(), (UIElement)all.Content).Y);
            });
        }
        void ShowUpdates()
        {
            Release r = app.Updates.Found;
            string now = "You have version " + Updater.Short(Updater.Current) + ".";
            Find<TextBlock>("UpdateNote").Text = r == null ? (now + " " + app.Updates.Status).Trim() : app.Updates.Status + (r.News == "" ? "" : "\n" + r.News);
            Find<Button>("CheckUpdates").Content = r == null ? "Check for updates" : "Update now";
            Button b = Find<Button>("UpdateButton");
            b.Content = r == null ? null : "Update to " + r.Version;
            b.Visibility = If(r != null);
        }
        void Choices(string panel, string current, Action<string> chosen)
        {
            foreach (RadioButton r in Find<Panel>(panel).Children.OfType<RadioButton>())
            {
                string v = (string)r.Tag;
                r.IsChecked = v == current;
                r.Checked += delegate { chosen(v); };
            }
        }
        void Swatches(Panel panel, string group, string current, string noneName, Action<string> chosen)
        {
            panel.Children.Clear();
            RadioButton none = new RadioButton { Content = noneName, GroupName = group, IsChecked = string.IsNullOrEmpty(current), Padding = new Thickness(0), Margin = new Thickness(0, 0, 10, 8) };
            none.Checked += delegate { chosen(null); };
            panel.Children.Add(none);
            for (int i = 0; i < Palette.GetLength(0); i++)
            {
                string hex = Palette[i, 0];
                RadioButton r = new RadioButton { Style = (Style)win.FindResource("Swatch"), GroupName = group, IsChecked = hex == current, ToolTip = Palette[i, 1], Background = new SolidColorBrush(Theme.Parse(hex).Value) };
                AutomationProperties.SetName(r, Palette[i, 1]);
                AutomationProperties.SetAutomationId(r, group + Palette[i, 1]);
                r.Checked += delegate { chosen(hex); };
                panel.Children.Add(r);
            }
        }
        void ShowHowTo()
        {
            string m = app.Config.MouseText, k = app.HotkeyActive || hotkey.IsKeyboardFocused ? app.Config.HotkeyText : null;
            howTo.Text = m == null && k == null ? "Nothing opens the ring right now. Choose a way in Settings."
                : (m == null ? "Press " + k : k == null ? m : m + ", or press " + k + ",") + " to open the ring. Type to find a shortcut, scroll for volume.";
        }
        string HotkeyState() { return app.HotkeyActive ? "Click to change" : "In use by another app. Click to pick another."; }

        void CaptureHotkey(object sender, KeyEventArgs e)
        {
            Key k; ModifierKeys m;
            ReadKeys(e, out k, out m);
            if (k == Key.Tab && m == ModifierKeys.None) return;
            e.Handled = true;
            if (k == Key.Escape) { Keyboard.ClearFocus(); return; }
            if (Combo.IsModifier(k)) return;
            bool function = k >= Key.F1 && k <= Key.F24;
            if (!function && (m == ModifierKeys.None || m == ModifierKeys.Shift)) { hotkeyNote.Text = "Include Ctrl, Alt or Win"; return; }
            int vk = KeyInterop.VirtualKeyFromKey(k);
            if (!app.TrySetHotkey((int)m, vk)) { hotkeyNote.Text = Config.Describe(m, vk) + " is taken. Try another."; return; }
            Keyboard.ClearFocus();
        }
    }
}

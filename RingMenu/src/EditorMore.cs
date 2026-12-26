using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace RingMenu
{
    // Sharing, the first-time guide, and the settings for backup, sync, the clipboard and window setups.
    partial class Editor
    {
        // ---- Sharing a ring, and getting one ----

        SharedRing shared;          // what the panel shows
        TextBlock ShareState { get { return Find<TextBlock>("ShareState"); } }

        void WireSharing()
        {
            Find<Button>("Share").Click += delegate { ShareThis(); };
            Find<Button>("ShareLink").Click += delegate
            {
                string link = shared.Link();
                try { Clipboard.SetDataObject(link, true); ShareState.Text = "Link copied. Send it to anyone who has Ring Menu for Windows."; }
                catch (Exception) { ShareState.Text = "The clipboard is in use by another app. Try again."; }
            };
            Find<Button>("ShareFile").Click += delegate
            {
                string name = string.Concat(shared.Name.Where(delegate(char c) { return !Path.GetInvalidFileNameChars().Contains(c); }));
                Microsoft.Win32.SaveFileDialog d = new Microsoft.Win32.SaveFileDialog { Title = "Save the ring", FileName = name + SharedRing.Extension, Filter = "Ring|*" + SharedRing.Extension };
                if (d.ShowDialog(win) != true) return;
                try { File.WriteAllBytes(d.FileName, shared.Save()); ShareState.Text = "Saved. Opening the file adds the ring."; }
                catch (Exception ex) { ShareState.Text = "It couldn't be saved. " + ex.Message; }
            };
            Find<Button>("ShareAdd").Click += delegate { AddShared(); };
            Find<Button>("ShareDone").Click += delegate { Select(-1); };
        }

        void ShareThis()
        {
            Commit();
            Level l = path.Peek();
            shared = SharedRing.Pack(l.Title, path.Count == 1 && appRing != null ? appRing.App : null, l.Items);
            int n = shared.LeftOut;
            bool any = shared.Items.Count > 0, link = any && shared.Link() != null;
            ShowShared("Share \u201C" + l.Title + "\u201D", !any ? "Everything in this ring only works on this PC, so there's nothing to share."
                : "This is what the other person gets." + (n == 0 ? "" : n == 1 ? " One shortcut points to your own files or a saved setup, so it stays here." : " " + n + " shortcuts point to your own files or saved setups, so they stay here.")
                + (Config.All(shared.Items).Any(delegate(Shortcut s) { return s.Kind == Kind.Text; }) ? " Check the typed text for anything private." : ""));
            Find<Button>("ShareLink").Visibility = If(link);
            Find<Button>("ShareFile").Visibility = If(any);
            Find<Button>("ShareAdd").Visibility = Visibility.Collapsed;
            Find<Button>("ShareDone").Content = "Done";
            if (any && !link) ShareState.Text = "This ring is too big for a link, so send it as a file.";
        }
        void ShowShared(string title, string note)
        {
            ring.Selected = -1;
            Find<TextBlock>("ShareTitle").Text = title;
            Find<TextBlock>("ShareNote").Text = note;
            ShareState.Text = "";
            Find<ListBox>("ShareList").ItemsSource = shared.Describe().Select(delegate(KeyValuePair<Shortcut, string> x)
            {
                Shortcut s = x.Key;
                bool site = s.Kind == Kind.Web;      // its icon would be fetched before the ring is even accepted
                return new Pick { Name = s.Name == "" ? "No name" : s.Name, Detail = x.Value, IconKey = site ? null : s.IconKey, Glyph = site ? "\uE774" : s.Letters != null ? new Shortcut("", s.Target).Glyph : s.Glyph };
            }).ToList();
            ShowPanel(sharePanel);
        }

        void ReceiveFile(string file)
        {
            try { if (new FileInfo(file).Length > 1024 * 1024) throw new InvalidDataException("This isn't a ring."); Receive(File.ReadAllText(file)); }
            catch (Exception ex) { MessageBox.Show(win, "That ring couldn't be opened. " + ex.Message, "Ring Menu"); }
        }
        /// Shows a ring someone sent. Nothing is added until the user says so.
        public void Receive(string text)
        {
            Commit();
            try { shared = SharedRing.Read(text); }
            catch (InvalidDataException ex) { MessageBox.Show(win, ex.Message, "Ring Menu"); return; }
            AppRing has = Has(shared);
            ShowShared("Add \u201C" + shared.Name + "\u201D?", (shared.App == null ? "It becomes a slice on My ring that opens this ring."
                : has == null ? "It opens instead of My ring while " + shared.Name + " is in front." : "You already have a ring for " + has.Name + ". This one takes its place.")
                + " Here is everything it does. Only add rings from people you trust.");
            foreach (string b in new[] { "ShareLink", "ShareFile" }) Find<Button>(b).Visibility = Visibility.Collapsed;
            Find<Button>("ShareAdd").Visibility = Visibility.Visible;
            Find<Button>("ShareAdd").Content = has == null ? "Add this ring" : "Replace my ring";
            Find<Button>("ShareDone").Content = "Cancel";
        }
        AppRing Has(SharedRing r)
        {
            return r.App == null ? null : app.Config.AppRings.FirstOrDefault(delegate(AppRing x) { return r.App.Split(';').Any(delegate(string exe) { return exe.Trim() != "" && x.IsFor(exe.Trim()); }); });
        }
        void AddShared()
        {
            SharedRing r = shared;
            if (r.App != null)
            {
                AppRing has = Has(r), made = new AppRing { Name = r.Name, App = r.App, Items = r.Items };
                if (has == null) app.Config.AppRings.Add(made); else app.Config.AppRings[app.Config.AppRings.IndexOf(has)] = made;
                app.Save();
                OpenRoot(made);
                return;
            }
            if (app.Config.Items.Count >= Config.MaxItems) { ShareState.Text = "My ring is full at " + Config.MaxItems + " shortcuts. Remove one first, then add this again."; return; }
            Shortcut s = new Shortcut(r.Name, Shortcut.RingTarget) { Items = r.Items };
            app.Config.Items.Add(s);
            app.Save();
            OpenRoot(null);
            Select(Items.Count - 1);
        }

        // ---- Settings ----

        void WireMoreSettings()
        {
            CheckBox on = Find<CheckBox>("ClipboardOn");
            on.Click += delegate { app.Config.Clipboard = on.IsChecked == true; app.Save(); FillSettings(); };
            Chips("SearchEngines", "Search", TextTool.Engines, app.Config.SearchWith, delegate(string v) { app.Config.SearchWith = v; app.Save(); });
            Chips("Languages", "Language", TextTool.Languages, app.Config.TranslateTo, delegate(string v) { app.Config.TranslateTo = v; app.Save(); });
            Find<Button>("ShowGuide").Click += delegate { ShowGuide(); };
            Find<Button>("Feedback").Click += delegate { App.SendFeedback(); };

            Find<Button>("BackupSave").Click += delegate
            {
                Microsoft.Win32.SaveFileDialog d = new Microsoft.Win32.SaveFileDialog { Title = "Save a backup", FileName = "Ring Menu backup " + DateTime.Now.ToString("yyyy-MM-dd") + ".zip", Filter = "Ring Menu backup|*.zip" };
                if (d.ShowDialog(win) != true) return;
                try { File.WriteAllBytes(d.FileName, Backup.Pack(app.Config)); } catch (Exception ex) { MessageBox.Show(win, "The backup couldn't be saved. " + ex.Message, "Ring Menu"); }
            };
            Find<Button>("BackupLoad").Click += delegate
            {
                Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog { Title = "Restore a backup", Filter = "Ring Menu backup|*.zip" };
                if (d.ShowDialog(win) != true) return;
                try { Restore(d.FileName); } catch (Exception ex) { MessageBox.Show(win, "That backup couldn't be used. " + ex.Message, "Ring Menu"); }
            };

            string drive = Environment.GetEnvironmentVariable("OneDrive");
            Find<Button>("SyncOneDrive").Tag = !string.IsNullOrEmpty(drive) && Directory.Exists(drive) ? Path.Combine(drive, "Ring Menu") : null;
            Find<Button>("SyncOneDrive").Click += delegate { StartSync((string)Find<Button>("SyncOneDrive").Tag); };
            Find<Button>("SyncFolder").Click += delegate { StartSync(Native.PickFolder(new WindowInteropHelper(win).Handle)); };
            Find<Button>("SyncStop").Click += delegate { app.Sync.Use(null); };
        }
        void Restore(string file)
        {
            Config c = Backup.Unpack(File.ReadAllBytes(file));
            if (!Sure("Replace the rings and settings on this PC with the ones in this backup? The ones you have now are kept in a file, in case you want them back.")) return;
            Commit();
            Backup.SetAside(app.Config, "before restoring");
            app.Replace(c, true);       // closes this window and opens a fresh one
        }

        void StartSync(string folder)
        {
            if (folder == null) return;
            try
            {
                Commit();
                Directory.CreateDirectory(folder);
                string file = Sync.PathIn(folder);
                Config theirs = File.Exists(file) ? Backup.Unpack(File.ReadAllBytes(file)) : null;
                if (theirs == null || Sync.Mark(theirs) == Sync.Mark(app.Config)) { app.Sync.Use(folder); return; }
                MessageBoxResult r = MessageBox.Show(win, "Another PC already keeps its rings in this folder. Use those here?\n\nYes: this PC gets the rings from the folder.\nNo: the rings on this PC replace the ones in the folder.\n\nEither way, the replaced rings are kept in a file.", "Ring Menu", MessageBoxButton.YesNoCancel);
                if (r == MessageBoxResult.Cancel || r == MessageBoxResult.None) return;
                if (r == MessageBoxResult.Yes) { Backup.SetAside(app.Config, "replaced by sync"); app.Replace(theirs, false); }
                else { Backup.SetAside(theirs, "replaced by sync"); File.WriteAllBytes(file, Backup.Pack(app.Config)); }
                app.Sync.Use(folder);
            }
            catch (Exception ex) { MessageBox.Show(win, "That folder couldn't be used. " + ex.Message, "Ring Menu"); }
        }
        void ShowSync()
        {
            string folder = app.Config.SyncFolder;
            Find<TextBlock>("SyncNote").Text = folder == null ? "Keeps your rings the same on every PC, through a folder OneDrive or a similar app already syncs. Choose the same folder on each PC."
                : "Rings are kept in " + folder + ". " + app.Sync.Status + " Changes from another PC arrive once this window is closed.";
            Find<Button>("SyncOneDrive").Visibility = If(folder == null && Find<Button>("SyncOneDrive").Tag != null);
            Find<Button>("SyncFolder").Visibility = If(folder == null);
            Find<Button>("SyncStop").Visibility = If(folder != null);
        }

        void FillSettings()
        {
            Find<CheckBox>("ClipboardOn").IsChecked = app.Config.Clipboard;
            Find<TextBlock>("ClipboardNote").Text = (app.Config.Uses(Kind.Clipboard) ? "" : "Starts once you add a Clipboard history slice to a ring. ")
                + "Kept in memory on this PC only, and forgotten when Ring Menu closes. Anything a password manager marks as private is skipped.";
            ShowSync();

            Panel list = Find<Panel>("SetupList");
            list.Children.Clear();
            if (app.Config.Setups.Count == 0)
            {
                TextBlock none = new TextBlock { Text = "None yet. Arrange your windows, then choose Setups in the Window layouts ring.", TextWrapping = TextWrapping.Wrap, FontSize = 13 };
                none.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
                list.Children.Add(none);
            }
            foreach (Setup x in app.Config.Setups)
            {
                Setup s = x;
                DockPanel row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                Button remove = new Button { Content = "Remove", Margin = new Thickness(8, 0, 0, 0) };
                DockPanel.SetDock(remove, Dock.Right);
                remove.Click += delegate { app.Config.Setups.Remove(s); app.Save(); FillSettings(); };
                TextBox name = new TextBox { Text = s.Name, MaxLength = 60 };
                AutomationProperties.SetName(name, "Name of the setup");
                AutomationProperties.SetName(remove, "Remove " + s.Name);
                name.LostKeyboardFocus += delegate { if (name.Text.Trim() != "" && name.Text.Trim() != s.Name) { s.Name = name.Text.Trim(); app.Save(); } };
                row.Children.Add(remove);
                row.Children.Add(name);
                list.Children.Add(row);
            }
        }
        void Chips(string panel, string group, string[,] all, string current, Action<string> chosen)
        {
            for (int i = 0; i < all.GetLength(0); i++)
            {
                string v = all[i, 0];
                RadioButton r = new RadioButton { Content = all[i, 1], GroupName = group, IsChecked = v == current, Margin = new Thickness(0, 0, 6, 6) };
                r.Checked += delegate { chosen(v); };
                Find<Panel>(panel).Children.Add(r);
            }
        }

        // ---- The first-time guide: open the ring, choose something, add something ----

        int step;                   // 0 while it isn't shown
        void WireGuide()
        {
            Find<Button>("GuideSkip").Click += delegate { Select(-1); };
            Find<Button>("GuideNext").Click += delegate { if (step == 3) Select(-1); else if (step == 4) win.Close(); };
        }
        public void ShowGuide()
        {
            OpenRoot(null);
            ShowPanel(guidePanel);
            app.RingOpened = delegate { if (step == 1) Step(2); };
            app.RingChose = delegate(Shortcut s) { if (step == 1 || step == 2) Step(3); win.Activate(); };
            Step(1);
        }
        void EndGuide()
        {
            if (step == 0) return;
            step = 0;
            app.Practising = false;
            app.RingOpened = null;
            app.RingChose = null;
        }

        void Step(int n)
        {
            step = n;
            app.Practising = n < 3;
            string mouse = app.Config.MouseText, key = app.HotkeyActive ? app.Config.HotkeyText : null, open = mouse == null ? "press " + key : char.ToLower(mouse[0]) + mouse.Substring(1);
            string title = "", text = "";
            Panel apps = Find<Panel>("GuideApps");
            apps.Children.Clear();
            if (n == 1)
            {
                title = "Open the ring";
                text = mouse != null ? mouse + ", anywhere on the screen, and keep it down." + (key == null ? "" : "\n\nNo such button? Press " + key + " instead.") : "Press " + key + ".";
            }
            else if (n == 2)
            {
                title = "Point at a slice, then let go";
                text = "You only need to move a little in its direction. If you opened the ring with a quick press, click the slice instead. If you let go in the middle, the ring closes: just open it again.\n\nThis is practice, so nothing opens yet.";
            }
            else if (n == 3)
            {
                title = "Now add a shortcut of your own";
                text = "It joins the ring on the left right away.";
                FillGuideApps(apps);
            }
            else
            {
                title = "That's it";
                text = "To use it, " + open + ", point, and let go.\n\nWith the ring open, type to find any shortcut, or scroll to change the volume. Ring Menu stays in the tray by the clock. Click it there to change your rings.";
            }
            Find<TextBlock>("GuideStep").Text = n < 4 ? "Step " + n + " of 3" : "Ready";
            Find<TextBlock>("GuideTitle").Text = title;
            Find<TextBlock>("GuideText").Text = text;
            Find<Button>("GuideNext").Visibility = If(n > 2);
            Find<Button>("GuideNext").Content = n == 3 ? "Something else" : "Start using it";
            Find<Button>("GuideSkip").Visibility = If(n < 4);
        }

        // Apps most people have and use often, as far as they are on this PC. Parts of their names in the Start menu.
        static readonly string[] common = { "Chrome", "Brave", "Firefox", "Edge", "WhatsApp", "Spotify", "Word", "Excel", "Outlook", "Visual Studio Code", "Discord", "Teams", "Telegram", "Photos", "Steam", "Paint", "Notepad" };
        void FillGuideApps(Panel panel)
        {
            HashSet<string> have = new HashSet<string>(app.Config.AllShortcuts().Select(delegate(Shortcut s) { return s.Target; }), StringComparer.OrdinalIgnoreCase);
            int n = 0;
            foreach (string c in common)
            {
                KeyValuePair<string, string> a = (apps ?? new List<KeyValuePair<string, string>>()).FirstOrDefault(delegate(KeyValuePair<string, string> x)
                { return (" " + x.Key + " ").IndexOf(" " + c + " ", StringComparison.OrdinalIgnoreCase) >= 0 && !have.Contains(x.Value); });
                if (a.Key == null || n == 6) continue;
                n++;
                StackPanel inside = new StackPanel { Orientation = Orientation.Horizontal };
                inside.Children.Add(new Image { Width = 22, Height = 22, Margin = new Thickness(0, 0, 9, 0), Source = Icons.Get(a.Value), Tag = a.Value });
                inside.Children.Add(new TextBlock { Text = a.Key, VerticalAlignment = VerticalAlignment.Center });
                Button b = new Button { Content = inside, Margin = new Thickness(0, 0, 8, 8) };
                AutomationProperties.SetName(b, a.Key);
                b.Click += delegate
                {
                    if (Items.Count >= Config.MaxItems) { Select(-1); ShowEmpty("This ring is full at " + Config.MaxItems + " shortcuts. Remove one first."); return; }
                    Items.Add(new Shortcut(a.Key, a.Value));
                    app.Save();
                    ring.Selected = Items.Count - 1;
                    Step(4);
                };
                panel.Children.Add(b);
            }
        }
        void ShowGuideIcon(string key)
        {
            if (step != 3) return;
            foreach (Button b in Find<Panel>("GuideApps").Children.OfType<Button>())
                foreach (Image i in ((StackPanel)b.Content).Children.OfType<Image>()) if ((string)i.Tag == key) i.Source = Icons.Get(key);
        }
    }
}

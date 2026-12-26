using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

[assembly: AssemblyTitle("Ring Menu")]
[assembly: AssemblyProduct("Ring Menu")]
[assembly: AssemblyVersion("2.5.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace RingMenu
{
    class App : Application
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "RingMenu";
        const int HotkeyId = 1;

        public static App Now;           // there is only ever one
        public Config Config;
        public bool Quitting, HotkeyActive;
        HwndSource messages;
        RingWindow ring;
        MouseTrigger mouse;
        Editor editor;
        WF.NotifyIcon tray;
        Action balloonClick;
        public Updater Updates;
        public Sync Sync;
        public Action RingOpened;                 // the first-time guide follows along with these two
        public Action<Shortcut> RingChose;
        public bool Practising;                   // choosing a slice does nothing, while the guide shows how it works
        public Release RestartInto;      // set when an update is in place and only waits for this process to go

        [STAThread]
        static void Main(string[] args)
        {
            string shared = SharedRing.FromArguments(args);     // Windows started this to open a ring someone shared
            using (Mutex one = new Mutex(false, @"Local\RingMenu.Running"))
            using (EventWaitHandle wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\RingMenu.OpenEditor"))
            {
                bool first;
                try { first = one.WaitOne(Updater.TakingOver ? 15000 : 0); }
                catch (AbandonedMutexException) { first = true; }   // the last one ended without letting go
                if (!first) { if (shared != null) SharedRing.Leave(shared); wake.Set(); return; }   // already running: show its editor instead
                App app = Now = new App();
                app.opening = shared;
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                RegisteredWaitHandle waiting = ThreadPool.RegisterWaitForSingleObject(wake, delegate { app.Dispatcher.BeginInvoke((Action)delegate { app.Woken(); }); }, null, -1, false);
                app.Run();
                waiting.Unregister(null);
                one.ReleaseMutex();
                if (app.RestartInto != null) Updater.HandOver(app.RestartInto);
            }
        }

        string opening;
        void Woken()
        {
            string shared = SharedRing.Collect();
            ShowEditor(null);
            if (shared != null) editor.Receive(shared);
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            bool firstRun; string problem;
            Config = Config.Load(out firstRun, out problem);
            Preload(Config.Items);
            foreach (AppRing r in Config.AppRings) Preload(r.Items);

            messages = new HwndSource(new HwndSourceParameters("RingMenu.Hotkey") { ParentWindow = new IntPtr(-3), WindowStyle = 0 });
            messages.AddHook(OnMessage);
            ring = new RingWindow(this);
            mouse = new MouseTrigger(Config.Mouse, MousePressed, delegate(int delta) { Dispatcher.BeginInvoke(DispatcherPriority.Send, (Action)delegate { ring.Scroll(delta); }); });
            Updates = new Updater(this);
            BuildTray();
            ResumeHotkey();
            // If the folder was moved, keep the startup entry pointing at this copy.
            if (StartsWithWindows) StartsWithWindows = true;
            SharedRing.Register();
            SharedRing.Collect();        // left over from a copy that ended early
            Sync = new Sync(this);
            Clips.Follow(Config, messages.Handle);
            Timers.Changed += UpdateTrayText;

            if (firstRun) Save();
            if (problem != null) Notify(problem);
            if (!HotkeyActive) { Notify(Config.HotkeyText + " is used by another app. Pick another hotkey in Settings."); ShowEditor(null); }
            else if (firstRun) ShowGuide();
            if (opening != null) { ShowEditor(null); editor.Receive(opening); }
            Updates.Arrived();
            Updates.Start();
        }
        static void Preload(List<Shortcut> items)
        {
            foreach (Shortcut s in items) { if (s.IconKey != null) Icons.Get(s.IconKey); if (s.Items != null) Preload(s.Items); }
        }

        IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY)
            {
                handled = true;
                Toggle(delegate { return Native.IsDown(Config.Vk); }, RingWindow.TapMs);
            }
            else if (msg == 0x031D) Clips.Updated();       // WM_CLIPBOARDUPDATE
            return IntPtr.Zero;
        }
        void Toggle(Func<bool> stillHeld, int minHoldMs)
        {
            if (ring.IsOpen) ring.CloseRing(true); else ring.OpenRing(stillHeld, minHoldMs);
        }

        // ---- Mouse ----

        // The middle button has already been held for a moment by the time this runs, so it needs no further wait.
        void MousePressed()
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Send, (Action)delegate
            { Toggle(delegate { return mouse.Held; }, mouse.Mode == MouseTrigger.Middle ? 0 : RingWindow.TapMs); });
        }
        public void SetMouse(string mode)
        {
            Config.Mouse = mode;
            mouse.Mode = mode;
            Save();
        }
        public void WheelToRing(bool on) { mouse.TakeWheel = on; }

        // ---- Hotkey ----

        bool Register(int mods, int vk) { return Native.RegisterHotKey(messages.Handle, HotkeyId, (uint)mods | Native.MOD_NOREPEAT, (uint)vk); }
        public void SuspendHotkey() { if (HotkeyActive) { Native.UnregisterHotKey(messages.Handle, HotkeyId); HotkeyActive = false; } }
        public void ResumeHotkey() { if (!HotkeyActive) HotkeyActive = Register(Config.Mods, Config.Vk); UpdateTrayText(); }
        public bool TrySetHotkey(int mods, int vk)
        {
            SuspendHotkey();
            if (!Register(mods, vk)) return false;
            HotkeyActive = true;
            Config.Mods = mods; Config.Vk = vk;
            Save();
            return true;
        }

        // ---- Launching ----

        /// Waits for Alt/Ctrl/Shift/Win to come up first, so they don't leak into what is being opened.
        /// Keys and text are only sent once the window they are meant for is really in front.
        public void Launch(Shortcut s, IntPtr target)
        {
            DateTime limit = DateTime.UtcNow.AddSeconds(1.5);
            bool paste = s.Kind == Kind.Clip && target != IntPtr.Zero;      // with nowhere to paste, it is only copied
            DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
            t.Tick += delegate
            {
                bool late = DateTime.UtcNow >= limit, there = target != IntPtr.Zero && Native.GetForegroundWindow() == target, inFront = there || !s.NeedsWindow;
                if (!late && (Native.ModifiersDown() || !inFront || (paste && !there))) return;
                t.Stop();
                if (!inFront || (s.NeedsWindow && Native.ModifiersDown())) { Notify(Title(s.Name) + " wasn't sent, because the window you were in is no longer in front."); return; }
                LaunchNow(s, paste && (!there || Native.ModifiersDown()) ? IntPtr.Zero : target);
            };
            t.Start();
        }
        public void LaunchNow(Shortcut s, IntPtr target)
        {
            try { s.Launch(target); } catch (Exception ex) { Failed(s.Name, ex); }
        }
        static string Title(string name) { return name == "" ? "This shortcut" : name.Length > 40 ? name.Substring(0, 40) + "\u2026" : name; }
        public void Failed(string name, Exception ex)
        {
            System.ComponentModel.Win32Exception w = ex as System.ComponentModel.Win32Exception;
            if (w != null && w.NativeErrorCode == 1223) return;   // the user said no to the admin prompt
            Notify(Title(name) + " didn't work. " + ex.Message);
        }

        public void Save()
        {
            try { Config.Save(); }
            catch (Exception ex) { Notify("Your changes couldn't be saved. " + ex.Message); }
            Clips.Follow(Config, messages.Handle);
        }
        /// Puts other rings in place of the ones there are: from a backup, or from the PC this one syncs with.
        public void Replace(Config other, bool everything)
        {
            bool reopen = editor != null;
            if (reopen) editor.Window.Close();
            if (everything) SuspendHotkey();
            Config.Adopt(other, everything);
            if (everything) { mouse.Mode = Config.Mouse; ResumeHotkey(); }
            foreach (Shortcut s in Config.AllShortcuts()) if (s.IconKey != null) Icons.Get(s.IconKey);
            Save();
            if (reopen) ShowEditor(null);
        }

        /// Opens the editor, on a given shortcut if there is one.
        public void ShowEditor(Shortcut select)
        {
            if (editor == null)
            {
                editor = new Editor(this);
                editor.Window.Closed += delegate { editor = null; };
                editor.Window.Show();
            }
            if (editor.Window.WindowState == WindowState.Minimized) editor.Window.WindowState = WindowState.Normal;
            editor.Window.Activate();
            if (select != null) editor.Reveal(select);
        }
        /// Opens the settings at one of their headings, such as "Updates".
        public void ShowSettings(string part) { ShowEditor(null); editor.ShowSettings(part); }
        public void ShowGuide() { ShowEditor(null); editor.ShowGuide(); }
        /// Nobody is choosing or editing anything right now.
        public bool Free { get { return !ring.IsOpen && editor == null; } }
        /// And nothing would be lost by restarting.
        public bool Quiet { get { return Free && !Timers.Any; } }

        // ---- Tray ----

        void BuildTray()
        {
            tray = new WF.NotifyIcon();
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                tray.Icon = new Icon(s, WF.SystemInformation.SmallIconSize);
            WF.ContextMenuStrip menu = new WF.ContextMenuStrip();
            menu.Items.Add("Edit shortcuts", null, delegate { ShowEditor(null); });
            WF.ToolStripMenuItem auto = new WF.ToolStripMenuItem("Start with Windows");
            auto.Click += delegate { StartsWithWindows = !StartsWithWindows; };
            menu.Items.Add(auto);
            WF.ToolStripMenuItem update = new WF.ToolStripMenuItem();
            update.Click += delegate { ShowSettings("Updates"); if (Updates.Found == null) Updates.Check(true); };
            menu.Items.Add(update);
            menu.Items.Add("Send feedback", null, delegate { SendFeedback(); });
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add("Quit", null, delegate { Quit(); });
            menu.Opening += delegate { auto.Checked = StartsWithWindows; update.Text = Updates.Found == null ? "Check for updates" : "Update to version " + Updates.Found.Version; };
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object s, WF.MouseEventArgs e) { if (e.Button == WF.MouseButtons.Left) ShowEditor(null); };
            tray.BalloonTipClicked += delegate { if (balloonClick != null) balloonClick(); };
            tray.Visible = true;
            UpdateTrayText();
        }
        // ---- The site's pages ----

        /// Opens the form in the browser. The version travels after the #, where the person can see it before sending anything.
        public static void SendFeedback()
        {
            Version w = Environment.OSVersion.Version;
            OpenPage("feedback/#v=" + Updater.Short(Updater.Current) + "&os=" + Uri.EscapeDataString("Windows " + (w.Build >= 22000 ? "11" : "10") + " (" + w.Build + ")"));
        }
        public static void OpenGallery() { OpenPage("rings/"); }
        static void OpenPage(string page)
        {
            try { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Updater.Site + page) { UseShellExecute = true })) { } }
            catch (Exception ex) { MessageBox.Show("Your browser couldn't be opened. " + ex.Message, "Ring Menu"); }
        }

        void UpdateTrayText() { if (tray != null) tray.Text = "Ring Menu (" + (Timers.Soonest ?? Config.HotkeyText) + ")"; }
        public void Notify(string text) { Notify(text, null); }
        public void Notify(string text, Action click) { balloonClick = click; tray.ShowBalloonTip(5000, "Ring Menu", text, WF.ToolTipIcon.None); }

        public void Quit()
        {
            Quitting = true;
            if (editor != null) editor.Window.Close();
            tray.Visible = false;
            tray.Dispose();
            Shutdown();
        }

        // ---- Start with Windows (per-user, no admin rights needed) ----

        public bool StartsWithWindows
        {
            get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(RunName) != null; }
            set
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                        if (value) k.SetValue(RunName, "\"" + Assembly.GetExecutingAssembly().Location + "\"");
                        else k.DeleteValue(RunName, false);
                }
                catch (Exception ex) { Notify("The startup setting couldn't be changed. " + ex.Message); }
            }
        }
    }
}

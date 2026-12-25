using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Threading;

namespace RingMenu
{
    /// What the site says about its newest version. tools/release.mjs writes and signs it.
    [DataContract]
    #pragma warning disable 649   // the fields are filled in by the reader
    class Release
    {
        [DataMember(Name = "version")] public string Version;
        [DataMember(Name = "size")] public int Size;
        [DataMember(Name = "sha256")] public string Sha256;
        [DataMember(Name = "notes")] public List<string> Notes;
        [DataMember(Name = "signature")] public string Signature;

        public Version Number { get { return Updater.Plain(new Version(Version)); } }
        public string News { get { return Notes == null ? "" : string.Join("\n", Notes); } }

        /// Only the holder of the private key can make a release this accepts, whatever happens to the site.
        public static Release Read(byte[] json, string key)
        {
            Release r;
            using (MemoryStream m = new MemoryStream(json)) r = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(m);
            List<string> signed = new List<string> { "RingMenu", r.Version, r.Size.ToString(System.Globalization.CultureInfo.InvariantCulture), r.Sha256 };
            signed.AddRange(r.Notes ?? new List<string>());
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                rsa.PersistKeyInCsp = false;
                rsa.FromXmlString(key);
                if (!rsa.VerifyData(Encoding.UTF8.GetBytes(string.Join("\n", signed)), Convert.FromBase64String(r.Signature ?? ""), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                    throw new InvalidDataException("The update isn't signed by Ring Menu's maker.");
            }
            return r;
        }
    }

    /// Looks for a newer version once a day, then installs it while nobody is using the ring, or says that it is there.
    class Updater
    {
        public const string Auto = "auto", Ask = "ask", Off = "off";
        public static readonly string[] Modes = { Auto, Ask, Off };
        public const string Site = "https://ring-menu.vercel.app/";
        const string Key = "<RSAKeyValue><Modulus>tRqX9N6bRtZkRzWBpAXEAPG/zr36mRTNOsNoJ7l8Mnz3Z2nfEXMUyHVbhpM/ePp/6XD5qTsqKUr2z+WsZ7Ufp1cCIbEV0vNsCuyBDGlEk4p9yN/nXAb/+QayylrjKLtVzehBrLe0031MGqLtwKu9fWWbToTZfVEfXvZNBhTHh9ghQdrs78aKOQgsg2aiWOLfPL9Xt7Bcu3zQyOFAdcrYQJtbt71nBUPFluO3ddS2JIkpJWsj4AQ8u/fcv7coIT+yCakf7lxBkvkyhoupKlrHUYRh58j6t0xaSbo5mhsare2EbrC1ODRYq+bsRq2hx+JmKaH5VgochNkUtdMtUI/UNLd1BV/K39gVcirw2QFFek9yZ9S+J35KqyJlC0P+JiwFWm7bv4DKvd32AVbehoBn7iQ3/rxLhnHiBX37Vw1glwSIjU73Y2pa+IVwXTi/rvPzcOLgfcMs0M5IhSlBbo7FARFzEWFmOBIDvYgEOOvrZQIyrQuDVBixp747uI2cGg5d</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
        const string NewsVar = "RINGMENU_UPDATED", FailedVar = "RINGMENU_UPDATE_FAILED", StartedEvent = @"Local\RingMenu.Updated";
        const int MaxBytes = 32 * 1024 * 1024;

        public static readonly string Exe = Assembly.GetExecutingAssembly().Location;
        static string Fresh { get { return Exe + ".new"; } }
        static string Old { get { return Exe + ".old"; } }

        readonly App app;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        DateTime nextCheck = DateTime.UtcNow.AddSeconds(15);
        bool busy, downloaded, wanted;
        string told;

        public Release Found;              // a newer version, once one is known
        public string Status = "";
        public event Action Changed;

        public Updater(App app) { this.app = app; timer.Tick += delegate { Tick(); }; }
        public void Start() { timer.Start(); }

        public static Version Plain(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }
        public static string Short(Version v) { return v.Build > 0 ? v.ToString(3) : v.ToString(2); }
        public static Version Current { get { return Plain(Assembly.GetExecutingAssembly().GetName().Version); } }

        void Say(string status) { Status = status; if (Changed != null) Changed(); }

        void Tick()
        {
            if (busy) return;
            if (app.Config.Updates == Auto && downloaded && app.Quiet && IdleSeconds() >= 30) { Install(); return; }
            if (app.Config.Updates != Off && DateTime.UtcNow >= nextCheck) Check(false);
        }

        // ---- Looking ----

        public void Check(bool byHand)
        {
            if (busy) return;
            busy = true;
            nextCheck = DateTime.UtcNow.AddHours(24);
            if (byHand) Say("Checking for updates");
            ThreadPool.QueueUserWorkItem(delegate
            {
                Release r = null; Exception error = null;
                try { r = Release.Read(Download(Site + "update.json", 64 * 1024), Key); }
                catch (Exception ex) { error = ex; }
                app.Dispatcher.BeginInvoke((Action)delegate
                {
                    busy = false;
                    if (error != null)
                    {
                        nextCheck = DateTime.UtcNow.AddHours(1);
                        if (byHand) Say(error is WebException ? "Couldn't reach the update site. Check your connection and try again." : "The update couldn't be checked. " + error.Message);
                        return;
                    }
                    if (r.Number <= Current) { if (!downloaded) Found = null; Say(byHand ? "You have the newest version." : ""); return; }
                    if (!byHand && r.Version == app.Config.SkipUpdate) return;      // it wouldn't start here last time
                    if (Found == null || Found.Version != r.Version) downloaded = false;
                    Found = r;
                    Say("Version " + r.Version + " is ready.");
                    if (app.Config.Updates == Auto && CanReplace()) { if (!downloaded) Fetch(false); }
                    else if (!byHand && told != r.Version) { told = r.Version; app.Notify("Version " + r.Version + " is ready. Click to see what's new.", delegate { app.ShowSettings("Updates"); }); }
                });
            });
        }

        // ---- Fetching ----

        void Fetch(bool installNow)
        {
            wanted |= installNow;
            if (busy) return;
            busy = true;
            Release r = Found;
            if (installNow) Say("Downloading version " + r.Version);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string problem = null;
                try
                {
                    byte[] exe = Download(Site + "download/RingMenu.exe", MaxBytes);
                    using (SHA256 h = SHA256.Create())
                        if (exe.Length != r.Size || !string.Equals(BitConverter.ToString(h.ComputeHash(exe)).Replace("-", ""), r.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("The download doesn't match the signed version.");
                    File.WriteAllBytes(Fresh, exe);
                    if (Plain(AssemblyName.GetAssemblyName(Fresh).Version) != r.Number) throw new InvalidDataException("The download is a different version.");
                }
                catch (Exception ex) { problem = ex.Message; Remove(Fresh); }
                app.Dispatcher.BeginInvoke((Action)delegate
                {
                    bool now = wanted;
                    busy = wanted = false;
                    if (problem != null) { nextCheck = DateTime.UtcNow.AddHours(1); Say("The update didn't download. " + problem); return; }
                    downloaded = true;
                    if (now) Install(); else Say("Version " + r.Version + " is ready.");
                });
            });
        }

        static byte[] Download(string url, int limit)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = 15000; req.ReadWriteTimeout = 15000; req.UserAgent = "RingMenu";
            using (WebResponse res = req.GetResponse())
            using (Stream s = res.GetResponseStream())
            using (MemoryStream m = new MemoryStream())
            {
                byte[] buf = new byte[16384]; int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) { m.Write(buf, 0, n); if (m.Length > limit) throw new InvalidDataException("The file is too large."); }
                return m.ToArray();
            }
        }

        // ---- Installing ----

        /// The user asked for it: fetch it if needed, then restart into it.
        public void UpdateNow()
        {
            if (Found == null) return;
            if (!CanReplace()) { Process.Start(new ProcessStartInfo(Site + "#download") { UseShellExecute = true }); return; }
            app.Config.SkipUpdate = null;
            if (downloaded) Install(); else Fetch(true);
        }

        static bool CanReplace() { return Config.CanWrite(Path.GetDirectoryName(Exe)); }

        // A running exe can be renamed but not overwritten, so this one steps aside for the new one.
        void Install()
        {
            try
            {
                Remove(Old);
                File.Move(Exe, Old);
                try { File.Move(Fresh, Exe); }
                catch { File.Move(Old, Exe); throw; }
            }
            catch (Exception ex)
            {
                downloaded = false; nextCheck = DateTime.UtcNow.AddHours(1);
                Say("The update couldn't be installed. " + ex.Message);
                return;
            }
            app.RestartInto = Found;
            app.Quit();
        }

        /// Runs in the old version after it has let go of the mouse, the hotkey and the tray. If the new one doesn't come up, the old one returns.
        public static void HandOver(Release r)
        {
            bool made;
            using (EventWaitHandle started = new EventWaitHandle(false, EventResetMode.ManualReset, StartedEvent, out made))
            {
                started.Reset();
                Process p = null;
                try
                {
                    p = Run(NewsVar, r.News == "" ? "-" : r.News);
                    for (int i = 0; i < 100 && !p.HasExited; i++) if (started.WaitOne(200)) return;
                }
                catch (Exception) { }
                try { if (p != null && !p.HasExited) { p.Kill(); p.WaitForExit(3000); } } catch (Exception) { }
            }
            try { Retry(delegate { File.Delete(Exe); }); Retry(delegate { File.Move(Old, Exe); }); Run(FailedVar, r.Version); }
            catch (Exception) { }
        }
        static Process Run(string name, string value)
        {
            ProcessStartInfo i = new ProcessStartInfo(Exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(Exe) };
            i.EnvironmentVariables[name] = value;
            return Process.Start(i);
        }

        /// True when an update started this process, so the one before it may still be closing.
        public static bool TakingOver { get { return Environment.GetEnvironmentVariable(NewsVar) != null || Environment.GetEnvironmentVariable(FailedVar) != null; } }

        /// Called once everything works: tells the old version it can go, and the user what happened.
        public void Arrived()
        {
            string news = Environment.GetEnvironmentVariable(NewsVar), failed = Environment.GetEnvironmentVariable(FailedVar);
            Environment.SetEnvironmentVariable(NewsVar, null); Environment.SetEnvironmentVariable(FailedVar, null);    // not for the apps the ring opens
            if (news != null)
            {
                EventWaitHandle started;
                if (EventWaitHandle.TryOpenExisting(StartedEvent, out started)) using (started) started.Set();
                app.Notify("Updated to version " + Short(Current) + "." + (news == "-" ? "" : "\n" + news), null);
            }
            else if (failed != null)
            {
                app.Config.SkipUpdate = failed; app.Save();
                app.Notify("Version " + failed + " didn't start on this PC, so version " + Short(Current) + " is back.", null);
            }
            DispatcherTimer tidy = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            tidy.Tick += delegate { tidy.Stop(); Remove(Old); if (!busy && !downloaded) Remove(Fresh); };
            tidy.Start();
        }

        static void Remove(string file) { try { File.Delete(file); } catch (Exception) { } }
        static void Retry(Action a)
        {
            for (int i = 1; ; i++) try { a(); return; } catch (Exception) { if (i == 20) throw; Thread.Sleep(150); }
        }

        [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput i);
        static double IdleSeconds()
        {
            LastInput i = new LastInput { Size = 8 };
            return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.Time) / 1000.0 : 0;
        }
    }
}

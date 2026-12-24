using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RingMenu
{
    /// Loads icons off the UI thread and remembers them. Changed fires on the UI thread.
    static class Icons
    {
        static readonly ConcurrentDictionary<string, ImageSource> cache = new ConcurrentDictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        static readonly ConcurrentDictionary<string, bool> asked = new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        static readonly BlockingCollection<string> queue = new BlockingCollection<string>();
        public static event Action<string> Changed;

        static Icons()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Thread t = new Thread(Work);
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);   // shell icon handlers expect this
            t.Start();
        }

        /// The icon if it is ready, otherwise null (and it starts loading).
        public static ImageSource Get(string target)
        {
            if (string.IsNullOrEmpty(target)) return null;
            ImageSource img;
            if (cache.TryGetValue(target, out img)) return img;
            if (asked.TryAdd(target, true))
            {
                if (Shortcut.Web(target) != null) ThreadPool.QueueUserWorkItem(delegate { Done(target, SiteIcon(target)); });
                else queue.Add(target);
            }
            return null;
        }

        static void Work()
        {
            foreach (string t in queue.GetConsumingEnumerable())
                Done(t, t.StartsWith(Picture) ? Load(t.Substring(Picture.Length))
                    : t.StartsWith(Thumbnail) ? Native.ShellIcon(t.Substring(Thumbnail.Length), 96, true)
                    : Native.ShellIcon(Environment.ExpandEnvironmentVariables(t.Trim().Trim('"')), 64));
        }

        public const string Picture = "img:", Thumbnail = "thumb:";
        static readonly string[] pictureTypes = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".ico" };

        /// Turns a file the user picked into an icon key. Pictures are copied, so moving the original is harmless.
        public static string Import(string file)
        {
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (!pictureTypes.Contains(ext)) return file;
            string dir = Path.Combine(Config.Folder, "icons"), copy = Path.Combine(dir, "my-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ext);
            Directory.CreateDirectory(dir);
            File.Copy(file, copy);
            return Picture + Path.GetFileName(copy);     // relative, so the folder can still be moved
        }
        static ImageSource Load(string file)
        {
            try { return Best(File.ReadAllBytes(Path.Combine(Config.Folder, "icons", file)), 1); } catch { return null; }
        }

        static void Done(string target, ImageSource img)
        {
            if (img == null) return;
            cache[target] = img;
            Application app = Application.Current;
            if (app != null) app.Dispatcher.BeginInvoke((Action)delegate { if (Changed != null) Changed(target); });
        }

        // The sharpest picture in the file, or null if they are all narrower than minWidth.
        static ImageSource Best(byte[] data, int minWidth)
        {
            BitmapDecoder dec = BitmapDecoder.Create(new MemoryStream(data), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            BitmapFrame best = dec.Frames.OrderByDescending(delegate(BitmapFrame f) { return f.PixelWidth; }).First();
            if (best.PixelWidth < minWidth) return null;
            double k = Math.Min(1, 256.0 / Math.Max(best.PixelWidth, best.PixelHeight));
            BitmapSource copy = new FormatConvertedBitmap(best, PixelFormats.Pbgra32, null, 0);
            if (k < 1) copy = new TransformedBitmap(copy, new ScaleTransform(k, k));
            copy = new CachedBitmap(copy, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            copy.Freeze();
            return copy;
        }

        // Asks the site itself (no third-party icon service), then keeps a copy on disk.
        static ImageSource SiteIcon(string url)
        {
            try
            {
                Uri u = Shortcut.Web(url);
                string dir = Path.Combine(Config.Folder, "icons");
                string file = Path.Combine(dir, string.Concat(u.Host.Where(delegate(char c) { return char.IsLetterOrDigit(c) || c == '.' || c == '-'; })) + ".ico");
                byte[] data;
                if (File.Exists(file)) data = File.ReadAllBytes(file);
                else
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(new Uri(u, "/favicon.ico"));
                    req.Timeout = 8000; req.ReadWriteTimeout = 8000;
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
                    using (WebResponse res = req.GetResponse())
                    using (Stream s = res.GetResponseStream())
                    using (MemoryStream m = new MemoryStream())
                    {
                        byte[] buf = new byte[8192]; int n;
                        while ((n = s.Read(buf, 0, buf.Length)) > 0)
                        {
                            m.Write(buf, 0, n);
                            if (m.Length > 1024 * 1024) return null;
                        }
                        data = m.ToArray();
                    }
                }
                ImageSource img = Best(data, 32);     // a blurry icon looks worse than a letter
                if (img != null && !File.Exists(file)) { Directory.CreateDirectory(dir); File.WriteAllBytes(file, data); }
                return img;
            }
            catch { return null; }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace RingMenu
{
    class Song { public string Title, Artist; public bool Playing; public ImageSource Cover; }

    /// What is playing, whichever app plays it. Windows keeps track of this from Windows 10 version 1809 on; before that there are just the buttons.
    static class Music
    {
        /// The last answer; null when nothing is playing.
        public static Song Now;
        static int reading;
        static string coverOf;
        static ImageSource cover;

        public static List<Shortcut> Ring()
        {
            bool playing = Now != null && Now.Playing;
            return new List<Shortcut>
            {
                new Shortcut(playing ? "Pause" : "Play", "action:playpause") { Icon = playing ? "glyph:E769" : "glyph:E768" },
                new Shortcut("Next track", "action:next"), new Shortcut("Mute", "action:mute"), new Shortcut("Previous track", "action:previous")
            };
        }

        /// Asks again, away from the UI. changed is called back on it.
        public static void Refresh(Action changed)
        {
            if (Interlocked.Exchange(ref reading, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Song s = null;
                try { s = Read(); } catch (Exception) { }       // an older Windows, or a player that doesn't answer
                Interlocked.Exchange(ref reading, 0);
                Jobs.Tell(delegate { Now = s; changed(); });
            });
        }

        static T Wait<T>(IAsyncOperation<T> o) where T : class
        {
            for (int i = 0; i < 200 && o.Status == AsyncStatus.Started; i++) Thread.Sleep(10);
            return o.Status == AsyncStatus.Completed ? o.GetResults() : null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]      // so an older Windows fails inside the try above
        static Song Read()
        {
            GlobalSystemMediaTransportControlsSessionManager all = Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            GlobalSystemMediaTransportControlsSession one = all == null ? null : all.GetCurrentSession();
            GlobalSystemMediaTransportControlsSessionMediaProperties p = one == null ? null : Wait(one.TryGetMediaPropertiesAsync());
            if (p == null || string.IsNullOrWhiteSpace(p.Title)) return null;
            string key = p.Title + "\n" + p.Artist;
            if (key != coverOf || cover == null)        // some players send the picture a moment after the title
            {
                cover = null;
                try { if (p.Thumbnail != null) cover = Picture(p.Thumbnail); } catch (Exception) { }
                coverOf = key;
            }
            return new Song { Title = p.Title.Trim(), Artist = (p.Artist ?? "").Trim(), Playing = one.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing, Cover = cover };
        }
        static ImageSource Picture(IRandomAccessStreamReference from)
        {
            byte[] data;
            using (IRandomAccessStreamWithContentType s = Wait(from.OpenReadAsync()))
            using (DataReader r = new DataReader(s))
            {
                if (s.Size > 8 * 1024 * 1024) return null;
                DataReaderLoadOperation load = r.LoadAsync((uint)s.Size);
                for (int i = 0; i < 200 && load.Status == AsyncStatus.Started; i++) Thread.Sleep(10);
                if (load.Status != AsyncStatus.Completed) return null;
                data = new byte[r.UnconsumedBufferLength];
                r.ReadBytes(data);
            }
            BitmapImage b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.DecodePixelHeight = 220;
            b.StreamSource = new MemoryStream(data);
            b.EndInit();
            b.Freeze();
            return b;
        }
    }
}

using System;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RingMenu
{
    // Win32 and COM calls live in this class; the rest of it is in Desktop.cs.
    static partial class Native
    {
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_NOREPEAT = 0x4000;

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] struct BITMAP
        { public int Type, Width, Height, WidthBytes; public ushort Planes, BitsPixel; public IntPtr Bits; }
        [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO
        {
            public int Size, Width, Height; public ushort Planes, BitCount;
            public uint Compression, SizeImage; public int XPels, YPels; public uint ClrUsed, ClrImportant, Colors;
        }

        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool LockWorkStation();
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int size, out BITMAP bmp);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint start, uint lines, byte[] bits, ref BITMAPINFO bi, uint usage);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        [return: MarshalAs(UnmanagedType.Interface)]
        static extern object SHCreateItemFromParsingName(string path, IntPtr bindCtx, [In] ref Guid iid);

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr hbitmap); }

        public static bool IsDown(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        public static bool ModifiersDown()
        {
            return IsDown(0x10) || IsDown(0x11) || IsDown(0x12) || IsDown(0x5B) || IsDown(0x5C);
        }

        /// Presses the keys in order, then releases them in reverse.
        public static void Press(params byte[] keys)
        {
            foreach (byte k in keys) keybd_event(k, 0, Extended(k), UIntPtr.Zero);
            for (int i = keys.Length - 1; i >= 0; i--) keybd_event(keys[i], 0, Extended(keys[i]) | 2, UIntPtr.Zero);
        }
        static uint Extended(byte k) { return (k == 0x5B || (k >= 0xAD && k <= 0xB3)) ? 1u : 0u; }

        /// Windows only lets the app that got the last input take focus. An empty mouse event counts as input.
        public static void TakeFocus(IntPtr hwnd)
        {
            mouse_event(0, 0, 0, 0, UIntPtr.Zero);
            SetForegroundWindow(hwnd);
        }
        [DllImport("user32.dll")] static extern void mouse_event(uint flags, int x, int y, uint data, UIntPtr extra);

        /// Keeps the ring out of Alt+Tab.
        public static void HideFromAltTab(IntPtr hwnd) { SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | 0x80); }

        public static void DarkTitleBar(IntPtr hwnd, bool dark)
        {
            int v = dark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, 20, ref v, 4);
        }

        /// The icon Explorer would show for a path or shell item. Null when there is no such item.
        public static ImageSource ShellIcon(string parsingName, int px, bool thumbnail = false)
        {
            object item = null;
            IntPtr hbmp = IntPtr.Zero;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID;
                item = SHCreateItemFromParsingName(parsingName, IntPtr.Zero, ref iid);
                SIZE s; s.cx = px; s.cy = px;
                if (((IShellItemImageFactory)item).GetImage(s, thumbnail ? 0 : 0x4, out hbmp) != 0) return null;
                return FromHBitmap(hbmp);
            }
            catch { return null; }
            finally
            {
                if (hbmp != IntPtr.Zero) DeleteObject(hbmp);
                if (item != null) Marshal.ReleaseComObject(item);
            }
        }

        // WPF's own HBITMAP import mishandles premultiplied alpha, so copy the pixels directly.
        static ImageSource FromHBitmap(IntPtr hbmp)
        {
            BITMAP b;
            if (GetObject(hbmp, Marshal.SizeOf(typeof(BITMAP)), out b) == 0) return null;
            BITMAPINFO bi = new BITMAPINFO();
            bi.Size = 40; bi.Width = b.Width; bi.Height = -Math.Abs(b.Height); bi.Planes = 1; bi.BitCount = 32;
            byte[] bits = new byte[b.Width * Math.Abs(b.Height) * 4];
            IntPtr dc = GetDC(IntPtr.Zero);
            try { if (GetDIBits(dc, hbmp, 0, (uint)Math.Abs(b.Height), bits, ref bi, 0) == 0) return null; }
            finally { ReleaseDC(IntPtr.Zero, dc); }

            bool anyAlpha = false;
            for (int i = 3; i < bits.Length; i += 4) if (bits[i] != 0) { anyAlpha = true; break; }
            if (!anyAlpha) for (int i = 3; i < bits.Length; i += 4) bits[i] = 255;

            BitmapSource src = BitmapSource.Create(b.Width, Math.Abs(b.Height), 96, 96, PixelFormats.Pbgra32, null, bits, b.Width * 4);
            src.Freeze();
            return src;
        }

        // ---- Modern folder picker (the WinForms one is the old tree view) ----
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")] class FileOpenDialog { }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr bc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem parent);
            void GetDisplayName(uint form, out IntPtr name);
        }

        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes(uint n, IntPtr specs);
            void SetFileTypeIndex(uint i);
            void GetFileTypeIndex(out uint i);
            void Advise(IntPtr events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem item);
            void SetFolder(IShellItem item);
            void GetFolder(out IShellItem item);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName(out IntPtr name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetResult(out IShellItem item);
        }

        public static string PickFolder(IntPtr owner)
        {
            IFileDialog dlg = (IFileDialog)new FileOpenDialog();
            try
            {
                uint opts;
                dlg.GetOptions(out opts);
                dlg.SetOptions(opts | 0x20 | 0x40);   // pick folders, file system only
                dlg.SetTitle("Choose a folder");
                if (dlg.Show(owner) != 0) return null;
                IShellItem item;
                dlg.GetResult(out item);
                IntPtr p;
                item.GetDisplayName(0x80058000, out p);
                string path = Marshal.PtrToStringUni(p);
                Marshal.FreeCoTaskMem(p);
                return path;
            }
            finally { Marshal.ReleaseComObject(dlg); }
        }
    }
}

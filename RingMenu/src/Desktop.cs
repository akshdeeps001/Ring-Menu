using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace RingMenu
{
    /// Which app a window belongs to. Id is what app rings are matched on.
    class AppInfo { public string Id, Name, IconKey; }

    // Windows, input, screens and sound.
    static partial class Native
    {
        // ---- Sending keys ----

        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int X, Y; public uint Data, Flags, Time; public UIntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort Vk, Scan; public uint Flags, Time; public UIntPtr Extra; }
        [StructLayout(LayoutKind.Explicit)] struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT Mouse; [FieldOffset(0)] public KEYBDINPUT Key; }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public int Type; public INPUTUNION U; }
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);

        static INPUT KeyInput(ushort vk, ushort scan, uint flags)
        {
            INPUT i = new INPUT { Type = 1 };
            i.U.Key.Vk = vk; i.U.Key.Scan = scan; i.U.Key.Flags = flags;
            return i;
        }
        static INPUT VkInput(int vk, bool up)
        {
            bool ext = (vk >= 0x21 && vk <= 0x28) || vk == 0x2D || vk == 0x2E || vk == 0x5B || vk == 0x5C || (vk >= 0xA6 && vk <= 0xB7);
            return KeyInput((ushort)vk, (ushort)MapVirtualKey((uint)vk, 0), (ext ? 1u : 0u) | (up ? 2u : 0u));
        }
        static void Send(List<INPUT> list)
        {
            if (SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT))) != list.Count)
                throw new InvalidOperationException("Windows blocked the key press. The app may be running as administrator.");
        }
        public static void SendCombo(int[] vks)
        {
            List<INPUT> l = new List<INPUT>();
            foreach (int vk in vks) l.Add(VkInput(vk, false));
            for (int i = vks.Length - 1; i >= 0; i--) l.Add(VkInput(vks[i], true));
            Send(l);
        }
        /// Types any characters, whatever the keyboard layout. A new line presses Enter.
        public static void TypeText(string text)
        {
            text = (text ?? "").Replace("\r\n", "\n");
            if (text == "") throw new InvalidOperationException("There's no text to type yet.");
            List<INPUT> l = new List<INPUT>();
            foreach (char c in text)
            {
                if (c == '\n' || c == '\t') { int vk = c == '\n' ? 0x0D : 0x09; l.Add(VkInput(vk, false)); l.Add(VkInput(vk, true)); }
                else { l.Add(KeyInput(0, c, 4)); l.Add(KeyInput(0, c, 6)); }
            }
            Send(l);
        }

        // ---- Windows and their apps ----

        delegate bool EnumProc(IntPtr hwnd, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumProc p, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder s, ref uint n);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr h, ref uint n, StringBuilder s);

        /// The windows Alt+Tab would show, most recent first, without our own.
        public static List<KeyValuePair<IntPtr, string>> OpenWindows()
        {
            List<KeyValuePair<IntPtr, string>> r = new List<KeyValuePair<IntPtr, string>>();
            uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint pid; int cloaked;
                if (!IsWindowVisible(h) || GetWindow(h, 4) != IntPtr.Zero || (GetWindowLong(h, -20) & 0x80) != 0) return true;
                if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                GetWindowThreadProcessId(h, out pid);
                StringBuilder s = new StringBuilder(300);
                if (pid == me || GetWindowText(h, s, 300) == 0 || s.ToString() == "Program Manager") return true;
                r.Add(new KeyValuePair<IntPtr, string>(h, s.ToString()));
                return true;
            }, IntPtr.Zero);
            return r;
        }

        public static AppInfo AppOf(IntPtr hwnd)
        {
            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            AppInfo a = AppOfProcess(pid);
            if (a == null || a.Id.ToLowerInvariant() != "applicationframehost.exe") return a;
            // Store apps sit inside a host window; the real app owns a child of it.
            AppInfo inner = null;
            EnumChildWindows(hwnd, delegate(IntPtr c, IntPtr l)
            {
                uint p; GetWindowThreadProcessId(c, out p);
                if (p == pid) return true;
                inner = AppOfProcess(p);
                return inner == null;
            }, IntPtr.Zero);
            return inner ?? a;
        }

        static AppInfo AppOfProcess(uint pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                uint n = 1024;
                StringBuilder path = new StringBuilder(1024), id = new StringBuilder(512);
                if (!QueryFullProcessImageName(h, 0, path, ref n)) return null;
                string exe = path.ToString();
                uint m = 512;
                bool store = GetApplicationUserModelId(h, ref m, id) == 0 && exe.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0;
                return new AppInfo { Id = Path.GetFileName(exe), Name = Shortcut.ProgramName(exe) ?? Path.GetFileNameWithoutExtension(exe), IconKey = store ? Shortcut.AppPrefix + id : exe };
            }
            finally { CloseHandle(h); }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder s, int n);
        /// The desktop and the taskbar belong to explorer.exe too, but they are not File Explorer.
        public static bool IsDesktop(IntPtr hwnd, AppInfo a)
        {
            if (!a.Id.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase)) return false;
            StringBuilder s = new StringBuilder(64);
            GetClassName(hwnd, s, 64);
            return s.ToString() != "CabinetWClass";
        }

        public static void ShowWindowInFront(IntPtr hwnd)
        {
            if (!IsWindow(hwnd)) throw new InvalidOperationException("That window has been closed.");
            if (IsIconic(hwnd)) ShowWindow(hwnd, 9);
            TakeFocus(hwnd);
        }

        // ---- Screens ----

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);

        /// Usable area of the screen under a point, in real pixels, and that screen's scaling.
        public static RECT ScreenAt(POINT p, out double dpi)
        {
            IntPtr m = MonitorFromPoint(p, 2);
            MONITORINFO i = new MONITORINFO { Size = Marshal.SizeOf(typeof(MONITORINFO)) };
            GetMonitorInfo(m, ref i);
            uint x, y;
            dpi = GetDpiForMonitor(m, 0, out x, out y) == 0 ? x / 96.0 : 1;
            return i.Work;
        }
        public static void Place(IntPtr hwnd, int x, int y, int size) { SetWindowPos(hwnd, IntPtr.Zero, x, y, size, size, 0x14); }

        // ---- Volume ----

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice { void Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            void RegisterControlChangeNotify(IntPtr n);
            void UnregisterControlChangeNotify(IntPtr n);
            void GetChannelCount(out uint n);
            void SetMasterVolumeLevel(float db, IntPtr ctx);
            void SetMasterVolumeLevelScalar(float v, IntPtr ctx);
            void GetMasterVolumeLevel(out float db);
            void GetMasterVolumeLevelScalar(out float v);
            void SetChannelVolumeLevel(uint c, float db, IntPtr ctx);
            void SetChannelVolumeLevelScalar(uint c, float v, IntPtr ctx);
            void GetChannelVolumeLevel(uint c, out float db);
            void GetChannelVolumeLevelScalar(uint c, out float v);
            void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr ctx);
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        /// Turns the sound up or down by a fraction. Returns the new level from 0 to 1, or -1 with no sound device.
        public static double ChangeVolume(double by)
        {
            try
            {
                IMMDevice d; object o; float v; bool mute;
                if (((IMMDeviceEnumerator)new DeviceEnumerator()).GetDefaultAudioEndpoint(0, 1, out d) != 0) return -1;
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                d.Activate(ref iid, 23, IntPtr.Zero, out o);
                IAudioEndpointVolume a = (IAudioEndpointVolume)o;
                a.GetMasterVolumeLevelScalar(out v);
                float n = (float)Math.Max(0, Math.Min(1, Math.Round((v + by) * 100) / 100));
                a.SetMasterVolumeLevelScalar(n, IntPtr.Zero);
                a.GetMute(out mute);
                if (mute && by > 0) a.SetMute(false, IntPtr.Zero);
                return n;
            }
            catch (Exception) { return -1; }
        }
    }
}

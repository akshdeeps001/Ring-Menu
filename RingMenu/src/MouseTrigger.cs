using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace RingMenu
{
    /// Watches one mouse button system-wide. It runs on its own thread so a busy window never makes the pointer lag.
    /// The middle button only counts once it has been held still for a moment; quick clicks and drags are handed back.
    class MouseTrigger
    {
        public const string Middle = "middle", Back = "back", Forward = "forward", CtrlRight = "ctrl-right", Off = "off";
        public static readonly string[] Modes = { Middle, Back, Forward, CtrlRight, Off };

        const int HoldMs = 200, DragPx = 8;
        const int MOVE = 0x200, WHEEL = 0x20A, RDOWN = 0x204, RUP = 0x205, MDOWN = 0x207, MUP = 0x208, XDOWN = 0x20B, XUP = 0x20C;
        static readonly UIntPtr Mine = new UIntPtr(0x52494E47);   // marks the clicks we hand back

        delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct HookData { public Native.POINT At; public uint Data, Flags, Time; public UIntPtr Extra; }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern void mouse_event(uint flags, int x, int y, uint data, UIntPtr extra);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);

        readonly HookProc proc;      // must stay referenced for as long as the hook lives
        readonly Action pressed;
        readonly Action<int> scrolled;
        DispatcherTimer hold;
        Native.POINT start, cursor;
        bool waiting;
        volatile bool held;
        volatile string mode;

        /// While true, scrolling belongs to the ring instead of the window under the pointer.
        public volatile bool TakeWheel;

        public string Mode { get { return mode; } set { mode = value; } }
        /// True while the button that opened the ring is still down.
        public bool Held { get { return held; } }

        /// Both callbacks run on the hook thread.
        public MouseTrigger(string mode, Action pressed, Action<int> scrolled)
        {
            this.scrolled = scrolled;
            this.mode = mode;
            this.pressed = pressed;
            proc = OnMouse;
            Thread t = new Thread(delegate()
            {
                hold = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(HoldMs) };
                hold.Tick += delegate { HeldLongEnough(); };
                SetWindowsHookEx(14, proc, GetModuleHandle(null), 0);
                Dispatcher.Run();
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.AboveNormal;
            t.Start();
        }

        void Press() { held = true; pressed(); }

        // Sent once the hook has returned: injecting from inside it lets the original event slip through as well.
        void HandBack(params uint[] events)
        {
            hold.Dispatcher.BeginInvoke(DispatcherPriority.Send, (Action)delegate { foreach (uint e in events) mouse_event(e, 0, 0, 0, Mine); });
        }

        void HeldLongEnough()
        {
            hold.Stop();
            if (!waiting) return;
            waiting = false;
            Native.POINT now;
            Native.GetCursorPos(out now);
            if (Math.Abs(now.X - cursor.X) + Math.Abs(now.Y - cursor.Y) > DragPx) HandBack(0x20); else Press();
        }

        IntPtr OnMouse(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                HookData d = (HookData)Marshal.PtrToStructure(l, typeof(HookData));
                if (d.Extra != Mine && Swallow((int)w, d)) return new IntPtr(1);
            }
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        bool Swallow(int msg, HookData d)
        {
            if (msg == WHEEL)
            {
                if (!TakeWheel) return false;
                scrolled((short)(d.Data >> 16));
                return true;
            }
            if (msg == MOVE)
            {
                if (waiting && Math.Abs(d.At.X - start.X) + Math.Abs(d.At.Y - start.Y) > DragPx)
                {
                    // It's a drag (panning in CAD, 3D views, maps): give the button back.
                    waiting = false; hold.Stop();
                    HandBack(0x20);
                }
                return false;
            }
            if (msg == MUP && waiting)
            {
                waiting = false; hold.Stop();
                HandBack(0x20, 0x40);
                return true;
            }
            if (held && (msg == MUP || msg == XUP || msg == RUP)) { held = false; return true; }
            if (held || waiting) return false;

            uint side = d.Data >> 16;
            if (msg == MDOWN && mode == Middle && !InFullScreenGame()) { waiting = true; start = d.At; Native.GetCursorPos(out cursor); hold.Start(); return true; }
            if ((msg == XDOWN && ((mode == Back && side == 1) || (mode == Forward && side == 2)) ||
                 msg == RDOWN && mode == CtrlRight && Native.IsDown(0x11)) && !InFullScreenGame()) { Press(); return true; }
            return false;
        }

        static bool InFullScreenGame() { int s; return SHQueryUserNotificationState(out s) == 0 && s == 3; }
    }
}
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Interop;

namespace ROBRUNRedux
{
    public class RawMouseInput : IDisposable
    {
        private const int WM_INPUT = 0x00FF;
        private const uint RID_INPUT = 0x10000003;
        private const uint RIDEV_INPUTSINK = 0x00000100;
        private const uint RIDEV_REMOVE = 0x00000001;
        private const uint RIM_TYPEMOUSE = 0;

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE
        {
            public ushort usUsagePage, usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTHEADER
        {
            public uint dwType, dwSize;
            public IntPtr hDevice, wParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWMOUSE
        {
            public ushort usFlags, usButtonFlags, usButtonData;
            public uint ulRawButtons;
            public int lLastX, lLastY;
            public uint ulExtraInformation;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUT
        {
            public RAWINPUTHEADER header;
            public RAWMOUSE mouse;
        }

        [DllImport("user32.dll")] private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] p, uint n, uint cb);
        [DllImport("user32.dll")] private static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint headerSize);

        private IntPtr _hwnd;
        private HwndSource _source;
        private int _dx, _dy;

        public void Register(IntPtr hwnd)
        {
            _hwnd = hwnd;
            var rid = new RAWINPUTDEVICE { usUsagePage = 1, usUsage = 2, dwFlags = RIDEV_INPUTSINK, hwndTarget = hwnd };
            RegisterRawInputDevices(new[] { rid }, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
            _source = HwndSource.FromHwnd(hwnd);
            _source?.AddHook(WndProc);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_INPUT)
            {
                uint size = 0, hdr = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
                GetRawInputData(lParam, RID_INPUT, IntPtr.Zero, ref size, hdr);
                if (size > 0)
                {
                    IntPtr buf = Marshal.AllocHGlobal((int)size);
                    try
                    {
                        if (GetRawInputData(lParam, RID_INPUT, buf, ref size, hdr) == size)
                        {
                            var raw = Marshal.PtrToStructure<RAWINPUT>(buf);
                            if (raw.header.dwType == RIM_TYPEMOUSE)
                            {
                                Interlocked.Add(ref _dx, raw.mouse.lLastX);
                                Interlocked.Add(ref _dy, raw.mouse.lLastY);
                            }
                        }
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
                handled = true;
            }
            return IntPtr.Zero;
        }

        public void ConsumeDelta(out int dx, out int dy)
        {
            dx = Interlocked.Exchange(ref _dx, 0);
            dy = Interlocked.Exchange(ref _dy, 0);
        }

        public void Dispose()
        {
            if (_source != null) { _source.RemoveHook(WndProc); _source = null; }
            if (_hwnd != IntPtr.Zero)
            {
                var rid = new RAWINPUTDEVICE { usUsagePage = 1, usUsage = 2, dwFlags = RIDEV_REMOVE, hwndTarget = IntPtr.Zero };
                RegisterRawInputDevices(new[] { rid }, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
                _hwnd = IntPtr.Zero;
            }
        }
    }
}

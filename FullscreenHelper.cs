using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ROBRUNRedux
{
    public class FullscreenHelper
    {
        private const int GWL_STYLE = -16;
        private const int WS_CAPTION = 0x00C00000;
        private const int WS_THICKFRAME = 0x00040000;
        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int WS_VISIBLE = 0x10000000;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint MONITOR_DEFAULTTONEAREST = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        private static readonly string[] ProcessNames =
        {
            "ROBRUN", "RobRun", "ROBRUN-Win64-Shipping", "ROBRUNClient"
        };

        private DateTime _lastCheck = DateTime.MinValue;

        public void EnableFullscreenOptimizationsForGame()
        {
            try
            {
                foreach (var name in ProcessNames)
                {
                    foreach (var p in Process.GetProcessesByName(name))
                    {
                        try
                        {
                            string? path = p.MainModule?.FileName;
                            if (!string.IsNullOrEmpty(path))
                                CleanFsoRegistry(path);
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private static void CleanFsoRegistry(string exePath)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", true);
                if (key == null) return;

                string? val = key.GetValue(exePath) as string;
                if (string.IsNullOrEmpty(val)) return;

                var parts = val.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var filtered = parts
                    .Where(p => !p.Contains("DISABLEDXMAXIMIZEDWINDOWEDMODE", StringComparison.OrdinalIgnoreCase))
                    .ToArray();

                if (filtered.Length == 0)
                    key.DeleteValue(exePath, false);
                else
                    key.SetValue(exePath, string.Join(' ', filtered));
            }
            catch { }
        }

        public void EnsureBorderlessFullscreen()
        {
            if ((DateTime.UtcNow - _lastCheck).TotalMilliseconds < 500) return;
            _lastCheck = DateTime.UtcNow;

            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return;

            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0) return;

            bool isGame = false;
            try
            {
                var proc = Process.GetProcessById((int)pid);
                foreach (var n in ProcessNames)
                {
                    if (proc.ProcessName.Equals(n, StringComparison.OrdinalIgnoreCase))
                    {
                        isGame = true;
                        break;
                    }
                }
            }
            catch { }

            if (!isGame) return;

            IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            if (monitor == IntPtr.Zero) return;

            var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(monitor, ref mi)) return;

            int style = GetWindowLong(hwnd, GWL_STYLE);
            int newStyle = (style & ~(WS_CAPTION | WS_THICKFRAME)) | WS_POPUP | WS_VISIBLE;

            if (newStyle != style)
                SetWindowLong(hwnd, GWL_STYLE, newStyle);

            SetWindowPos(hwnd, IntPtr.Zero,
                mi.rcMonitor.Left, mi.rcMonitor.Top,
                mi.rcMonitor.Right - mi.rcMonitor.Left,
                mi.rcMonitor.Bottom - mi.rcMonitor.Top,
                SWP_FRAMECHANGED | SWP_SHOWWINDOW | SWP_NOACTIVATE);
        }
    }
}

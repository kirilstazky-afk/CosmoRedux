using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ROBRUNRedux
{
    public class GameDetector
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        private static readonly string[] ProcessNames =
        {
            "ROBRUN", "RobRun", "ROBRUN-Win64-Shipping", "ROBRUNClient"
        };

        public bool IsGameForeground() => GetGameWindowHandle() != IntPtr.Zero;

        public IntPtr GetGameWindowHandle()
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return IntPtr.Zero;

            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0) return IntPtr.Zero;

            try
            {
                var proc = Process.GetProcessById((int)pid);
                foreach (var name in ProcessNames)
                {
                    if (proc.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase))
                        return hwnd;
                }
            }
            catch { }

            return IntPtr.Zero;
        }
    }
}

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ROBRUNRedux
{
    public class GameDetector
    {
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

        private static readonly string[] ProcessNames =
        {
            "ROBRUN", "RobRun", "ROBRUN-Win64-Shipping", "ROBRUNClient", "RobRunClient"
        };

        public bool IsGameForeground() => GetGameWindowHandle() != IntPtr.Zero;

        public IntPtr GetGameWindowHandle()
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return IntPtr.Zero;

            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid != 0)
            {
                try
                {
                    var proc = Process.GetProcessById((int)pid);
                    foreach (var name in ProcessNames)
                    {
                        if (proc.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase))
                            return hwnd;
                    }
                    if (proc.ProcessName.IndexOf("ROBRUN", StringComparison.OrdinalIgnoreCase) >= 0)
                        return hwnd;
                }
                catch { }
            }

            try
            {
                var sb = new StringBuilder(256);
                GetWindowText(hwnd, sb, sb.Capacity);
                string title = sb.ToString();
                if (title.IndexOf("ROB RUN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("ROBRUN", StringComparison.OrdinalIgnoreCase) >= 0)
                    return hwnd;
            }
            catch { }

            return IntPtr.Zero;
        }
    }
}

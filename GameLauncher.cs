using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace ROBRUNRedux
{
    public static class GameLauncher
    {
        private static readonly string[] ProcessNames =
        {
            "ROBRUN", "RobRun", "ROBRUN-Win64-Shipping", "ROBRUNClient", "RobRunClient"
        };

        public static bool IsRunning()
        {
            foreach (var n in ProcessNames)
                if (Process.GetProcessesByName(n).Length > 0) return true;
            return false;
        }

        public static void TryFocusRunning()
        {
            foreach (var n in ProcessNames)
            {
                var p = Process.GetProcessesByName(n).FirstOrDefault();
                if (p != null)
                {
                    try
                    {
                        var h = p.MainWindowHandle;
                        if (h != IntPtr.Zero)
                        {
                            ShowWindow(h, 9);
                            SetForegroundWindow(h);
                        }
                    }
                    catch { }
                }
            }
        }

        public static string FindGameExe()
        {
            string saved = AppSettings.Current.RobRunExePath;
            if (!string.IsNullOrWhiteSpace(saved) && File.Exists(saved))
                return saved;

            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            var candidates = new[]
            {
                Path.Combine(pf, "ROB RUN", "ROBRUN.exe"),
                Path.Combine(pf86, "ROB RUN", "ROBRUN.exe"),
                Path.Combine(local, "Programs", "ROB RUN", "ROBRUN.exe"),
                Path.Combine(roaming, "ROB RUN", "ROBRUN.exe"),
                Path.Combine(pf, "RobRun", "ROBRUN.exe"),
                Path.Combine(pf86, "RobRun", "ROBRUN.exe")
            };

            foreach (var c in candidates)
                if (File.Exists(c)) return c;

            foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
            {
                try
                {
                    using var appPaths = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\ROBRUN.exe");
                    var p = appPaths?.GetValue(null) as string;
                    if (!string.IsNullOrEmpty(p) && File.Exists(p)) return p;
                }
                catch { }

                try
                {
                    using var uninstall = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
                    if (uninstall != null)
                    {
                        foreach (var sub in uninstall.GetSubKeyNames())
                        {
                            try
                            {
                                using var k = uninstall.OpenSubKey(sub);
                                var name = k?.GetValue("DisplayName") as string;
                                var loc = k?.GetValue("InstallLocation") as string;
                                if (!string.IsNullOrEmpty(name) &&
                                    name.IndexOf("ROB RUN", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                    !string.IsNullOrEmpty(loc))
                                {
                                    var exe = Path.Combine(loc, "ROBRUN.exe");
                                    if (File.Exists(exe)) return exe;
                                    var exe2 = Directory.GetFiles(loc, "*.exe", SearchOption.TopDirectoryOnly).FirstOrDefault();
                                    if (exe2 != null) return exe2;
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }

            return "";
        }

        public static bool LaunchOrFocus(out string message)
        {
            if (IsRunning())
            {
                TryFocusRunning();
                message = "ROB RUN already running — window focused.";
                return true;
            }

            string exe = FindGameExe();
            if (string.IsNullOrEmpty(exe))
            {
                message = "ROB RUN not found. Select ROBRUN.exe manually.";
                return false;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = Path.GetDirectoryName(exe),
                    UseShellExecute = true
                });
                message = "ROB RUN launched.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Launch failed: " + ex.Message;
                return false;
            }
        }

        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    }
}

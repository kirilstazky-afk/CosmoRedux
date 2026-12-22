using System;
using System.Runtime.InteropServices;

namespace ROBRUNRedux
{
    public static class GammaRamp
    {
        [DllImport("gdi32.dll")]
        private static extern bool GetDeviceGammaRamp(IntPtr hdc, [Out] ushort[] lpRamp);

        [DllImport("gdi32.dll")]
        private static extern bool SetDeviceGammaRamp(IntPtr hdc, ushort[] lpRamp);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        private static ushort[] _originalRamp;
        private static bool _applied;

        public static void ApplySoftNight(double brightnessPercent, double blueShift)
        {
            IntPtr hdc = GetDC(IntPtr.Zero);
            if (hdc == IntPtr.Zero) return;

            try
            {
                if (_originalRamp == null)
                {
                    _originalRamp = new ushort[3 * 256];
                    GetDeviceGammaRamp(hdc, _originalRamp);
                }

                double brightness = Math.Clamp(brightnessPercent / 100.0, 0.70, 1.00);
                double shift = Math.Clamp(blueShift / 100.0, 0.0, 0.12);

                ushort[] ramp = new ushort[3 * 256];
                for (int i = 0; i < 256; i++)
                {
                    double t = i / 255.0;
                    double curve = Math.Pow(t, 1.0 / Math.Max(0.55, brightness));

                    double r = curve * (1.0 - shift * 0.30);
                    double g = curve * (1.0 - shift * 0.08);
                    double b = curve * (1.0 + shift * 0.85);

                    ramp[i] = (ushort)(Math.Clamp(r, 0.0, 1.0) * 65535);
                    ramp[256 + i] = (ushort)(Math.Clamp(g, 0.0, 1.0) * 65535);
                    ramp[512 + i] = (ushort)(Math.Clamp(b, 0.0, 1.0) * 65535);
                }

                SetDeviceGammaRamp(hdc, ramp);
                _applied = true;
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, hdc);
            }
        }

        public static void Restore()
        {
            if (!_applied || _originalRamp == null) return;

            IntPtr hdc = GetDC(IntPtr.Zero);
            if (hdc != IntPtr.Zero)
            {
                SetDeviceGammaRamp(hdc, _originalRamp);
                ReleaseDC(IntPtr.Zero, hdc);
            }
            _applied = false;
        }
    }
}

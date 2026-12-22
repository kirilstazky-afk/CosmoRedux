using System;
using System.Runtime.InteropServices;

namespace ROBRUNRedux
{
    public class ScreenSampler : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public uint bmiColors;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern int SetStretchBltMode(IntPtr hdc, int mode);

        [DllImport("gdi32.dll")]
        private static extern bool StretchBlt(
            IntPtr hdcDest, int nXOriginDest, int nYOriginDest, int nWidthDest, int nHeightDest,
            IntPtr hdcSrc, int nXOriginSrc, int nYOriginSrc, int nWidthSrc, int nHeightSrc, uint dwRop);

        [DllImport("gdi32.dll")]
        private static extern int GetDIBits(
            IntPtr hdc, IntPtr hbmp, uint uStartScan, uint cScanLines,
            [Out] byte[] lpvBits, ref BITMAPINFO lpbi, uint uUsage);

        private const uint SRCCOPY = 0x00CC0020;
        private const int HALFTONE = 4;

        private int _w, _h;
        private byte[] _rawBgra = Array.Empty<byte>();
        private byte[] _rgb = Array.Empty<byte>();
        private byte[] _prevMask = Array.Empty<byte>();
        private byte[] _tmpMask = Array.Empty<byte>();

        public (byte R, byte G, byte B) AverageSkyColor { get; private set; } = (20, 35, 70);

        public void Capture(int w, int h)
        {
            if (_w != w || _h != h)
            {
                _w = w;
                _h = h;
                _rawBgra = new byte[w * h * 4];
                _rgb = new byte[w * h * 3];
                _prevMask = new byte[w * h];
                _tmpMask = new byte[w * h];
            }

            int screenW = GetSystemMetrics(0);
            int screenH = GetSystemMetrics(1);

            IntPtr hdcScreen = GetDC(IntPtr.Zero);
            if (hdcScreen == IntPtr.Zero) return;

            IntPtr hdcMem = CreateCompatibleDC(hdcScreen);
            IntPtr hBmp = CreateCompatibleBitmap(hdcScreen, w, h);
            IntPtr hOld = SelectObject(hdcMem, hBmp);

            try
            {
                SetStretchBltMode(hdcMem, HALFTONE);
                StretchBlt(hdcMem, 0, 0, w, h, hdcScreen, 0, 0, screenW, screenH, SRCCOPY);

                var bmi = new BITMAPINFO();
                bmi.bmiHeader.biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>();
                bmi.bmiHeader.biWidth = w;
                bmi.bmiHeader.biHeight = -h; // top-down
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 32;
                bmi.bmiHeader.biCompression = 0;

                GetDIBits(hdcMem, hBmp, 0, (uint)h, _rawBgra, ref bmi, 0);
            }
            finally
            {
                SelectObject(hdcMem, hOld);
                DeleteObject(hBmp);
                DeleteDC(hdcMem);
                ReleaseDC(IntPtr.Zero, hdcScreen);
            }
        }

        public void BuildSkyMask(byte[] outMask)
        {
            int w = _w, h = _h;
            if (w == 0 || h == 0) return;

            int maxY = (int)(h * 0.55);
            int cx = w / 2, cy = h / 2;
            int crossW = Math.Max(20, w / 18);
            int crossH = Math.Max(20, h / 18);

            for (int i = 0; i < outMask.Length; i++) outMask[i] = 0;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    int p = idx * 4;
                    byte b = _rawBgra[p];
                    byte g = _rawBgra[p + 1];
                    byte r = _rawBgra[p + 2];

                    _rgb[idx * 3] = r;
                    _rgb[idx * 3 + 1] = g;
                    _rgb[idx * 3 + 2] = b;

                    if (y >= maxY)
                    {
                        _tmpMask[idx] = 0;
                        continue;
                    }

                    bool inCrosshair = Math.Abs(x - cx) < crossW && Math.Abs(y - cy) < crossH;
                    bool ok = !inCrosshair && IsSkyCandidate(r, g, b);
                    _tmpMask[idx] = ok ? (byte)255 : (byte)0;
                }
            }

            // Связность от верхней кромки
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < maxY; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int idx = y * w + x;
                        if (_tmpMask[idx] == 0) continue;

                        bool connected;
                        if (y == 0)
                        {
                            connected = true;
                        }
                        else
                        {
                            byte up = _tmpMask[(y - 1) * w + x];
                            byte left = x > 0 ? _tmpMask[y * w + (x - 1)] : (byte)0;
                            byte right = x < w - 1 ? _tmpMask[y * w + (x + 1)] : (byte)0;
                            connected = up == 255 || left == 255 || right == 255;
                        }

                        if (!connected)
                            _tmpMask[idx] = 0;
                    }
                }
            }

            // Эрозия 1px
            for (int y = 1; y < maxY - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    int idx = y * w + x;
                    if (_tmpMask[idx] == 0)
                    {
                        outMask[idx] = 0;
                        continue;
                    }

                    byte min = 255;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        byte m = _tmpMask[(y + dy) * w + (x + dx)];
                        if (m < min) min = m;
                    }
                    outMask[idx] = min;
                }
            }

            // Размытие + временное сглаживание
            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    int idx = y * w + x;
                    int sum = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        sum += outMask[(y + dy) * w + (x + dx)];

                    byte blurred = (byte)(sum / 9);
                    byte smooth = (byte)((blurred * 0.7) + (_prevMask[idx] * 0.3));
                    _prevMask[idx] = smooth;
                    outMask[idx] = smooth;
                }
            }

            long sr = 0, sg = 0, sb = 0, count = 0;
            for (int i = 0; i < w * h; i++)
            {
                if (outMask[i] > 128)
                {
                    sr += _rgb[i * 3];
                    sg += _rgb[i * 3 + 1];
                    sb += _rgb[i * 3 + 2];
                    count++;
                }
            }
            if (count > 0)
                AverageSkyColor = ((byte)(sr / count), (byte)(sg / count), (byte)(sb / count));
        }

        private static bool IsSkyCandidate(byte r, byte g, byte b)
        {
            int max = Math.Max(r, Math.Max(g, b));
            int min = Math.Min(r, Math.Min(g, b));
            int delta = max - min;

            if (max < 40 || max > 240) return false;
            if (delta < 24) return false;
            if (b <= r + 14) return false;
            if (b < g - 8) return false;
            return true;
        }

        public void Dispose()
        {
        }
    }
}

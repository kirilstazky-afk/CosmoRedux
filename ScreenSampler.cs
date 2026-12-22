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

        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern int SetStretchBltMode(IntPtr hdc, int mode);
        [DllImport("gdi32.dll")] private static extern bool StretchBlt(
            IntPtr hdcDest, int nXOriginDest, int nYOriginDest, int nWidthDest, int nHeightDest,
            IntPtr hdcSrc, int nXOriginSrc, int nYOriginSrc, int nWidthSrc, int nHeightSrc, uint dwRop);
        [DllImport("gdi32.dll")] private static extern int GetDIBits(
            IntPtr hdc, IntPtr hbmp, uint uStartScan, uint cScanLines,
            [Out] byte[] lpvBits, ref BITMAPINFO lpbi, uint uUsage);

        private const uint SRCCOPY = 0x00CC0020;
        private const int HALFTONE = 4;

        private int _w, _h;
        private byte[] _rawBgra = Array.Empty<byte>();
        private byte[] _rgb = Array.Empty<byte>();
        private byte[] _prevMask = Array.Empty<byte>();
        private byte[] _candidate = Array.Empty<byte>();
        private byte[] _compMask = Array.Empty<byte>();
        private byte[] _tmpMask = Array.Empty<byte>();
        private int[] _label = Array.Empty<int>();
        private int[] _queue = Array.Empty<int>();

        public (byte R, byte G, byte B) AverageSkyColor { get; private set; } = (18, 34, 68);
        public bool IsInterior { get; private set; } = false;
        public double SkyCoverage { get; private set; } = 0;

        public void Capture(int w, int h)
        {
            if (_w != w || _h != h)
            {
                _w = w;
                _h = h;
                _rawBgra = new byte[w * h * 4];
                _rgb = new byte[w * h * 3];
                _prevMask = new byte[w * h];
                _candidate = new byte[w * h];
                _compMask = new byte[w * h];
                _tmpMask = new byte[w * h];
                _label = new int[w * h];
                _queue = new int[w * h];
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
                bmi.bmiHeader.biHeight = -h;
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

            int maxY = (int)(h * Math.Clamp(AppSettings.Current.SkyMaxScreenRatio, 0.45, 0.78));
            int cx = w / 2, cy = h / 2;
            int crossW = Math.Max(14, w / 24);
            int crossH = Math.Max(14, h / 24);

            Array.Clear(outMask, 0, outMask.Length);
            Array.Clear(_candidate, 0, _candidate.Length);
            Array.Clear(_compMask, 0, _compMask.Length);
            Array.Clear(_label, 0, _label.Length);

            for (int i = 0; i < w * h; i++)
            {
                int p = i * 4;
                _rgb[i * 3] = _rawBgra[p + 2];
                _rgb[i * 3 + 1] = _rawBgra[p + 1];
                _rgb[i * 3 + 2] = _rawBgra[p];
            }

            for (int y = 0; y < maxY; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    byte r = _rgb[idx * 3];
                    byte g = _rgb[idx * 3 + 1];
                    byte b = _rgb[idx * 3 + 2];

                    if (!IsSkyColor(r, g, b)) continue;
                    if (GradientMagnitude(x, y, w, h) > 24) continue;
                    if (Math.Abs(x - cx) < crossW && Math.Abs(y - cy) < crossH) continue;

                    _candidate[idx] = 1;
                }
            }

            for (int i = 0; i < maxY * w; i++)
            {
                if (_candidate[i] == 0 || _label[i] != 0) continue;

                int head = 0, tail = 0;
                _queue[tail++] = i;
                _label[i] = 1;

                long sumLumaGrad = 0;
                int gradSamples = 0;
                int minY = h, maxYComp = 0, minX = w, maxXComp = 0;
                int count = 0;

                while (head < tail)
                {
                    int idx = _queue[head++];
                    int x = idx % w;
                    int y = idx / w;
                    count++;

                    if (y < minY) minY = y;
                    if (y > maxYComp) maxYComp = y;
                    if (x < minX) minX = x;
                    if (x > maxXComp) maxXComp = x;

                    if (gradSamples < 400)
                    {
                        sumLumaGrad += GradientMagnitude(x, y, w, h);
                        gradSamples++;
                    }

                    if (x > 0) TryPush(idx - 1, maxY * w, ref tail);
                    if (x < w - 1) TryPush(idx + 1, maxY * w, ref tail);
                    if (y > 0) TryPush(idx - w, maxY * w, ref tail);
                    if (y < maxY - 1) TryPush(idx + w, maxY * w, ref tail);
                }

                double meanGrad = gradSamples > 0 ? sumLumaGrad / (double)gradSamples : 999;
                bool touchesTop = minY < h * 0.22;
                bool notBottomClothes = maxYComp < h * 0.70;
                int compW = maxXComp - minX + 1;
                int compH = maxYComp - minY + 1;

                bool plausibleWindow = count > Math.Max(350, w * h / 900)
                                       && meanGrad < 13.5
                                       && notBottomClothes
                                       && compW > 24 && compH > 16;

                bool plausibleSky = count > Math.Max(250, w * h / 1200)
                                    && meanGrad < 18.0
                                    && (touchesTop || plausibleWindow);

                if (plausibleSky || plausibleWindow)
                {
                    for (int k = 0; k < tail; k++)
                        _compMask[_queue[k]] = 255;
                }
            }

            Array.Clear(_tmpMask, 0, _tmpMask.Length);
            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    int idx = y * w + x;
                    if (_compMask[idx] == 0) continue;

                    byte min = 255;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        byte m = _compMask[(y + dy) * w + (x + dx)];
                        if (m < min) min = m;
                    }
                    _tmpMask[idx] = min;
                }
            }

            long sr = 0, sg = 0, sb = 0, countSky = 0;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    int sum = 0, cnt = 0;

                    for (int dy = -2; dy <= 2; dy++)
                    {
                        int yy = y + dy;
                        if (yy < 0 || yy >= h) continue;
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            int xx = x + dx;
                            if (xx < 0 || xx >= w) continue;
                            sum += _tmpMask[yy * w + xx];
                            cnt++;
                        }
                    }

                    byte blurred = cnt > 0 ? (byte)(sum / cnt) : (byte)0;
                    byte smooth = (byte)(blurred * 0.60 + _prevMask[idx] * 0.40);

                    if (smooth < 6) smooth = 0;
                    _prevMask[idx] = smooth;
                    outMask[idx] = smooth;

                    if (smooth > 128)
                    {
                        sr += _rgb[idx * 3];
                        sg += _rgb[idx * 3 + 1];
                        sb += _rgb[idx * 3 + 2];
                        countSky++;
                    }
                }
            }

            SkyCoverage = countSky / (double)(w * h);
            IsInterior = SkyCoverage < 0.025;

            if (countSky > 0)
                AverageSkyColor = ((byte)(sr / countSky), (byte)(sg / countSky), (byte)(sb / countSky));
        }

        private void TryPush(int idx, int limit, ref int tail)
        {
            if (idx < 0 || idx >= limit) return;
            if (_candidate[idx] == 0 || _label[idx] != 0) return;

            _label[idx] = 1;
            _queue[tail++] = idx;
        }

        private int GradientMagnitude(int x, int y, int w, int h)
        {
            if (x <= 0 || y <= 0 || x >= w - 1 || y >= h - 1) return 0;
            int i = y * w + x;
            int l = Luma(i - 1);
            int r = Luma(i + 1);
            int u = Luma(i - w);
            int d = Luma(i + w);
            return Math.Abs(r - l) + Math.Abs(d - u);
        }

        private int Luma(int idx)
        {
            int r = _rgb[idx * 3];
            int g = _rgb[idx * 3 + 1];
            int b = _rgb[idx * 3 + 2];
            return (r * 77 + g * 150 + b * 29) >> 8;
        }

        private static bool IsSkyColor(byte r, byte g, byte b)
        {
            int max = Math.Max(r, Math.Max(g, b));
            int min = Math.Min(r, Math.Min(g, b));
            int delta = max - min;

            if (max < 70 || max > 248) return false;
            if (delta < 20) return false;
            if (b < r + 16) return false;
            if (b < g - 14) return false;
            if (r > 235 && g > 235 && b > 235) return false;
            return true;
        }

        public void Dispose()
        {
        }
    }
}

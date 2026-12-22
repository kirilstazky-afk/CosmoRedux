using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ROBRUNRedux
{
    public partial class OverlayWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOACTIVATE = 0x0010;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

        private readonly ScreenSampler _sampler = new ScreenSampler();
        private readonly CloudSky _sky = new CloudSky();
        private readonly FpsBooster _booster = new FpsBooster();
        private readonly GameDetector _detector = new GameDetector();
        private readonly FullscreenHelper _fullscreen = new FullscreenHelper();
        private AudioDucker? _audioDucker;

        private WriteableBitmap? _bitmap;
        private byte[]? _frameBuffer;
        private byte[]? _maskBuffer;

        private const int RenderScaleDiv = 3;
        private int _bufW;
        private int _bufH;
        private DateTime _lastTopmost = DateTime.MinValue;
        private IntPtr _hwnd = IntPtr.Zero;

        public AppSettings Settings { get; set; } = new AppSettings();

        public OverlayWindow()
        {
            InitializeComponent();
            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            Closed += (_, _) => Cleanup();
        }

        private void OnSourceInitialized(object? sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            int ex = GetWindowLong(_hwnd, GWL_EXSTYLE);
            ex |= WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
            SetWindowLong(_hwnd, GWL_EXSTYLE, ex);

            // Чтобы оверлей не захватывал сам себя при StretchBlt
            try { SetWindowDisplayAffinity(_hwnd, WDA_EXCLUDEFROMCAPTURE); } catch { }
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;

            _bufW = Math.Max(64, (int)(Width / RenderScaleDiv));
            _bufH = Math.Max(64, (int)(Height / RenderScaleDiv));

            _bitmap = new WriteableBitmap(_bufW, _bufH, 96, 96, PixelFormats.Pbgra32, null);
            _frameBuffer = new byte[_bufW * _bufH * 4];
            _maskBuffer = new byte[_bufW * _bufH];
            OverlayImage.Source = _bitmap;

            _fullscreen.EnableFullscreenOptimizationsForGame();

            if (Settings.DuckExternalAudio)
            {
                _audioDucker = new AudioDucker();
                _audioDucker.SetExternalAppsVolume(0.4f);
            }

            CompositionTarget.Rendering += OnRendering;
        }

        private void OnRendering(object? sender, EventArgs e)
        {
            if (_bitmap == null || _frameBuffer == null || _maskBuffer == null) return;

            if (!_detector.IsGameForeground())
            {
                GammaRamp.Restore();
                NightTint.Visibility = Visibility.Collapsed;
                return;
            }

            // Принудительный borderless-режим для окна игры + удержание поверх
            if ((DateTime.UtcNow - _lastTopmost).TotalMilliseconds > 500)
            {
                _lastTopmost = DateTime.UtcNow;
                _fullscreen.EnsureBorderlessFullscreen();

                if (_hwnd != IntPtr.Zero)
                    SetWindowPos(_hwnd, HWND_TOPMOST, 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }

            if (!_booster.CanRender(Settings.OverlayFps))
                return;

            if (Settings.EnableCustomSky)
            {
                _sampler.Capture(_bufW, _bufH);
                _sampler.BuildSkyMask(_maskBuffer);

                _sky.Render(
                    _frameBuffer,
                    _maskBuffer,
                    _bufW,
                    _bufH,
                    _booster.ElapsedSeconds,
                    Settings,
                    _sampler.AverageSkyColor);

                _bitmap.WritePixels(new Int32Rect(0, 0, _bufW, _bufH), _frameBuffer, _bufW * 4, 0);
            }

            if (Settings.EnableGammaControl)
            {
                NightTint.Visibility = Visibility.Visible;
                GammaRamp.ApplySoftNight(Settings.GammaBrightness, Settings.BlueShift);
            }
            else
            {
                NightTint.Visibility = Visibility.Collapsed;
                GammaRamp.Restore();
            }
        }

        private void Cleanup()
        {
            CompositionTarget.Rendering -= OnRendering;
            GammaRamp.Restore();
            _audioDucker?.Dispose();
            _sampler.Dispose();
        }
    }
}

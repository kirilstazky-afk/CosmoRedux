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

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        private readonly ScreenSampler _sampler = new ScreenSampler();
        private readonly CloudSky _sky = new CloudSky();
        private readonly FpsBooster _booster = new FpsBooster();
        private readonly GameDetector _detector = new GameDetector();
        private AudioDucker? _audioDucker;

        private WriteableBitmap? _bitmap;
        private byte[]? _frameBuffer;
        private byte[]? _maskBuffer;

        private const int RenderScaleDiv = 3;
        private int _bufW;
        private int _bufH;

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
            var hwnd = new WindowInteropHelper(this).Handle;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            ex |= WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
            SetWindowLong(hwnd, GWL_EXSTYLE, ex);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            // В WPF нет PrimaryScreenLeft/Top — используем VirtualScreenLeft/Top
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
                return;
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
                GammaRamp.ApplySoftNight(Settings.GammaBrightness, Settings.BlueShift);
            else
                GammaRamp.Restore();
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

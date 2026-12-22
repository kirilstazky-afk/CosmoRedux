using System;
using System.Diagnostics;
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

        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);

        private readonly ScreenSampler _sampler = new ScreenSampler();
        private readonly CloudSky _sky = new CloudSky();
        private readonly FpsBooster _booster = new FpsBooster();
        private readonly GameDetector _detector = new GameDetector();
        private readonly FullscreenHelper _fullscreen = new FullscreenHelper();
        private AudioDucker _audioDucker;
        private AudioShotDetector _shotDetector;

        private RawMouseInput _rawMouse;
        private DripWardrobeRenderer _wardrobe;
        private CustomBulletTracers _tracers;
        private CrosshairRenderer _crosshair;

        private WriteableBitmap _bitmap;
        private byte[] _frameBuffer;
        private byte[] _maskBuffer;

        private int _bufW, _bufH, _lastScaleDiv = -1;
        private DateTime _lastTopmost = DateTime.MinValue;
        private IntPtr _hwnd = IntPtr.Zero;

        private bool _lastTintVisible;
        private byte _lastTintAlpha;
        private int _lastTintPreset = -1;
        private bool _gammaApplied;
        private double _lastGammaBrightness = -1, _lastBlueShift = -1;

        private readonly Stopwatch _sw = Stopwatch.StartNew();
        private double _lastFrameMs;
        private bool _wasInsertDown;
        private string _lastEquippedId = "";

        public AppSettings Settings { get; set; } = new AppSettings();
        public int CurrentOverlayFps => _booster.CurrentOverlayFps;
        public Action OnRequestMenu { get; set; }

        public OverlayWindow(WardrobeCatalog catalog)
        {
            InitializeComponent();
            SourceInitialized += OnSourceInitialized;
            Loaded += (_, _) => OnLoaded(catalog);
            Closed += (_, _) => Cleanup();
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            int ex = GetWindowLong(_hwnd, GWL_EXSTYLE);
            ex |= WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
            SetWindowLong(_hwnd, GWL_EXSTYLE, ex);
            try { SetWindowDisplayAffinity(_hwnd, WDA_EXCLUDEFROMCAPTURE); } catch { }
        }

        private void OnLoaded(WardrobeCatalog catalog)
        {
            RecreateBuffer();
            _rawMouse = new RawMouseInput();
            _rawMouse.Register(_hwnd);

            _wardrobe = new DripWardrobeRenderer(WardrobeImage, _detector, _rawMouse, catalog);

            _shotDetector = new AudioShotDetector();
            _shotDetector.Start();
            _tracers = new CustomBulletTracers(TracerCanvas, _detector, _shotDetector);

            _crosshair = new CrosshairRenderer(CrosshairCanvas, _detector);

            if (!string.IsNullOrEmpty(Settings.EquippedItemId))
            {
                _lastEquippedId = Settings.EquippedItemId;
                _wardrobe.SetOutfit(_lastEquippedId);
            }

            _fullscreen.EnableFullscreenOptimizationsForGame();
            UpdateAudioDucker();
            CompositionTarget.Rendering += OnRendering;
        }

        public void ApplyOutfit(string id)
        {
            Settings.EquippedItemId = id;
            _lastEquippedId = id;
            _wardrobe?.SetOutfit(id);
        }

        public void RecreateBuffer()
        {
            Left = 0; Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;

            _lastScaleDiv = Math.Clamp(Settings.RenderScaleDiv, 1, 4);
            _bufW = Math.Max(64, (int)(Width / _lastScaleDiv));
            _bufH = Math.Max(64, (int)(Height / _lastScaleDiv));

            _bitmap = new WriteableBitmap(_bufW, _bufH, 96, 96, PixelFormats.Pbgra32, null);
            _frameBuffer = new byte[_bufW * _bufH * 4];
            _maskBuffer = new byte[_bufW * _bufH];
            OverlayImage.Source = _bitmap;
        }

        public void UpdateAudioDucker()
        {
            if (Settings.DuckExternalAudio)
            {
                if (_audioDucker == null) _audioDucker = new AudioDucker();
                float vol = (float)Math.Clamp(Settings.ExternalVolume / 100.0, 0.05, 1.0);
                _audioDucker.SetExternalAppsVolume(vol);
            }
            else if (_audioDucker != null)
            {
                _audioDucker.SetExternalAppsVolume(1.0f);
            }
        }

        private void OnRendering(object sender, EventArgs e)
        {
            if (_bitmap == null || _frameBuffer == null || _maskBuffer == null) return;

            double nowMs = _sw.Elapsed.TotalMilliseconds;
            double dt = (nowMs - _lastFrameMs) / 1000.0;
            if (dt > 0.1) dt = 0.1;
            if (dt < 0) dt = 0;
            _lastFrameMs = nowMs;

            bool insDown = (GetAsyncKeyState(0x2D) & 0x8000) != 0;
            if (insDown && !_wasInsertDown) OnRequestMenu?.Invoke();
            _wasInsertDown = insDown;

            if (_lastScaleDiv != Math.Clamp(Settings.RenderScaleDiv, 1, 4))
                RecreateBuffer();

            if (!_detector.IsGameForeground())
            {
                RestoreVisuals();
                _crosshair?.Update(dt);
                return;
            }

            if ((DateTime.UtcNow - _lastTopmost).TotalMilliseconds > 500)
            {
                _lastTopmost = DateTime.UtcNow;

                if (Settings.ForceBorderless)
                {
                    IntPtr gh = _detector.GetGameWindowHandle();
                    _fullscreen.EnsureBorderlessFullscreen(gh);
                }

                if (_hwnd != IntPtr.Zero)
                    SetWindowPos(_hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }

            if (_lastEquippedId != Settings.EquippedItemId)
            {
                _lastEquippedId = Settings.EquippedItemId;
                _wardrobe?.SetOutfit(_lastEquippedId);
            }

            _wardrobe?.Update(dt);
            _tracers?.Update(nowMs);
            _crosshair?.Update(dt);

            if (_booster.CanRender(Settings.OverlayFps))
            {
                if (Settings.EnableNightSky)
                {
                    _sampler.Capture(_bufW, _bufH);
                    _sampler.BuildSkyMask(_maskBuffer);
                    _sky.Render(_frameBuffer, _maskBuffer, _bufW, _bufH,
                        _booster.ElapsedSeconds, Settings, _sampler.AverageSkyColor);
                    _bitmap.WritePixels(new Int32Rect(0, 0, _bufW, _bufH), _frameBuffer, _bufW * 4, 0);
                }
                else
                {
                    Array.Clear(_frameBuffer, 0, _frameBuffer.Length);
                    _bitmap.WritePixels(new Int32Rect(0, 0, _bufW, _bufH), _frameBuffer, _bufW * 4, 0);
                }

                _booster.MarkFrame(nowMs);
            }

            UpdateTint();
            UpdateGamma();
        }

        private void UpdateTint()
        {
            bool wantTint = Settings.EnableNightMask && !_sampler.IsInterior;
            byte alpha = (byte)Math.Clamp((int)(Settings.NightMaskStrength * 1.1), 0, 68);

            if (!wantTint || alpha == 0)
            {
                if (_lastTintVisible)
                {
                    NightTint.Visibility = Visibility.Collapsed;
                    _lastTintVisible = false;
                }
                return;
            }

            if (!_lastTintVisible || alpha != _lastTintAlpha || Settings.SkyPreset != _lastTintPreset)
            {
                byte r = 6, g = 14, b = 36;
                if (Settings.SkyPreset == 1) { r = 28; g = 6; b = 4; }
                else if (Settings.SkyPreset == 2) { r = 14; g = 6; b = 36; }

                NightTint.Fill = new SolidColorBrush(Color.FromArgb(alpha, r, g, b));
                NightTint.Visibility = Visibility.Visible;

                _lastTintVisible = true;
                _lastTintAlpha = alpha;
                _lastTintPreset = Settings.SkyPreset;
            }
        }

        private void UpdateGamma()
        {
            if (Settings.EnableGammaControl)
            {
                if (!_gammaApplied
                    || Math.Abs(Settings.GammaBrightness - _lastGammaBrightness) > 0.1
                    || Math.Abs(Settings.BlueShift - _lastBlueShift) > 0.1)
                {
                    GammaRamp.ApplySoftNight(Settings.GammaBrightness, Settings.BlueShift);
                    _gammaApplied = true;
                    _lastGammaBrightness = Settings.GammaBrightness;
                    _lastBlueShift = Settings.BlueShift;
                }
            }
            else if (_gammaApplied)
            {
                GammaRamp.Restore();
                _gammaApplied = false;
            }
        }

        private void RestoreVisuals()
        {
            if (_lastTintVisible)
            {
                NightTint.Visibility = Visibility.Collapsed;
                _lastTintVisible = false;
            }

            if (_gammaApplied)
            {
                GammaRamp.Restore();
                _gammaApplied = false;
            }
        }

        private void Cleanup()
        {
            CompositionTarget.Rendering -= OnRendering;
            GammaRamp.Restore();
            _rawMouse?.Dispose();
            _wardrobe?.Dispose();
            _tracers?.Dispose();
            _crosshair?.Dispose();
            _shotDetector?.Dispose();
            _audioDucker?.Dispose();
            _sampler.Dispose();
        }
    }
}

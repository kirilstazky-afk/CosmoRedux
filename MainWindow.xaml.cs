using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace ROBRUNRedux
{
    public partial class MainWindow : Window
    {
        private AppSettings Settings { get; set; } = new AppSettings();
        private OverlayWindow _overlay;
        private readonly string _settingsPath;
        private readonly DispatcherTimer _fpsTimer;
        private bool _loaded;

        public MainWindow()
        {
            InitializeComponent();
            Opacity = 0;
            Loaded += OnWindowLoaded;

            _settingsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ROBRUNRedux", "settings.json");

            LoadSettings();
            AppSettings.Current = Settings;
            ApplyToUi();
            _loaded = true;

            _fpsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            _fpsTimer.Tick += (_, _) =>
            {
                LblFps.Text = _overlay != null ? $"Overlay FPS: {_overlay.CurrentOverlayFps}" : "Overlay FPS: --";
            };
            _fpsTimer.Start();
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            BeginAnimation(OpacityProperty, fade);

            if (RootBorder.RenderTransform is ScaleTransform st)
            {
                st.ScaleX = st.ScaleY = 0.96;
                var sc = new DoubleAnimation(0.96, 1.0, TimeSpan.FromMilliseconds(320))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, sc);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, sc);
            }

            var pulseOpacity = new DoubleAnimation(1.0, 0.35, TimeSpan.FromMilliseconds(900))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            StatusDot.BeginAnimation(UIElement.OpacityProperty, pulseOpacity);

            if (StatusDotScale != null)
            {
                var pulseScale = new DoubleAnimation(1.0, 1.28, TimeSpan.FromMilliseconds(900))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                StatusDotScale.BeginAnimation(ScaleTransform.ScaleXProperty, pulseScale);
                StatusDotScale.BeginAnimation(ScaleTransform.ScaleYProperty, pulseScale);
            }
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                try { DragMove(); } catch { }
        }

        private void OnNavChecked(object sender, RoutedEventArgs e)
        {
            if (!_loaded || PageSky == null) return;
            if (sender is not RadioButton rb || rb.Tag is not string tag) return;

            StackPanel target = tag switch
            {
                "Sky" => PageSky,
                "Crosshair" => PageCrosshair,
                "Tracers" => PageTracers,
                "Color" => PageColor,
                "Performance" => PagePerformance,
                "Audio" => PageAudio,
                "About" => PageAbout,
                _ => PageSky
            };

            PageSky.Visibility = Visibility.Collapsed;
            PageCrosshair.Visibility = Visibility.Collapsed;
            PageTracers.Visibility = Visibility.Collapsed;
            PageColor.Visibility = Visibility.Collapsed;
            PagePerformance.Visibility = Visibility.Collapsed;
            PageAudio.Visibility = Visibility.Collapsed;
            PageAbout.Visibility = Visibility.Collapsed;

            AnimatePage(target);
        }

        private void AnimatePage(StackPanel page)
        {
            if (page == null) return;
            page.Visibility = Visibility.Visible;

            if (page.RenderTransform is not TranslateTransform tt)
            {
                tt = new TranslateTransform(0, 0);
                page.RenderTransform = tt;
            }

            page.Opacity = 0;
            tt.Y = 14;

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            var move = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(240))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            page.BeginAnimation(UIElement.OpacityProperty, fade);
            tt.BeginAnimation(TranslateTransform.YProperty, move);
        }

        private void OnPresetChecked(object sender, RoutedEventArgs e)
        {
            if (!_loaded) return;
            ReadFromUi();
            PushToOverlay();
        }

        private void OnTracerColorPreset(object sender, RoutedEventArgs e)
        {
            if (!_loaded || sender is not RadioButton rb || rb.Tag is not string hex) return;
            TxtTracerHex.Text = hex;
        }

        private void OnTracerHexChanged(object sender, TextChangedEventArgs e)
        {
            if (!_loaded) return;
            ReadFromUi();
            PushToOverlay();
        }

        private void OnCrosshairColorPreset(object sender, RoutedEventArgs e)
        {
            if (!_loaded || sender is not RadioButton rb || rb.Tag is not string hex) return;
            TxtCrosshairHex.Text = hex;
        }

        private void OnCrosshairHexChanged(object sender, TextChangedEventArgs e)
        {
            if (!_loaded) return;
            ReadFromUi();
            PushToOverlay();
        }

        private void OnCrosshairStyleChecked(object sender, RoutedEventArgs e)
        {
            if (!_loaded) return;
            ReadFromUi();
            PushToOverlay();
        }

        private void OnAnyChanged(object sender, RoutedEventArgs e)
        {
            if (!_loaded) return;
            ReadFromUi();
            PushToOverlay();
        }

        private void OnAnySliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!_loaded) return;
            UpdateLabels();
            ReadFromUi();
            PushToOverlay();
        }

        private void PushToOverlay()
        {
            AppSettings.Current = Settings;
            if (_overlay != null)
            {
                _overlay.Settings = Settings;
                _overlay.UpdateAudioDucker();
            }
        }

        private void UpdateLabels()
        {
            if (LblSkyOpacity != null) LblSkyOpacity.Text = $"{(int)SldSkyOpacity.Value}%";
            if (LblCloudDensity != null) LblCloudDensity.Text = $"{(int)SldCloudDensity.Value}%";
            if (LblParallax != null) LblParallax.Text = $"{(int)SldParallax.Value}%";
            if (LblGamma != null) LblGamma.Text = $"{(int)SldGamma.Value}%";
            if (LblBlueShift != null) LblBlueShift.Text = $"{(int)SldBlueShift.Value}%";
            if (LblMaskStrength != null) LblMaskStrength.Text = $"{(int)SldMaskStrength.Value}%";
            if (LblOverlayFps != null) LblOverlayFps.Text = $"{(int)SldOverlayFps.Value}";
            if (LblRenderScale != null) LblRenderScale.Text = $"1/{(int)SldRenderScale.Value}";
            if (LblExternalVol != null) LblExternalVol.Text = $"{(int)SldExternalVol.Value}%";
            if (LblTracerThick != null) LblTracerThick.Text = $"{SldTracerThick.Value:F1}";
            if (LblTracerTrail != null) LblTracerTrail.Text = $"{(int)SldTracerTrail.Value}";
            if (LblTracerInterval != null) LblTracerInterval.Text = $"{(int)SldTracerInterval.Value}";
            if (LblCHSize != null) LblCHSize.Text = $"{SldCHSize.Value:F1}";
            if (LblCHThickness != null) LblCHThickness.Text = $"{SldCHThickness.Value:F1}";
            if (LblCHGap != null) LblCHGap.Text = $"{SldCHGap.Value:F1}";
            if (LblCHDot != null) LblCHDot.Text = $"{SldCHDot.Value:F1}";
            if (LblCHOpacity != null) LblCHOpacity.Text = $"{(int)SldCHOpacity.Value}%";
            if (LblCHOffsetX != null) LblCHOffsetX.Text = $"{(int)SldCHOffsetX.Value}";
            if (LblCHOffsetY != null) LblCHOffsetY.Text = $"{(int)SldCHOffsetY.Value}";
        }

        private void LoadSettings()
        {
            try
            {
                if (File.Exists(_settingsPath))
                {
                    var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsPath));
                    if (loaded != null) Settings = loaded;
                }
            }
            catch { }
        }

        private void ApplyToUi()
        {
            ChkSky.IsChecked = Settings.EnableNightSky;
            SldSkyOpacity.Value = Settings.SkyOpacity;
            ChkNightMask.IsChecked = Settings.EnableNightMask;
            ChkClouds.IsChecked = Settings.EnableClouds;
            ChkStars.IsChecked = Settings.EnableStars;
            SldCloudDensity.Value = Settings.CloudDensity;
            SldParallax.Value = Settings.ParallaxSpeed;

            RbPresetNight.IsChecked = Settings.SkyPreset == 0;
            RbPresetLava.IsChecked = Settings.SkyPreset == 1;
            RbPresetPurple.IsChecked = Settings.SkyPreset == 2;

            ChkCrosshair.IsChecked = Settings.EnableCrosshair;
            RbCHStyle0.IsChecked = Settings.CrosshairStyle == 0;
            RbCHStyle1.IsChecked = Settings.CrosshairStyle == 1;
            RbCHStyle2.IsChecked = Settings.CrosshairStyle == 2;
            RbCHStyle3.IsChecked = Settings.CrosshairStyle == 3;
            RbCHStyle4.IsChecked = Settings.CrosshairStyle == 4;
            TxtCrosshairHex.Text = Settings.CrosshairColorHex;
            SldCHSize.Value = Math.Clamp(Settings.CrosshairSize, 2, 40);
            SldCHThickness.Value = Math.Clamp(Settings.CrosshairThickness, 1, 8);
            SldCHGap.Value = Math.Clamp(Settings.CrosshairGap, 0, 30);
            SldCHDot.Value = Math.Clamp(Settings.CrosshairDotSize, 0, 10);
            SldCHOpacity.Value = Math.Clamp(Settings.CrosshairOpacity, 10, 100);
            SldCHOffsetX.Value = Math.Clamp(Settings.CrosshairOffsetX, -400, 400);
            SldCHOffsetY.Value = Math.Clamp(Settings.CrosshairOffsetY, -400, 400);
            ChkCHOutline.IsChecked = Settings.CrosshairOutline;
            ChkCHHideOnCursor.IsChecked = Settings.CrosshairHideWhenCursor;

            ChkTracers.IsChecked = Settings.EnableTracers;
            TxtTracerHex.Text = Settings.TracerColorHex;
            SldTracerThick.Value = Math.Clamp(Settings.TracerThickness, 1, 8);
            SldTracerTrail.Value = Math.Clamp(Settings.TracerTrailMs, 80, 400);
            SldTracerInterval.Value = Math.Clamp(Settings.TracerFireIntervalMs, 40, 300);
            ChkTracerAudio.IsChecked = Settings.TracerRequireAudio;

            ChkGamma.IsChecked = Settings.EnableGammaControl;
            SldGamma.Value = Settings.GammaBrightness;
            SldBlueShift.Value = Settings.BlueShift;
            SldMaskStrength.Value = Settings.NightMaskStrength;

            SldOverlayFps.Value = Math.Clamp(Settings.OverlayFps, 15, 60);
            SldRenderScale.Value = Math.Clamp(Settings.RenderScaleDiv, 1, 4);
            ChkBorderless.IsChecked = Settings.ForceBorderless;

            ChkDuck.IsChecked = Settings.DuckExternalAudio;
            SldExternalVol.Value = Settings.ExternalVolume;

            UpdateLabels();
        }

        private void ReadFromUi()
        {
            Settings.EnableNightSky = ChkSky.IsChecked == true;
            Settings.SkyOpacity = SldSkyOpacity.Value;
            Settings.EnableNightMask = ChkNightMask.IsChecked == true;
            Settings.EnableClouds = ChkClouds.IsChecked == true;
            Settings.EnableStars = ChkStars.IsChecked == true;
            Settings.CloudDensity = SldCloudDensity.Value;
            Settings.ParallaxSpeed = SldParallax.Value;

            if (RbPresetLava.IsChecked == true) Settings.SkyPreset = 1;
            else if (RbPresetPurple.IsChecked == true) Settings.SkyPreset = 2;
            else Settings.SkyPreset = 0;

            Settings.EnableCrosshair = ChkCrosshair.IsChecked == true;
            if (RbCHStyle1.IsChecked == true) Settings.CrosshairStyle = 1;
            else if (RbCHStyle2.IsChecked == true) Settings.CrosshairStyle = 2;
            else if (RbCHStyle3.IsChecked == true) Settings.CrosshairStyle = 3;
            else if (RbCHStyle4.IsChecked == true) Settings.CrosshairStyle = 4;
            else Settings.CrosshairStyle = 0;
            Settings.CrosshairColorHex = string.IsNullOrWhiteSpace(TxtCrosshairHex.Text) ? "#00FF66" : TxtCrosshairHex.Text.Trim();
            Settings.CrosshairSize = SldCHSize.Value;
            Settings.CrosshairThickness = SldCHThickness.Value;
            Settings.CrosshairGap = SldCHGap.Value;
            Settings.CrosshairDotSize = SldCHDot.Value;
            Settings.CrosshairOpacity = SldCHOpacity.Value;
            Settings.CrosshairOffsetX = SldCHOffsetX.Value;
            Settings.CrosshairOffsetY = SldCHOffsetY.Value;
            Settings.CrosshairOutline = ChkCHOutline.IsChecked == true;
            Settings.CrosshairHideWhenCursor = ChkCHHideOnCursor.IsChecked == true;

            Settings.EnableTracers = ChkTracers.IsChecked == true;
            Settings.TracerColorHex = string.IsNullOrWhiteSpace(TxtTracerHex.Text) ? "#2F80ED" : TxtTracerHex.Text.Trim();
            Settings.TracerThickness = SldTracerThick.Value;
            Settings.TracerTrailMs = SldTracerTrail.Value;
            Settings.TracerFireIntervalMs = SldTracerInterval.Value;
            Settings.TracerRequireAudio = ChkTracerAudio.IsChecked == true;

            Settings.EnableGammaControl = ChkGamma.IsChecked == true;
            Settings.GammaBrightness = SldGamma.Value;
            Settings.BlueShift = SldBlueShift.Value;
            Settings.NightMaskStrength = SldMaskStrength.Value;

            Settings.OverlayFps = (int)SldOverlayFps.Value;
            Settings.RenderScaleDiv = (int)SldRenderScale.Value;
            Settings.ForceBorderless = ChkBorderless.IsChecked == true;

            Settings.DuckExternalAudio = ChkDuck.IsChecked == true;
            Settings.ExternalVolume = SldExternalVol.Value;
        }

        private void SaveSettingsToDisk()
        {
            try
            {
                string dir = Path.GetDirectoryName(_settingsPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(_settingsPath,
                    JsonSerializer.Serialize(Settings, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            ReadFromUi();
            SaveSettingsToDisk();
            PushToOverlay();
            LblStatus.Text = "Settings Saved";
        }

        private void BtnStart_Click(object sender, RoutedEventArgs e)
        {
            ReadFromUi();
            SaveSettingsToDisk();

            if (_overlay == null)
            {
                _overlay = new OverlayWindow { Settings = Settings };
                _overlay.OnRequestMenu = () =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        WindowState = WindowState.Normal;
                        Activate();
                        Topmost = true;
                        Topmost = false;
                    });
                };
                _overlay.Show();
                LblStatus.Text = "Overlay: Active (Insert = Menu)";
                StatusDot.Fill = new SolidColorBrush(Color.FromRgb(34, 197, 94));
                WindowState = WindowState.Minimized;
            }
            else
            {
                _overlay.Close();
                _overlay = null;
                LblStatus.Text = "Overlay: Ready";
            }
        }

        private void BtnLaunchGame_Click(object sender, RoutedEventArgs e)
        {
            if (GameLauncher.LaunchOrFocus(out string msg))
            {
                LblStatus.Text = msg;
            }
            else
            {
                var dlg = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "Select ROBRUN.exe",
                    Filter = "Executable (*.exe)|*.exe"
                };
                if (dlg.ShowDialog() == true)
                {
                    Settings.RobRunExePath = dlg.FileName;
                    SaveSettingsToDisk();
                    AppSettings.Current = Settings;
                    GameLauncher.LaunchOrFocus(out msg);
                    LblStatus.Text = msg;
                }
            }
        }

        private void BtnOpenSettingsFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "ROBRUNRedux");
                Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = dir,
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            _fpsTimer.Stop();
            _overlay?.Close();
            GammaRamp.Restore();
            Close();
        }
    }
}

using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
            _settingsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ROBRUNRedux", "settings.json");

            LoadSettings();
            AppSettings.Current = Settings;
            ApplyToUi();
            _loaded = true;

            _fpsTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(500)
            };
            _fpsTimer.Tick += (_, _) => UpdateFpsLabel();
            _fpsTimer.Start();
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }

        private void OnNavChecked(object sender, RoutedEventArgs e)
        {
            if (!_loaded || PageSky == null) return;
            if (sender is not RadioButton rb || rb.Tag is not string tag) return;

            PageSky.Visibility = tag == "Sky" ? Visibility.Visible : Visibility.Collapsed;
            PageColor.Visibility = tag == "Color" ? Visibility.Visible : Visibility.Collapsed;
            PagePerformance.Visibility = tag == "Performance" ? Visibility.Visible : Visibility.Collapsed;
            PageAudio.Visibility = tag == "Audio" ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnPresetChecked(object sender, RoutedEventArgs e)
        {
            if (!_loaded) return;
            ReadFromUi(updatePreset: true);
            PushToOverlay();
        }

        private void OnAnyToggleClick(object sender, RoutedEventArgs e)
        {
            if (!_loaded) return;
            ReadFromUi(updatePreset: false);
            PushToOverlay();
        }

        private void OnAnySliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!_loaded) return;
            UpdatePercentLabels();
            ReadFromUi(updatePreset: false);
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

        private void UpdatePercentLabels()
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
        }

        private void LoadSettings()
        {
            try
            {
                if (File.Exists(_settingsPath))
                {
                    string json = File.ReadAllText(_settingsPath);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json);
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
            UpdatePreview();

            ChkGamma.IsChecked = Settings.EnableGammaControl;
            SldGamma.Value = Settings.GammaBrightness;
            SldBlueShift.Value = Settings.BlueShift;
            SldMaskStrength.Value = Settings.NightMaskStrength;

            SldOverlayFps.Value = Math.Clamp(Settings.OverlayFps, 15, 60);
            SldRenderScale.Value = Math.Clamp(Settings.RenderScaleDiv, 1, 4);
            ChkBorderless.IsChecked = Settings.ForceBorderless;

            ChkDuck.IsChecked = Settings.DuckExternalAudio;
            SldExternalVol.Value = Settings.ExternalVolume;

            UpdatePercentLabels();
        }

        private void ReadFromUi(bool updatePreset = true)
        {
            Settings.EnableNightSky = ChkSky.IsChecked == true;
            Settings.SkyOpacity = SldSkyOpacity.Value;
            Settings.EnableNightMask = ChkNightMask.IsChecked == true;
            Settings.EnableClouds = ChkClouds.IsChecked == true;
            Settings.EnableStars = ChkStars.IsChecked == true;
            Settings.CloudDensity = SldCloudDensity.Value;
            Settings.ParallaxSpeed = SldParallax.Value;

            if (updatePreset)
            {
                if (RbPresetLava.IsChecked == true) Settings.SkyPreset = 1;
                else if (RbPresetPurple.IsChecked == true) Settings.SkyPreset = 2;
                else Settings.SkyPreset = 0;
                UpdatePreview();
            }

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

        private void UpdatePreview()
        {
            if (SkyPreviewBorder == null) return;

            if (RbPresetLava.IsChecked == true)
                SkyPreviewBorder.Background = new LinearGradientBrush(
                    Color.FromRgb(26, 8, 8), Color.FromRgb(214, 74, 24), 90);
            else if (RbPresetPurple.IsChecked == true)
                SkyPreviewBorder.Background = new LinearGradientBrush(
                    Color.FromRgb(14, 8, 42), Color.FromRgb(136, 58, 186), 90);
            else
                SkyPreviewBorder.Background = new LinearGradientBrush(
                    Color.FromRgb(6, 16, 40), Color.FromRgb(36, 78, 148), 90);
        }

        private void SaveSettingsToDisk()
        {
            try
            {
                string dir = Path.GetDirectoryName(_settingsPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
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
                _overlay.Show();
                LblStatus.Text = "Overlay: Active";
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

        private void UpdateFpsLabel()
        {
            if (_overlay != null)
                LblFps.Text = $"FPS: {_overlay.CurrentOverlayFps}";
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            _fpsTimer.Stop();
            if (_overlay != null)
            {
                _overlay.Close();
                _overlay = null;
            }
            GammaRamp.Restore();
            Close();
        }
    }
}

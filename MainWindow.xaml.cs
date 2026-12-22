using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        private WardrobeCatalog _catalog;
        private List<WardrobeItem> _allItems = new List<WardrobeItem>();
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
            InitCatalog();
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

            // Пульсация зелёной точки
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

        private void InitCatalog()
        {
            _catalog = new WardrobeCatalog();
            _catalog.Load();
            _allItems = _catalog.Items;

            if (CmbCategory != null)
            {
                CmbCategory.Items.Clear();
                foreach (var cat in _catalog.Categories) CmbCategory.Items.Add(cat);
                CmbCategory.SelectedIndex = 0;
            }
            ApplyWardrobeFilter();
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
                "Wardrobe" => PageWardrobe,
                "Tracers" => PageTracers,
                "Color" => PageColor,
                "Performance" => PagePerformance,
                "Audio" => PageAudio,
                "About" => PageAbout,
                _ => PageSky
            };

            PageSky.Visibility = Visibility.Collapsed;
            PageWardrobe.Visibility = Visibility.Collapsed;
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

        private void OnFilterChanged(object sender, EventArgs e)
        {
            if (!_loaded) return;
            ApplyWardrobeFilter();
        }

        private void BtnRefreshWardrobe_Click(object sender, RoutedEventArgs e)
        {
            _catalog?.Load();
            _allItems = _catalog?.Items ?? new List<WardrobeItem>();
            if (CmbCategory != null)
            {
                CmbCategory.Items.Clear();
                foreach (var cat in _catalog.Categories) CmbCategory.Items.Add(cat);
                CmbCategory.SelectedIndex = 0;
            }
            ApplyWardrobeFilter();
        }

        private void ApplyWardrobeFilter()
        {
            if (LstWardrobe == null) return;
            string search = (TxtSearch?.Text ?? "").Trim().ToLowerInvariant();
            string cat = CmbCategory?.SelectedItem as string ?? "All";

            var filtered = _allItems.Where(it =>
                (cat == "All" || string.Equals(it.Category, cat, StringComparison.OrdinalIgnoreCase)) &&
                (search.Length == 0 || (it.Name ?? "").ToLowerInvariant().Contains(search))
            ).ToList();

            LstWardrobe.ItemsSource = filtered;
        }

        private void OnWardrobeSelected(object sender, SelectionChangedEventArgs e)
        {
            if (!_loaded) return;
            if (LstWardrobe.SelectedItem is WardrobeItem item)
            {
                Settings.EquippedItemId = item.Id;
                LblEquipped.Text = $"Equipped: {item.Name}";
                _overlay?.ApplyOutfit(item.Id);
                PushToOverlay();
            }
        }

        private void BtnUnequip_Click(object sender, RoutedEventArgs e)
        {
            Settings.EquippedItemId = "";
            LblEquipped.Text = "Equipped: none";
            LstWardrobe.SelectedItem = null;
            _overlay?.ApplyOutfit("");
            PushToOverlay();
        }

        private void BtnResetAnchor_Click(object sender, RoutedEventArgs e)
        {
            SldAnchorX.Value = 0.30;
            SldAnchorY.Value = 0.62;
            SldOffX.Value = 0;
            SldOffY.Value = 0;
            SldScale.Value = 1.0;
            SldMouseParallax.Value = 0.35;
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
            if (LblAnchorX != null) LblAnchorX.Text = $"{SldAnchorX.Value:F2}";
            if (LblAnchorY != null) LblAnchorY.Text = $"{SldAnchorY.Value:F2}";
            if (LblOffX != null) LblOffX.Text = $"{(int)SldOffX.Value}";
            if (LblOffY != null) LblOffY.Text = $"{(int)SldOffY.Value}";
            if (LblScale != null) LblScale.Text = $"{SldScale.Value:F2}";
            if (LblMouseParallax != null) LblMouseParallax.Text = $"{SldMouseParallax.Value:F2}";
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

            ChkWardrobe.IsChecked = Settings.EnableWardrobe;
            SldAnchorX.Value = Settings.AnchorX;
            SldAnchorY.Value = Settings.AnchorY;
            SldOffX.Value = Math.Clamp(Settings.WardrobeOffsetX, -300, 300);
            SldOffY.Value = Math.Clamp(Settings.WardrobeOffsetY, -300, 300);
            SldScale.Value = Math.Clamp(Settings.WardrobeScale, 0.2, 3.0);
            SldMouseParallax.Value = Math.Clamp(Settings.MouseParallaxFactor, 0, 1);

            ChkTracers.IsChecked = Settings.EnableTracers;
            if (TxtTracerHex != null) TxtTracerHex.Text = Settings.TracerColorHex;
            SldTracerThick.Value = Math.Clamp(Settings.TracerThickness, 1, 8);
            SldTracerTrail.Value = Math.Clamp(Settings.TracerTrailMs, 80, 400);
            SldTracerInterval.Value = Math.Clamp(Settings.TracerFireIntervalMs, 40, 300);

            ChkGamma.IsChecked = Settings.EnableGammaControl;
            SldGamma.Value = Settings.GammaBrightness;
            SldBlueShift.Value = Settings.BlueShift;
            SldMaskStrength.Value = Settings.NightMaskStrength;

            SldOverlayFps.Value = Math.Clamp(Settings.OverlayFps, 15, 60);
            SldRenderScale.Value = Math.Clamp(Settings.RenderScaleDiv, 1, 4);
            ChkBorderless.IsChecked = Settings.ForceBorderless;

            ChkDuck.IsChecked = Settings.DuckExternalAudio;
            SldExternalVol.Value = Settings.ExternalVolume;

            if (!string.IsNullOrEmpty(Settings.EquippedItemId))
                LblEquipped.Text = $"Equipped: {Settings.EquippedItemId}";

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

            Settings.EnableWardrobe = ChkWardrobe.IsChecked == true;
            Settings.AnchorX = SldAnchorX.Value;
            Settings.AnchorY = SldAnchorY.Value;
            Settings.WardrobeOffsetX = SldOffX.Value;
            Settings.WardrobeOffsetY = SldOffY.Value;
            Settings.WardrobeScale = SldScale.Value;
            Settings.MouseParallaxFactor = SldMouseParallax.Value;

            Settings.EnableTracers = ChkTracers.IsChecked == true;
            Settings.TracerColorHex = string.IsNullOrWhiteSpace(TxtTracerHex.Text) ? "#2F80ED" : TxtTracerHex.Text.Trim();
            Settings.TracerThickness = SldTracerThick.Value;
            Settings.TracerTrailMs = SldTracerTrail.Value;
            Settings.TracerFireIntervalMs = SldTracerInterval.Value;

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
                _overlay = new OverlayWindow(_catalog) { Settings = Settings };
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

        private void BtnOpenSkins_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Skins");
                if (Directory.Exists(path))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = path,
                        UseShellExecute = true
                    });
                }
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
            _catalog?.Dispose();
            GammaRamp.Restore();
            Close();
        }
    }
}

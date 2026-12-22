using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;

namespace ROBRUNRedux
{
    public partial class MainWindow : Window
    {
        public AppSettings Settings { get; private set; } = new AppSettings();
        private OverlayWindow? _overlay;
        private readonly string _settingsPath;

        public MainWindow()
        {
            InitializeComponent();
            _settingsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ROBRUNRedux", "settings.json");

            LoadSettings();
            ApplyToUi();
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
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
            catch
            {
            }
        }

        private void ApplyToUi()
        {
            ChkSky.IsChecked = Settings.EnableCustomSky;
            SldCloud.Value = Settings.CloudDensity;
            SldParallax.Value = Settings.ParallaxSpeed;
            ChkGamma.IsChecked = Settings.EnableGammaControl;
            SldGamma.Value = Settings.GammaBrightness * 100.0;
            SldBlue.Value = Settings.BlueShift;
            SldOverlayFps.Value = Settings.OverlayFps;
            ChkDuck.IsChecked = Settings.DuckExternalAudio;
        }

        private void ReadFromUi()
        {
            Settings.EnableCustomSky = ChkSky.IsChecked == true;
            Settings.CloudDensity = SldCloud.Value;
            Settings.ParallaxSpeed = SldParallax.Value;
            Settings.EnableGammaControl = ChkGamma.IsChecked == true;
            Settings.GammaBrightness = SldGamma.Value / 100.0;
            Settings.BlueShift = SldBlue.Value;
            Settings.OverlayFps = (int)SldOverlayFps.Value;
            Settings.DuckExternalAudio = ChkDuck.IsChecked == true;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            ReadFromUi();
            try
            {
                string dir = Path.GetDirectoryName(_settingsPath)!;
                Directory.CreateDirectory(dir);
                File.WriteAllText(_settingsPath, JsonSerializer.Serialize(Settings, new JsonSerializerOptions { WriteIndented = true }));

                if (_overlay != null)
                    _overlay.Settings = Settings;
            }
            catch
            {
            }
        }

        private void BtnToggle_Click(object sender, RoutedEventArgs e)
        {
            ReadFromUi();

            if (_overlay == null)
            {
                _overlay = new OverlayWindow { Settings = Settings };
                _overlay.Show();
                BtnToggle.Content = "Остановить оверлей";
                WindowState = WindowState.Minimized;
            }
            else
            {
                _overlay.Close();
                _overlay = null;
                BtnToggle.Content = "Запустить оверлей";
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            _overlay?.Close();
            GammaRamp.Restore();
            Close();
        }
    }
}

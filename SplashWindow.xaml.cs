using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using ShapePath = System.Windows.Shapes.Path;

namespace ROBRUNRedux
{
    public partial class SplashWindow : Window
    {
        public event EventHandler Completed;

        private const double Duration = 7.0;
        private const double ImpactTime = 3.2;
        private const double MusicFadeStart = 5.0;
        private const double MusicFadeEnd = 6.5;

        private const string LogoFileName = "file_00000000802482468db58ebf3a78cf59.png";
        private const string AudioFileName = "cbb8fe124aaeb78.mp3";

        private readonly Stopwatch _sw = new Stopwatch();
        private DispatcherTimer _timer;
        private DropShadowEffect _logoGlow;

        private bool _running;
        private bool _completed;
        private bool _impactDone;

        private MediaPlayer _mediaPlayer;
        private readonly Random _rng = new Random(2026);

        private struct Spark
        {
            public double X, Y;
            public double Vx, Vy;
            public double Size;
            public double Life;
            public Color Color;
            public bool IsFragment;
            public double Angle;
            public double RotSpeed;
        }

        private readonly List<Spark> _sparks = new List<Spark>();

        private const double MeetX = 640.0;
        private const double MeetY = 360.0;

        private const double B1StartX = -380.0, B1StartY = 590.0;
        private const double B2StartX = 1660.0, B2StartY = 130.0;

        private struct AirParticle
        {
            public double Y;
            public double Speed;
            public double Length;
            public double Offset;
            public double Thickness;
            public byte Alpha;
            public double Slope;
        }

        private AirParticle[] _airParticles;

        public SplashWindow()
        {
            InitializeComponent();

            // Полный запрет пропуска с клавиатуры
            PreviewKeyDown += (_, e) => { e.Handled = true; };

            _logoGlow = new DropShadowEffect
            {
                Color = Color.FromRgb(255, 22, 22),
                BlurRadius = 36,
                ShadowDepth = 0,
                Opacity = 0.0
            };
            LogoImage.Effect = _logoGlow;

            InitAirParticles();
            LoadAssets();

            Loaded += OnLoaded;
            Closed += OnClosed;
        }

        private void InitAirParticles()
        {
            _airParticles = new AirParticle[28];
            for (int i = 0; i < _airParticles.Length; i++)
            {
                _airParticles[i] = new AirParticle
                {
                    Y = 40 + (i * 53.0) % 640,
                    Speed = 520 + (i * 113) % 650,
                    Length = 130 + (i * 79) % 280,
                    Offset = i * 197.0,
                    Thickness = 0.9 + (i % 3) * 0.7,
                    Alpha = (byte)(34 + (i % 4) * 18),
                    Slope = -0.12 - (i % 3) * 0.04
                };
            }
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _running = true;
            _sw.Restart();

            PlayIntroAudio();
            SafeApplyFrame(0.0);

            _timer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(16)
            };
            _timer.Tick += OnTick;
            _timer.Start();

            Activate();
            Focus();
        }

        private void OnClosed(object sender, EventArgs e)
        {
            _running = false;
            try { _timer?.Stop(); } catch { }
            try { _mediaPlayer?.Stop(); _mediaPlayer?.Close(); } catch { }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!_running || _completed) return;

            double t = _sw.Elapsed.TotalSeconds;

            if (t >= Duration)
            {
                SafeApplyFrame(Duration);
                CompleteSplash();
                return;
            }

            SafeApplyFrame(t);
        }

        private void SafeApplyFrame(double t)
        {
            try { ApplyFrame(t); } catch { }
        }

        private void CompleteSplash()
        {
            if (_completed) return;
            _completed = true;
            _running = false;

            try { _timer?.Stop(); } catch { }
            try { _mediaPlayer?.Stop(); } catch { }

            try { Completed?.Invoke(this, EventArgs.Empty); } catch { }
            try { Close(); } catch { }
        }

        // ================= РЕСУРСЫ =================
        private void LoadAssets()
        {
            BitmapSource logo = LoadBitmap(LogoFileName);
            if (logo != null)
                LogoImage.Source = RemoveBlackBackground(logo);
        }

        private static string FindFile(string fileName)
        {
            try
            {
                string baseDir = AppContext.BaseDirectory;
                string[] candidates =
                {
                    System.IO.Path.Combine(baseDir, fileName),
                    System.IO.Path.Combine(baseDir, "Resources", fileName),
                    System.IO.Path.Combine(Environment.CurrentDirectory, fileName),
                    System.IO.Path.Combine(Environment.CurrentDirectory, "Resources", fileName)
                };

                foreach (var c in candidates)
                    if (File.Exists(c)) return c;
            }
            catch { }
            return null;
        }

        private static BitmapSource LoadBitmap(string fileName)
        {
            try
            {
                string path = FindFile(fileName);
                if (path != null)
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(path, UriKind.Absolute);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }

                var res = new BitmapImage();
                res.BeginInit();
                res.UriSource = new Uri($"pack://application:,,,/{fileName}", UriKind.Absolute);
                res.CacheOption = BitmapCacheOption.OnLoad;
                res.EndInit();
                res.Freeze();
                return res;
            }
            catch { return null; }
        }

        private static BitmapSource RemoveBlackBackground(BitmapSource source)
        {
            try
            {
                var formatted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
                int width = formatted.PixelWidth;
                int height = formatted.PixelHeight;
                int stride = width * 4;

                byte[] pixels = new byte[stride * height];
                formatted.CopyPixels(pixels, stride, 0);

                for (int i = 0; i < pixels.Length; i += 4)
                {
                    byte b = pixels[i];
                    byte g = pixels[i + 1];
                    byte r = pixels[i + 2];

                    int maxRgb = Math.Max(r, Math.Max(g, b));
                    byte alpha;

                    if (maxRgb <= 16)
                    {
                        alpha = 0;
                    }
                    else if (maxRgb < 64)
                    {
                        alpha = (byte)((maxRgb - 16) * 255 / (64 - 16));
                        if (r > 24 && r > g * 1.45 && r > b * 1.45)
                        {
                            int boost = (int)(alpha * 1.45);
                            if (boost > 255) boost = 255;
                            alpha = (byte)boost;
                        }
                    }
                    else
                    {
                        alpha = 255;
                    }

                    pixels[i + 3] = alpha;
                }

                var result = BitmapSource.Create(
                    width, height, formatted.DpiX, formatted.DpiY,
                    PixelFormats.Bgra32, null, pixels, stride);
                result.Freeze();
                return result;
            }
            catch { return source; }
        }

        private void PlayIntroAudio()
        {
            try
            {
                string path = FindFile(AudioFileName);
                _mediaPlayer = new MediaPlayer();

                if (path != null)
                    _mediaPlayer.Open(new Uri(path, UriKind.Absolute));
                else
                    _mediaPlayer.Open(new Uri("pack://application:,,,/" + AudioFileName, UriKind.Absolute));

                _mediaPlayer.Volume = 1.0;
                _mediaPlayer.Play();
            }
            catch { }
        }

        // ================= ГЛАВНЫЙ КАДР =================
        private void ApplyFrame(double t)
        {
            // 1. Камера и тряска
            double shakeX = 0, shakeY = 0, shakeRot = 0;
            double camScale = 1.0;
            double camTx = 0, camTy = 0, camRot = 0;

            if (t < 2.4)
            {
                double u = t / 2.4;
                camScale = 1.0 + 0.065 * u;
                camTx = Math.Sin(t * 1.4) * 6;
                camTy = Math.Cos(t * 1.1) * 4;
                shakeX = Math.Sin(t * 52.0) * 1.2;
                shakeY = Math.Cos(t * 47.0) * 1.0;
            }
            else if (t < ImpactTime)
            {
                double u = (t - 2.4) / (ImpactTime - 2.4);
                double ease = u * u * (3.0 - 2.0 * u);
                camScale = 1.065 + 0.185 * ease;
                camTx = Math.Sin(t * 1.4) * 6 * (1 - ease);
                camTy = Math.Cos(t * 1.1) * 4 * (1 - ease);
                camRot = Math.Sin(t * 7.0) * 0.25 * u;

                shakeX = Math.Sin(t * 85.0) * (2.0 + 4.5 * u);
                shakeY = Math.Cos(t * 91.0) * (1.8 + 3.8 * u);
                shakeRot = Math.Sin(t * 63.0) * 0.28 * u;
            }
            else
            {
                camScale = 1.25;
                double dt = t - ImpactTime;
                double decay = Math.Exp(-dt * 5.2);

                shakeX = Math.Sin(dt * 120.0) * 36.0 * decay + Math.Sin(t * 17.0) * 1.1;
                shakeY = Math.Cos(dt * 130.0) * 30.0 * decay + Math.Cos(t * 15.0) * 1.0;
                shakeRot = Math.Sin(dt * 95.0) * 2.5 * decay + Math.Sin(t * 9.0) * 0.1;
            }

            CamScale.ScaleX = camScale;
            CamScale.ScaleY = camScale;
            CamTranslate.X = camTx;
            CamTranslate.Y = camTy;
            CamRotate.Angle = camRot;

            ShakeTranslate.X = shakeX;
            ShakeTranslate.Y = shakeY;
            ShakeRotate.Angle = shakeRot;

            // 2. Фоновый воздух
            RenderAirflowBackground(t);

            // 3. Полицейские фары / мигалки
            RenderPoliceLights(t);

            // 4. Пули до столкновения
            BulletsCanvas.Children.Clear();
            if (t < ImpactTime)
            {
                RenderBulletAndStream(t, true);
                RenderBulletAndStream(t, false);
            }

            // 5. Взрыв
            ExplosionCanvas.Children.Clear();
            if (t >= ImpactTime)
                RenderExplosion(t - ImpactTime);

            // 6. Вспышка столкновения
            if (t >= ImpactTime && t < ImpactTime + 0.45)
            {
                double dt = t - ImpactTime;
                double flash = Math.Exp(-dt * 14.0);
                CollisionFlash.Opacity = Math.Clamp(flash * 1.05, 0, 1);
            }
            else
            {
                CollisionFlash.Opacity = 0;
            }

            // 7. Логотип
            double logoStart = ImpactTime + 0.12; // 3.32s
            double logoHit = ImpactTime + 0.55;   // 3.75s

            if (t < logoStart)
            {
                LogoImage.Opacity = 0;
                LogoScale.ScaleX = 2.6;
                LogoScale.ScaleY = 2.6;
                _logoGlow.Opacity = 0;
            }
            else if (t < logoHit)
            {
                double u = (t - logoStart) / (logoHit - logoStart);
                double easeOut = 1.0 - Math.Pow(1.0 - u, 3.0);

                LogoImage.Opacity = Math.Clamp(u * 3.2, 0, 1);
                double scale = 2.6 - 1.6 * easeOut;
                LogoScale.ScaleX = scale;
                LogoScale.ScaleY = scale;
                LogoRotate.Angle = (1.0 - u) * -7.0;

                _logoGlow.BlurRadius = 36;
                _logoGlow.Opacity = 0.7 * easeOut;
            }
            else
            {
                double dt = t - logoHit;

                double recoil = Math.Exp(-dt * 14.0) * Math.Sin(dt * 40.0) * 0.04;
                double pulse = 1.0 + 0.014 * Math.Sin(dt * 6.2);

                LogoScale.ScaleX = 1.0 + recoil + (pulse - 1.0);
                LogoScale.ScaleY = 1.0 + recoil + (pulse - 1.0);
                LogoRotate.Angle = Math.Sin(dt * 18.0) * 0.35 * Math.Exp(-dt * 5.0);
                LogoImage.Opacity = 1.0;

                double glowPulse = 0.5 + 0.5 * Math.Sin(dt * 6.2);
                _logoGlow.BlurRadius = 24 + 28 * glowPulse;
                _logoGlow.Opacity = 0.55 + 0.45 * glowPulse;
            }

            // 8. HUD загрузки: сразу после появления логотипа и до конца 7.0s (после затухания музыки на 6.5s)
            double hudAppearStart = ImpactTime + 0.25; // 3.45s — сразу с появлением логотипа
            double progressStart = ImpactTime + 0.30;  // 3.50s
            double progressEnd = Duration;             // 7.00s (после музыки 6.5s)

            if (t < hudAppearStart)
            {
                LoadingHud.Opacity = 0;
            }
            else
            {
                double appear = Math.Clamp((t - hudAppearStart) / 0.28, 0, 1);
                LoadingHud.Opacity = appear;

                double prog = Math.Clamp((t - progressStart) / (progressEnd - progressStart), 0, 1);
                // Плавная кривая заполнения, чтобы к 6.5s (затухание музыки) было ~92%, а к 7.0s — ровно 100%
                double easedProg = Math.Pow(prog, 0.92);
                double barWidth = 820.0 * easedProg;

                ProgressFill.Width = barWidth;
                ProgressGloss.Width = Math.Max(0, barWidth - 4);

                int pct = (int)Math.Round(easedProg * 100.0);
                PercentText.Text = $"{pct}%";

                if (pct < 30) StatusText.Text = "ИНИЦИАЛИЗАЦИЯ СИСТЕМЫ...";
                else if (pct < 65) StatusText.Text = "СИНХРОНИЗАЦИЯ ОВЕРЛЕЯ...";
                else if (pct < 95) StatusText.Text = "КАЛИБРОВКА ПРОФИЛЕЙ...";
                else StatusText.Text = "ГОТОВО К ЗАПУСКУ";
            }

            // 9. Музыка: 0.0–5.0 полная громкость, 5.0–6.5 плавное затухание в 0, 6.5–7.0 тишина
            try
            {
                if (_mediaPlayer != null)
                {
                    if (t < MusicFadeStart)
                    {
                        _mediaPlayer.Volume = 1.0;
                    }
                    else if (t < MusicFadeEnd)
                    {
                        double u = (t - MusicFadeStart) / (MusicFadeEnd - MusicFadeStart);
                        double curve = Math.Pow(1.0 - u, 1.5);
                        _mediaPlayer.Volume = Math.Clamp(curve, 0.0, 1.0);
                    }
                    else
                    {
                        _mediaPlayer.Volume = 0.0;
                    }
                }
            }
            catch { }
        }

        // ================= ФОНОВЫЕ СКОРОСТНЫЕ ЛИНИИ =================
        private void RenderAirflowBackground(double t)
        {
            AirFlowCanvas.Children.Clear();

            double fadeOut = t < ImpactTime ? 1.0 : Math.Max(0.0, 1.0 - (t - ImpactTime) * 2.8);
            if (fadeOut <= 0.02 || _airParticles == null) return;

            for (int i = 0; i < _airParticles.Length; i++)
            {
                var p = _airParticles[i];
                double x = ((t * p.Speed + p.Offset) % 1650.0) - 220.0;
                double y = p.Y + x * p.Slope * 0.25;

                byte a = (byte)Math.Clamp(p.Alpha * fadeOut, 0, 255);

                AirFlowCanvas.Children.Add(new Line
                {
                    X1 = x,
                    Y1 = y,
                    X2 = x + p.Length,
                    Y2 = y + p.Length * p.Slope,
                    Stroke = new SolidColorBrush(Color.FromArgb(a, 150, 198, 255)),
                    StrokeThickness = p.Thickness,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
            }
        }

        // ================= ПОЛИЦЕЙСКИЕ ФАРЫ / МИГАЛКИ =================
        private void RenderPoliceLights(double t)
        {
            PoliceBackCanvas.Children.Clear();
            PoliceBeamsCanvas.Children.Clear();
            PoliceFrontCanvas.Children.Clear();
            PoliceLogoOverlayCanvas.Children.Clear();

            double intensity;
            if (t < 1.4) intensity = 0.0;
            else if (t < 3.4) intensity = Math.Clamp((t - 1.4) / 2.0, 0, 1) * 0.78;
            else intensity = 1.0;

            if (intensity <= 0.01) return;

            double cycle = t % 0.56;

            double redPulse =
                Pulse(cycle, 0.00, 0.08) +
                Pulse(cycle, 0.14, 0.08) +
                Pulse(cycle, 0.28, 0.08);

            double bluePulse =
                Pulse(cycle, 0.07, 0.08) +
                Pulse(cycle, 0.21, 0.08) +
                Pulse(cycle, 0.35, 0.08);

            redPulse = Math.Clamp(redPulse, 0, 1) * intensity;
            bluePulse = Math.Clamp(bluePulse, 0, 1) * intensity;

            double ambientR = Math.Clamp(redPulse * 0.85 + intensity * 0.14, 0, 1);
            double ambientB = Math.Clamp(bluePulse * 0.85 + intensity * 0.14, 0, 1);

            AddCornerGlow(PoliceBackCanvas, new Point(0, 380), 560, Color.FromRgb(255, 20, 30), ambientR * 0.55);
            AddCornerGlow(PoliceBackCanvas, new Point(1280, 340), 560, Color.FromRgb(30, 110, 255), ambientB * 0.55);

            double sweepR = Math.Sin(t * 11.0) * 8.0;
            double sweepB = Math.Cos(t * 10.2) * 8.0;

            DrawVolumetricBeam(
                PoliceBeamsCanvas,
                new Point(-40, 90),
                new Point(720 + sweepR, 390),
                130,
                Color.FromRgb(255, 24, 36),
                redPulse * 0.72);

            DrawVolumetricBeam(
                PoliceBeamsCanvas,
                new Point(1320, 70),
                new Point(560 + sweepB, 390),
                130,
                Color.FromRgb(28, 118, 255),
                bluePulse * 0.72);

            DrawVolumetricBeam(
                PoliceBeamsCanvas,
                new Point(-30, 660),
                new Point(620 - sweepR * 0.6, 330),
                110,
                Color.FromRgb(255, 30, 45),
                redPulse * 0.45);

            DrawVolumetricBeam(
                PoliceBeamsCanvas,
                new Point(1310, 640),
                new Point(660 - sweepB * 0.6, 330),
                110,
                Color.FromRgb(35, 130, 255),
                bluePulse * 0.45);

            if (redPulse > 0.05)
            {
                DrawHorizontalStrobe(PoliceFrontCanvas, 360, 18, Color.FromRgb(255, 35, 45), redPulse * 0.5, t, true);
            }

            if (bluePulse > 0.05)
            {
                DrawHorizontalStrobe(PoliceFrontCanvas, 360, 18, Color.FromRgb(40, 140, 255), bluePulse * 0.5, t, false);
            }

            if (t > ImpactTime + 0.25)
            {
                double logoIn = Math.Clamp((t - (ImpactTime + 0.25)) / 0.4, 0, 1);

                if (ambientR > 0.05)
                {
                    var redWash = new Rectangle
                    {
                        Width = 1280,
                        Height = 720,
                        Opacity = ambientR * 0.16 * logoIn
                    };
                    var rb = new RadialGradientBrush
                    {
                        Center = new Point(0.25, 0.5),
                        GradientOrigin = new Point(0.25, 0.5),
                        RadiusX = 0.55,
                        RadiusY = 0.65
                    };
                    rb.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 20, 35), 0.0));
                    rb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 0, 0), 1.0));
                    redWash.Fill = rb;
                    PoliceLogoOverlayCanvas.Children.Add(redWash);
                }

                if (ambientB > 0.05)
                {
                    var blueWash = new Rectangle
                    {
                        Width = 1280,
                        Height = 720,
                        Opacity = ambientB * 0.16 * logoIn
                    };
                    var bb = new RadialGradientBrush
                    {
                        Center = new Point(0.75, 0.5),
                        GradientOrigin = new Point(0.75, 0.5),
                        RadiusX = 0.55,
                        RadiusY = 0.65
                    };
                    bb.GradientStops.Add(new GradientStop(Color.FromArgb(255, 30, 115, 255), 0.0));
                    bb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 60, 255), 1.0));
                    blueWash.Fill = bb;
                    PoliceLogoOverlayCanvas.Children.Add(blueWash);
                }
            }
        }

        private static double Pulse(double value, double start, double width)
        {
            if (value >= start && value <= start + width)
            {
                double u = (value - start) / width;
                return Math.Sin(u * Math.PI);
            }
            return 0.0;
        }

        private static void AddCornerGlow(Canvas canvas, Point center, double radius, Color color, double opacity)
        {
            if (opacity <= 0.01) return;

            var glow = new Ellipse
            {
                Width = radius * 2,
                Height = radius * 2,
                Opacity = Math.Clamp(opacity, 0, 1),
                IsHitTestVisible = false
            };
            var brush = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.5),
                GradientOrigin = new Point(0.5, 0.5),
                RadiusX = 0.5,
                RadiusY = 0.5
            };
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(190, color.R, color.G, color.B), 0.0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(60, color.R, color.G, color.B), 0.45));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1.0));
            glow.Fill = brush;

            Canvas.SetLeft(glow, center.X - radius);
            Canvas.SetTop(glow, center.Y - radius);
            canvas.Children.Add(glow);
        }

        private static void DrawVolumetricBeam(Canvas canvas, Point origin, Point target, double endWidth, Color color, double opacity)
        {
            if (opacity <= 0.01) return;

            double dx = target.X - origin.X;
            double dy = target.Y - origin.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1) return;

            double nx = -dy / len;
            double ny = dx / len;

            var poly = new Polygon
            {
                Opacity = Math.Clamp(opacity, 0, 1),
                Points = new PointCollection
                {
                    new Point(origin.X + nx * 6, origin.Y + ny * 6),
                    new Point(target.X + nx * endWidth * 0.5, target.Y + ny * endWidth * 0.5),
                    new Point(target.X - nx * endWidth * 0.5, target.Y - ny * endWidth * 0.5),
                    new Point(origin.X - nx * 6, origin.Y - ny * 6)
                }
            };

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0)
            };
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(230, color.R, color.G, color.B), 0.0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(130, color.R, color.G, color.B), 0.35));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(35, color.R, color.G, color.B), 0.72));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1.0));
            poly.Fill = brush;

            canvas.Children.Add(poly);
        }

        private static void DrawHorizontalStrobe(Canvas canvas, double y, double thickness, Color color, double opacity, double t, bool isRed)
        {
            double xShift = isRed ? Math.Sin(t * 18.0) * 30.0 : Math.Cos(t * 18.0) * 30.0;

            var rect = new Rectangle
            {
                Width = 1280,
                Height = thickness * 4.5,
                Opacity = Math.Clamp(opacity, 0, 1)
            };
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5)
            };
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 0.0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(180, color.R, color.G, color.B), 0.28 + 0.05 * Math.Sin(t * 12.0 + (isRed ? 0 : 2))));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(240, 255, 255, 255), 0.5 + xShift * 0.0003));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(180, color.R, color.G, color.B), 0.72));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1.0));
            rect.Fill = brush;

            Canvas.SetLeft(rect, 0);
            Canvas.SetTop(rect, y - rect.Height / 2.0);
            canvas.Children.Add(rect);
        }

        // ================= ПУЛЯ + ПОТОК ВОЗДУХА =================
        private void RenderBulletAndStream(double t, bool isFirst)
        {
            double u = Math.Clamp(t / ImpactTime, 0.0, 1.0);
            double flightEase = Math.Pow(u, 0.92);

            double sx = isFirst ? B1StartX : B2StartX;
            double sy = isFirst ? B1StartY : B2StartY;

            double x = sx + (MeetX - sx) * flightEase;
            double y = sy + (MeetY - sy) * flightEase;

            double dx = MeetX - sx;
            double dy = MeetY - sy;
            double angleDeg = Math.Atan2(dy, dx) * 180.0 / Math.PI;

            var bulletRoot = new Canvas();
            Canvas.SetLeft(bulletRoot, x);
            Canvas.SetTop(bulletRoot, y);
            bulletRoot.RenderTransform = new RotateTransform(angleDeg, 0, 0);

            double trailLen = 440 + 130 * u;
            double halfW = 16 + 11 * u;

            var streamGeo = new StreamGeometry();
            using (var ctx = streamGeo.Open())
            {
                ctx.BeginFigure(new Point(-18, -4), true, true);
                ctx.LineTo(new Point(-trailLen, -halfW * 1.85), true, false);
                ctx.LineTo(new Point(-trailLen * 0.92, 0), true, false);
                ctx.LineTo(new Point(-trailLen, halfW * 1.85), true, false);
                ctx.LineTo(new Point(-18, 4), true, false);
            }
            streamGeo.Freeze();

            var streamBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5)
            };
            if (isFirst)
            {
                streamBrush.GradientStops.Add(new GradientStop(Color.FromArgb(180, 180, 225, 255), 0.0));
                streamBrush.GradientStops.Add(new GradientStop(Color.FromArgb(115, 110, 180, 255), 0.35));
                streamBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 80, 140, 255), 1.0));
            }
            else
            {
                streamBrush.GradientStops.Add(new GradientStop(Color.FromArgb(180, 255, 215, 175), 0.0));
                streamBrush.GradientStops.Add(new GradientStop(Color.FromArgb(115, 255, 150, 100), 0.35));
                streamBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 200, 90, 40), 1.0));
            }

            bulletRoot.Children.Add(new ShapePath { Data = streamGeo, Fill = streamBrush });

            var coreGeo = new StreamGeometry();
            using (var ctx = coreGeo.Open())
            {
                ctx.BeginFigure(new Point(-12, -2.2), true, true);
                ctx.LineTo(new Point(-trailLen * 0.82, -3.5), true, false);
                ctx.LineTo(new Point(-trailLen * 0.95, 0), true, false);
                ctx.LineTo(new Point(-trailLen * 0.82, 3.5), true, false);
                ctx.LineTo(new Point(-12, 2.2), true, false);
            }
            coreGeo.Freeze();

            bulletRoot.Children.Add(new ShapePath
            {
                Data = coreGeo,
                Fill = new SolidColorBrush(Color.FromArgb(215, 255, 255, 255))
            });

            for (int i = -2; i <= 2; i++)
            {
                if (i == 0) continue;
                double offsetY = i * 5.6;
                double lineStart = -24;
                double lineEnd = -trailLen * (0.65 + 0.1 * Math.Abs(i));
                double wave = Math.Sin(t * 40.0 + i * 1.7) * 2.6;

                bulletRoot.Children.Add(new Line
                {
                    X1 = lineStart,
                    Y1 = offsetY,
                    X2 = lineEnd,
                    Y2 = offsetY * 2.1 + wave,
                    Stroke = new SolidColorBrush(Color.FromArgb(155, 195, 232, 255)),
                    StrokeThickness = 1.2,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
            }

            for (int i = 0; i < 9; i++)
            {
                double pDist = ((t * 950.0 + i * 67.0) % trailLen);
                double px = -18 - pDist;
                double py = Math.Sin(i * 2.1 + t * 15.0) * 6.2;

                var part = new Ellipse
                {
                    Width = 2.6,
                    Height = 2.6,
                    Fill = new SolidColorBrush(Color.FromArgb(205, 215, 242, 255))
                };
                Canvas.SetLeft(part, px);
                Canvas.SetTop(part, py);
                bulletRoot.Children.Add(part);
            }

            for (int k = 0; k < 3; k++)
            {
                double coneOffset = 40 + k * 22;
                var cone = new Polygon
                {
                    Points = new PointCollection
                    {
                        new Point(36, 0),
                        new Point(-coneOffset, -22 - k * 8),
                        new Point(-coneOffset + 10, 0),
                        new Point(-coneOffset, 22 + k * 8)
                    },
                    Fill = new SolidColorBrush(Color.FromArgb(
                        k == 0 ? (byte)105 : k == 1 ? (byte)70 : (byte)40,
                        205, 238, 255))
                };
                bulletRoot.Children.Add(cone);
            }

            var bulletBody = new Canvas();

            var casingGeo = new StreamGeometry();
            using (var ctx = casingGeo.Open())
            {
                ctx.BeginFigure(new Point(-24, -6.2), true, true);
                ctx.LineTo(new Point(6, -6.2), true, false);
                ctx.LineTo(new Point(14, -4.8), true, false);
                ctx.LineTo(new Point(14, 4.8), true, false);
                ctx.LineTo(new Point(6, 6.2), true, false);
                ctx.LineTo(new Point(-24, 6.2), true, false);
                ctx.LineTo(new Point(-27, 4.0), true, false);
                ctx.LineTo(new Point(-27, -4.0), true, false);
            }
            casingGeo.Freeze();

            var casingBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            if (isFirst)
            {
                casingBrush.GradientStops.Add(new GradientStop(Color.FromRgb(65, 52, 30), 0.0));
                casingBrush.GradientStops.Add(new GradientStop(Color.FromRgb(218, 180, 96), 0.25));
                casingBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 242, 194), 0.45));
                casingBrush.GradientStops.Add(new GradientStop(Color.FromRgb(188, 146, 72), 0.7));
                casingBrush.GradientStops.Add(new GradientStop(Color.FromRgb(40, 30, 18), 1.0));
            }
            else
            {
                casingBrush.GradientStops.Add(new GradientStop(Color.FromRgb(30, 42, 60), 0.0));
                casingBrush.GradientStops.Add(new GradientStop(Color.FromRgb(160, 195, 230), 0.25));
                casingBrush.GradientStops.Add(new GradientStop(Color.FromRgb(240, 250, 255), 0.45));
                casingBrush.GradientStops.Add(new GradientStop(Color.FromRgb(120, 155, 195), 0.7));
                casingBrush.GradientStops.Add(new GradientStop(Color.FromRgb(18, 28, 44), 1.0));
            }

            bulletBody.Children.Add(new ShapePath
            {
                Data = casingGeo,
                Fill = casingBrush,
                Stroke = new SolidColorBrush(Color.FromRgb(40, 28, 12)),
                StrokeThickness = 0.8
            });

            var tipGeo = new StreamGeometry();
            using (var ctx = tipGeo.Open())
            {
                ctx.BeginFigure(new Point(13, -4.8), true, true);
                ctx.QuadraticBezierTo(new Point(28, -3.8), new Point(40, 0), true, false);
                ctx.QuadraticBezierTo(new Point(28, 3.8), new Point(13, 4.8), true, false);
            }
            tipGeo.Freeze();

            var tipBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            if (isFirst)
            {
                tipBrush.GradientStops.Add(new GradientStop(Color.FromRgb(110, 32, 16), 0.0));
                tipBrush.GradientStops.Add(new GradientStop(Color.FromRgb(238, 98, 48), 0.35));
                tipBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 214, 154), 0.55));
                tipBrush.GradientStops.Add(new GradientStop(Color.FromRgb(182, 62, 28), 0.8));
                tipBrush.GradientStops.Add(new GradientStop(Color.FromRgb(60, 16, 8), 1.0));
            }
            else
            {
                tipBrush.GradientStops.Add(new GradientStop(Color.FromRgb(40, 65, 105), 0.0));
                tipBrush.GradientStops.Add(new GradientStop(Color.FromRgb(110, 175, 245), 0.35));
                tipBrush.GradientStops.Add(new GradientStop(Color.FromRgb(215, 240, 255), 0.55));
                tipBrush.GradientStops.Add(new GradientStop(Color.FromRgb(75, 130, 200), 0.8));
                tipBrush.GradientStops.Add(new GradientStop(Color.FromRgb(20, 40, 80), 1.0));
            }

            bulletBody.Children.Add(new ShapePath
            {
                Data = tipGeo,
                Fill = tipBrush,
                Stroke = new SolidColorBrush(Color.FromRgb(55, 18, 8)),
                StrokeThickness = 0.8
            });

            bulletBody.Children.Add(new Line
            {
                X1 = 5,
                Y1 = -6.0,
                X2 = 5,
                Y2 = 6.0,
                Stroke = new SolidColorBrush(Color.FromRgb(55, 38, 16)),
                StrokeThickness = 1.6
            });

            bulletBody.Children.Add(new Line
            {
                X1 = -6,
                Y1 = -6.0,
                X2 = -6,
                Y2 = 6.0,
                Stroke = new SolidColorBrush(Color.FromRgb(65, 45, 20)),
                StrokeThickness = 1.2
            });

            bulletBody.Children.Add(new Line
            {
                X1 = -23,
                Y1 = -3.2,
                X2 = 12,
                Y2 = -3.2,
                Stroke = new SolidColorBrush(Color.FromArgb(195, 255, 252, 235)),
                StrokeThickness = 1.3,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });

            bulletBody.Children.Add(new Line
            {
                X1 = 14,
                Y1 = -2.2,
                X2 = 34,
                Y2 = -0.6,
                Stroke = new SolidColorBrush(Color.FromArgb(225, 255, 238, 205)),
                StrokeThickness = 1.1,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });

            bulletBody.Effect = isFirst
                ? new DropShadowEffect { Color = Color.FromRgb(255, 180, 90), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.82 }
                : new DropShadowEffect { Color = Color.FromRgb(110, 195, 255), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.82 };

            bulletRoot.Children.Add(bulletBody);

            for (int i = 0; i < 4; i++)
            {
                double sxOff = -35 - ((t * 520 + i * 41) % 95);
                double syOff = Math.Sin(t * 35 + i * 2.0) * 5.2;
                var spark = new Ellipse
                {
                    Width = 2.2,
                    Height = 2.2,
                    Fill = new SolidColorBrush(Color.FromArgb(215, 255, 224, 155))
                };
                Canvas.SetLeft(spark, sxOff);
                Canvas.SetTop(spark, syOff);
                bulletRoot.Children.Add(spark);
            }

            BulletsCanvas.Children.Add(bulletRoot);
        }

        // ================= ВЗРЫВ И УДАРНАЯ ВОЛНА =================
        private void RenderExplosion(double dt)
        {
            if (dt < 0) return;

            for (int ring = 0; ring < 4; ring++)
            {
                double delay = ring * 0.055;
                double local = dt - delay;
                if (local < 0) continue;

                double maxLife = 0.65 + ring * 0.14;
                if (local > maxLife) continue;

                double u = local / maxLife;
                double radius = 18 + 260 * Math.Pow(u, 0.65);
                double opacity = (1.0 - u) * (ring == 0 ? 0.95 : 0.62);

                var ellipse = new Ellipse
                {
                    Width = radius * 2,
                    Height = radius * 2,
                    Stroke = new SolidColorBrush(Color.FromArgb(
                        (byte)Math.Clamp(opacity * 255, 0, 255),
                        255,
                        (byte)(192 - ring * 40),
                        (byte)(118 - ring * 25))),
                    StrokeThickness = 4.2 * (1.0 - u * 0.72)
                };
                Canvas.SetLeft(ellipse, MeetX - radius);
                Canvas.SetTop(ellipse, MeetY - radius);
                ExplosionCanvas.Children.Add(ellipse);
            }

            if (dt < 0.48)
            {
                double u = dt / 0.48;
                double coreR = 58 + 100 * u;
                double coreOpacity = Math.Pow(1.0 - u, 1.55);

                var core = new Ellipse
                {
                    Width = coreR * 2,
                    Height = coreR * 2,
                    Opacity = coreOpacity
                };
                var coreBrush = new RadialGradientBrush();
                coreBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 255, 255), 0.0));
                coreBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 232, 142), 0.3));
                coreBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 100, 30), 0.65));
                coreBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 160, 10, 0), 1.0));
                core.Fill = coreBrush;

                Canvas.SetLeft(core, MeetX - coreR);
                Canvas.SetTop(core, MeetY - coreR);
                ExplosionCanvas.Children.Add(core);
            }

            if (!_impactDone)
            {
                _impactDone = true;
                _sparks.Clear();

                for (int i = 0; i < 140; i++)
                {
                    double angle = _rng.NextDouble() * Math.PI * 2.0;
                    double speed = 150 + _rng.NextDouble() * 680.0;
                    bool isHot = _rng.NextDouble() > 0.4;
                    bool isFrag = _rng.NextDouble() > 0.72;

                    _sparks.Add(new Spark
                    {
                        X = MeetX,
                        Y = MeetY,
                        Vx = Math.Cos(angle) * speed,
                        Vy = Math.Sin(angle) * speed,
                        Size = isFrag ? 2.5 + _rng.NextDouble() * 4.0 : 1.4 + _rng.NextDouble() * 3.2,
                        Life = 0.55 + _rng.NextDouble() * 0.95,
                        Color = isHot
                            ? Color.FromRgb(255, (byte)(180 + _rng.Next(0, 75)), 80)
                            : Color.FromRgb(255, 85, 45),
                        IsFragment = isFrag,
                        Angle = _rng.NextDouble() * Math.PI * 2.0,
                        RotSpeed = (_rng.NextDouble() - 0.5) * 14.0
                    });
                }
            }

            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                var s = _sparks[i];
                if (dt > s.Life) continue;

                double local = dt;
                double drag = Math.Exp(-local * 2.15);
                double px = s.X + s.Vx * (1.0 - drag) / 2.15 * 1.82;
                double py = s.Y + s.Vy * (1.0 - drag) / 2.15 * 1.82 + 145.0 * local * local;

                double opacity = Math.Clamp(1.0 - local / s.Life, 0, 1);

                if (s.IsFragment)
                {
                    var frag = new Rectangle
                    {
                        Width = s.Size * 2.1,
                        Height = s.Size * 0.85,
                        Fill = new SolidColorBrush(Color.FromArgb((byte)(opacity * 255), 80, 65, 55)),
                        Stroke = new SolidColorBrush(Color.FromArgb((byte)(opacity * 255), 255, 190, 110)),
                        StrokeThickness = 0.7,
                        RenderTransformOrigin = new Point(0.5, 0.5),
                        RenderTransform = new RotateTransform(s.Angle + s.RotSpeed * local * 57.3)
                    };
                    Canvas.SetLeft(frag, px - frag.Width / 2.0);
                    Canvas.SetTop(frag, py - frag.Height / 2.0);
                    ExplosionCanvas.Children.Add(frag);
                }
                else
                {
                    var line = new Line
                    {
                        X1 = px,
                        Y1 = py,
                        X2 = px - s.Vx * 0.028 * (1.0 - local / s.Life),
                        Y2 = py - s.Vy * 0.028 * (1.0 - local / s.Life),
                        Stroke = new SolidColorBrush(Color.FromArgb((byte)(opacity * 255), s.Color.R, s.Color.G, s.Color.B)),
                        StrokeThickness = s.Size * (0.5 + 0.5 * opacity),
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round
                    };
                    ExplosionCanvas.Children.Add(line);
                }
            }

            if (dt > 0.12 && dt < 1.9)
            {
                double smokeU = Math.Clamp((dt - 0.12) / 1.78, 0, 1);
                double smokeOpacity = Math.Sin(smokeU * Math.PI) * 0.36;

                var smoke = new Ellipse
                {
                    Width = 260 + 230 * smokeU,
                    Height = 180 + 170 * smokeU,
                    Opacity = smokeOpacity
                };
                var smokeBrush = new RadialGradientBrush();
                smokeBrush.GradientStops.Add(new GradientStop(Color.FromArgb(180, 42, 36, 48), 0.0));
                smokeBrush.GradientStops.Add(new GradientStop(Color.FromArgb(82, 26, 20, 32), 0.5));
                smokeBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 10, 10, 15), 1.0));
                smoke.Fill = smokeBrush;

                Canvas.SetLeft(smoke, MeetX - smoke.Width / 2.0);
                Canvas.SetTop(smoke, MeetY - smoke.Height / 2.0);
                ExplosionCanvas.Children.Add(smoke);
            }
        }
    }
}

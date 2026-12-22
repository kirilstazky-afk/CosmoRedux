using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ROBRUNRedux
{
    public partial class SplashWindow : Window
    {
        private readonly Random _rng = new Random(1337);
        private readonly Stopwatch _sw = Stopwatch.StartNew();
        private DispatcherTimer _uiTimer;

        public SplashWindow()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Closed += (_, _) => { if (_uiTimer != null) _uiTimer.Stop(); };
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            SpawnBokeh();
            SpawnFlare();

            // 1. Вспышка
            var flash = new DoubleAnimationUsingKeyFrames();
            flash.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            flash.KeyFrames.Add(new LinearDoubleKeyFrame(0.26, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
            flash.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(380))));
            Flash.BeginAnimation(UIElement.OpacityProperty, flash);

            // 2. Свечения
            GlowMain.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 0.95, TimeSpan.FromMilliseconds(820))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });

            GlowViolet.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 0.75, TimeSpan.FromMilliseconds(1100))
                {
                    BeginTime = TimeSpan.FromMilliseconds(180),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });

            GlowCore.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 0.80, TimeSpan.FromMilliseconds(620))
                {
                    BeginTime = TimeSpan.FromMilliseconds(100),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });

            // 3. Полярные сияния
            AnimateAurora(Aurora1, 180, 0.28, 4200);
            AnimateAurora(Aurora2, 260, 0.24, 5200);
            AnimateAurora(Aurora3, 220, 0.26, 4600);

            // 4. Диагональный луч
            BeamTranslate.X = -520;
            LightBeam.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 0.75, TimeSpan.FromMilliseconds(420))
                {
                    BeginTime = TimeSpan.FromMilliseconds(100),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });
            BeamTranslate.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(-520, 620, TimeSpan.FromMilliseconds(1350))
                {
                    BeginTime = TimeSpan.FromMilliseconds(100),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });

            // 5. Сканирующая линия
            ScanTranslate.Y = -300;
            var scanOp = new DoubleAnimationUsingKeyFrames();
            scanOp.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));
            scanOp.KeyFrames.Add(new LinearDoubleKeyFrame(0.45, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(380))));
            scanOp.KeyFrames.Add(new LinearDoubleKeyFrame(0.45, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1100))));
            scanOp.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1280))));
            ScanLine.BeginAnimation(UIElement.OpacityProperty, scanOp);
            ScanTranslate.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(-300, 300, TimeSpan.FromMilliseconds(1050))
                {
                    BeginTime = TimeSpan.FromMilliseconds(220),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
                });

            // 6. Ударная волна
            ShockwaveScale.ScaleX = ShockwaveScale.ScaleY = 0.3;
            var swScale = new DoubleAnimation(0.3, 2.8, TimeSpan.FromMilliseconds(900))
            {
                BeginTime = TimeSpan.FromMilliseconds(460),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            ShockwaveScale.BeginAnimation(ScaleTransform.ScaleXProperty, swScale);
            ShockwaveScale.BeginAnimation(ScaleTransform.ScaleYProperty, swScale);

            var swOpacity = new DoubleAnimationUsingKeyFrames();
            swOpacity.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(450))));
            swOpacity.KeyFrames.Add(new LinearDoubleKeyFrame(0.85, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(490))));
            swOpacity.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1350))));
            Shockwave.BeginAnimation(UIElement.OpacityProperty, swOpacity);

            // 7. Орбиты
            Orbit1Rotate.BeginAnimation(RotateTransform.AngleProperty,
                new DoubleAnimation(0, 360, TimeSpan.FromSeconds(8.5))
                {
                    RepeatBehavior = RepeatBehavior.Forever
                });
            Orbit2Rotate.BeginAnimation(RotateTransform.AngleProperty,
                new DoubleAnimation(-30, -390, TimeSpan.FromSeconds(11))
                {
                    RepeatBehavior = RepeatBehavior.Forever
                });
            Orbit3Rotate.BeginAnimation(RotateTransform.AngleProperty,
                new DoubleAnimation(60, 420, TimeSpan.FromSeconds(6.5))
                {
                    RepeatBehavior = RepeatBehavior.Forever
                });

            // 8. Корона и пульс
            var crownAnim = new DoubleAnimation(0.2, 1.0, TimeSpan.FromMilliseconds(720))
            {
                BeginTime = TimeSpan.FromMilliseconds(200),
                EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }
            };
            CrownScale.BeginAnimation(ScaleTransform.ScaleXProperty, crownAnim);
            CrownScale.BeginAnimation(ScaleTransform.ScaleYProperty, crownAnim);

            RingScale.ScaleX = RingScale.ScaleY = 0.55;
            var ringScale = new DoubleAnimation(0.55, 1.95, TimeSpan.FromMilliseconds(950))
            {
                BeginTime = TimeSpan.FromMilliseconds(180),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            RingScale.BeginAnimation(ScaleTransform.ScaleXProperty, ringScale);
            RingScale.BeginAnimation(ScaleTransform.ScaleYProperty, ringScale);

            CrownRing.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0.85, 0.0, TimeSpan.FromMilliseconds(950))
                {
                    BeginTime = TimeSpan.FromMilliseconds(180),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });

            // 9. Логотип
            AnimateTitle(TitleLine1, Title1Scale, Title1Translate, 430);
            AnimateTitle(TitleLine2, Title2Scale, Title2Translate, 560);

            TitleDivider.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(350))
                {
                    BeginTime = TimeSpan.FromMilliseconds(700)
                });
            TitleDivider.BeginAnimation(FrameworkElement.WidthProperty,
                new DoubleAnimation(0, 420, TimeSpan.FromMilliseconds(620))
                {
                    BeginTime = TimeSpan.FromMilliseconds(700),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });

            // 10. BETA + подзаголовок
            BetaTranslate.Y = 12;
            BetaBadge.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(450))
                {
                    BeginTime = TimeSpan.FromMilliseconds(780),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });
            BetaTranslate.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(480))
                {
                    BeginTime = TimeSpan.FromMilliseconds(780),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });

            SubtitleBlock.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(520))
                {
                    BeginTime = TimeSpan.FromMilliseconds(920),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });

            // 11. Прогресс
            ProgressTrack.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300))
                {
                    BeginTime = TimeSpan.FromMilliseconds(960)
                });
            ProgressFill.BeginAnimation(FrameworkElement.WidthProperty,
                new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(1600))
                {
                    BeginTime = TimeSpan.FromMilliseconds(1000),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
                });

            ShineTranslate.X = -100;
            ShineTranslate.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(-100, 390, TimeSpan.FromMilliseconds(1500))
                {
                    BeginTime = TimeSpan.FromMilliseconds(1050),
                    RepeatBehavior = RepeatBehavior.Forever
                });

            // 12. Статус
            StatusPanel.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300))
                {
                    BeginTime = TimeSpan.FromMilliseconds(1000)
                });

            _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _uiTimer.Tick += OnUiTick;
            _uiTimer.Start();

            // 13. Уголки HUD
            AnimateBracket(BracketTL, 260);
            AnimateBracket(BracketTR, 320);
            AnimateBracket(BracketBL, 380);
            AnimateBracket(BracketBR, 440);

            // 14. Верхняя метка и футер
            TopMeta.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 0.5, TimeSpan.FromMilliseconds(600))
                {
                    BeginTime = TimeSpan.FromMilliseconds(480)
                });

            FooterBlock.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 0.9, TimeSpan.FromMilliseconds(500))
                {
                    BeginTime = TimeSpan.FromMilliseconds(1100)
                });

            // 15. Закрытие
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3150) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                if (_uiTimer != null) _uiTimer.Stop();

                var scaleOut = new DoubleAnimation(1.0, 1.04, TimeSpan.FromMilliseconds(420))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
                };
                RootScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleOut);
                RootScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleOut);

                var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(420))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
                };
                fadeOut.Completed += (_, _) =>
                {
                    var main = new MainWindow();
                    Application.Current.MainWindow = main;
                    main.Show();
                    Close();
                };
                BeginAnimation(UIElement.OpacityProperty, fadeOut);
            };
            timer.Start();
        }

        private void OnUiTick(object sender, EventArgs e)
        {
            double ms = _sw.Elapsed.TotalMilliseconds;
            double p = Math.Clamp((ms - 1000.0) / 1600.0, 0.0, 1.0);
            PercentText.Text = $"{(int)Math.Round(p * 100)}%";

            if (p < 0.22) StatusText.Text = "INITIALIZING CORE...";
            else if (p < 0.48) StatusText.Text = "LOADING SKY PRESETS...";
            else if (p < 0.72) StatusText.Text = "CALIBRATING 2D LAYER...";
            else if (p < 0.94) StatusText.Text = "SYNCING OVERLAY...";
            else StatusText.Text = "READY";

            if (p >= 1.0 && _uiTimer != null)
                _uiTimer.Stop();
        }

        private static void AnimateTitle(TextBlock block, ScaleTransform scale, TranslateTransform translate, int delayMs)
        {
            scale.ScaleX = scale.ScaleY = 0.82;
            translate.Y = 30;
            block.Opacity = 0;

            block.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(620))
                {
                    BeginTime = TimeSpan.FromMilliseconds(delayMs),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });

            var sc = new DoubleAnimation(0.82, 1.0, TimeSpan.FromMilliseconds(700))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 }
            };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, sc);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, sc);

            translate.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(30, 0, TimeSpan.FromMilliseconds(700))
                {
                    BeginTime = TimeSpan.FromMilliseconds(delayMs),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
        }

        private static void AnimateAurora(Path path, int delayMs, double targetOpacity, int moveMs)
        {
            path.Opacity = 0;
            path.StrokeDashOffset = 0;

            path.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, targetOpacity, TimeSpan.FromMilliseconds(900))
                {
                    BeginTime = TimeSpan.FromMilliseconds(delayMs),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });

            path.BeginAnimation(Shape.StrokeDashOffsetProperty,
                new DoubleAnimation(0, -900, TimeSpan.FromMilliseconds(moveMs))
                {
                    BeginTime = TimeSpan.FromMilliseconds(delayMs),
                    RepeatBehavior = RepeatBehavior.Forever
                });
        }

        private static void AnimateBracket(Path bracket, int delayMs)
        {
            bracket.Opacity = 0;
            bracket.StrokeDashOffset = 70;

            bracket.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 0.85, TimeSpan.FromMilliseconds(400))
                {
                    BeginTime = TimeSpan.FromMilliseconds(delayMs),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });

            bracket.BeginAnimation(Shape.StrokeDashOffsetProperty,
                new DoubleAnimation(70, 0, TimeSpan.FromMilliseconds(650))
                {
                    BeginTime = TimeSpan.FromMilliseconds(delayMs),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
        }

        private void SpawnBokeh()
        {
            int bokehCount = 18;
            for (int i = 0; i < bokehCount; i++)
            {
                double size = 20 + _rng.NextDouble() * 80;
                Color col = i % 3 == 0
                    ? Color.FromRgb(90, 140, 255)
                    : i % 3 == 1
                        ? Color.FromRgb(150, 100, 255)
                        : Color.FromRgb(120, 200, 255);

                var e = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = new SolidColorBrush(col),
                    Opacity = 0.03 + _rng.NextDouble() * 0.10,
                    IsHitTestVisible = false
                };
                e.Effect = new BlurEffect { Radius = 10 + _rng.NextDouble() * 14 };

                Canvas.SetLeft(e, _rng.NextDouble() * 960 - size / 2);
                Canvas.SetTop(e, _rng.NextDouble() * 540 - size / 2);
                BokehCanvas.Children.Add(e);

                var twinkle = new DoubleAnimation(e.Opacity, Math.Max(0.02, e.Opacity * 0.35),
                    TimeSpan.FromMilliseconds(1400 + _rng.Next(1800)))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever
                };
                e.BeginAnimation(UIElement.OpacityProperty, twinkle);

                var tt = new TranslateTransform(0, 0);
                e.RenderTransform = tt;
                var dy = new DoubleAnimation(0, 16 + _rng.NextDouble() * 22,
                    TimeSpan.FromMilliseconds(2800 + _rng.Next(2200)))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                tt.BeginAnimation(TranslateTransform.YProperty, dy);
            }

            for (int i = 0; i < 110; i++)
            {
                double size = 0.8 + _rng.NextDouble() * 2.0;
                Color col = i % 5 == 0
                    ? Color.FromRgb(245, 185, 59)
                    : i % 5 == 1
                        ? Color.FromRgb(160, 120, 255)
                        : Color.FromRgb(210, 230, 255);

                var dot = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = new SolidColorBrush(col),
                    Opacity = 0.10 + _rng.NextDouble() * 0.55,
                    IsHitTestVisible = false
                };

                Canvas.SetLeft(dot, _rng.NextDouble() * 960);
                Canvas.SetTop(dot, _rng.NextDouble() * 540);
                BokehCanvas.Children.Add(dot);

                var twinkle = new DoubleAnimation(dot.Opacity, Math.Max(0.04, dot.Opacity * 0.18),
                    TimeSpan.FromMilliseconds(600 + _rng.Next(1300)))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever
                };
                dot.BeginAnimation(UIElement.OpacityProperty, twinkle);

                var tt = new TranslateTransform(0, 0);
                dot.RenderTransform = tt;
                var dy = new DoubleAnimation(0, 5 + _rng.NextDouble() * 12,
                    TimeSpan.FromMilliseconds(2400 + _rng.Next(2600)))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                tt.BeginAnimation(TranslateTransform.YProperty, dy);
            }
        }

        private void SpawnFlare()
        {
            double x0 = 220, y0 = 390;
            double x1 = 760, y1 = 150;

            for (int i = 0; i < 7; i++)
            {
                double t = i / 6.0;
                double x = x0 + (x1 - x0) * t;
                double y = y0 + (y1 - y0) * t;
                double size = 5 + _rng.NextDouble() * 20;

                var e = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = new SolidColorBrush(Color.FromRgb(142, 208, 255)),
                    Opacity = 0.10 + _rng.NextDouble() * 0.25,
                    IsHitTestVisible = false
                };
                e.Effect = new BlurEffect { Radius = 4 + _rng.NextDouble() * 6 };

                Canvas.SetLeft(e, x - size / 2);
                Canvas.SetTop(e, y - size / 2);
                FlareCanvas.Children.Add(e);

                var pulse = new DoubleAnimation(e.Opacity, Math.Max(0.05, e.Opacity * 0.35),
                    TimeSpan.FromMilliseconds(900 + _rng.Next(900)))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    BeginTime = TimeSpan.FromMilliseconds(250 + i * 40),
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                e.BeginAnimation(UIElement.OpacityProperty, pulse);
            }
        }
    }
}

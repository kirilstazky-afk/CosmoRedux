using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ROBRUNRedux
{
    public partial class SplashWindow : Window
    {
        private readonly Random _rng = new Random(1337);

        public SplashWindow()
        {
            InitializeComponent();
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            SpawnParticles();

            // 1. Фоновое свечение
            GlowMain.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.85, TimeSpan.FromMilliseconds(850))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });

            // 2. Диагональный луч
            LightBeam.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.75, TimeSpan.FromMilliseconds(450))
            {
                BeginTime = TimeSpan.FromMilliseconds(150)
            });
            var beamTx = new TranslateTransform(-340, 0);
            LightBeam.RenderTransform = new TransformGroup
            {
                Children = { new RotateTransform(28), beamTx }
            };
            beamTx.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-340, 420, TimeSpan.FromMilliseconds(1200))
            {
                BeginTime = TimeSpan.FromMilliseconds(150),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });

            // 3. Волны
            AnimateWave(Wave1, 100, 0.95, 850, -260);
            AnimateWave(Wave2, 220, 1.00, 900, -320);
            AnimateWave(Wave3, 340, 0.95, 880, -220);

            // 4. Корона (упругое появление)
            var crownAnim = new DoubleAnimation(0.2, 1.0, TimeSpan.FromMilliseconds(700))
            {
                BeginTime = TimeSpan.FromMilliseconds(250),
                EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }
            };
            CrownScale.BeginAnimation(ScaleTransform.ScaleXProperty, crownAnim);
            CrownScale.BeginAnimation(ScaleTransform.ScaleYProperty, crownAnim);

            // 5. Заголовок
            TitleBlock.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(650))
            {
                BeginTime = TimeSpan.FromMilliseconds(420),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });

            // 6. Плашка BETA
            BetaBadge.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(500))
            {
                BeginTime = TimeSpan.FromMilliseconds(650),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });

            // 7. Подзаголовок
            SubtitleBlock.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(550))
            {
                BeginTime = TimeSpan.FromMilliseconds(780),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });

            // 8. Прогресс-бар
            ProgressTrack.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(350))
            {
                BeginTime = TimeSpan.FromMilliseconds(850)
            });
            ProgressFill.BeginAnimation(WidthProperty, new DoubleAnimation(0, 280, TimeSpan.FromMilliseconds(1350))
            {
                BeginTime = TimeSpan.FromMilliseconds(900),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            });

            // 9. Нижняя подпись
            FooterBlock.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.9, TimeSpan.FromMilliseconds(500))
            {
                BeginTime = TimeSpan.FromMilliseconds(950)
            });

            // 10. Закрытие и запуск главного окна
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2550) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(360))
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
                BeginAnimation(OpacityProperty, fadeOut);
            };
            timer.Start();
        }

        private void SpawnParticles()
        {
            for (int i = 0; i < 42; i++)
            {
                double size = 1.2 + _rng.NextDouble() * 2.0;
                var dot = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = i % 4 == 0 ? Brushes.Gold : new SolidColorBrush(Color.FromRgb(120, 180, 255)),
                    Opacity = 0.15 + _rng.NextDouble() * 0.55
                };
                double x = _rng.NextDouble() * 780;
                double y = _rng.NextDouble() * 440;
                Canvas.SetLeft(dot, x);
                Canvas.SetTop(dot, y);
                ParticleCanvas.Children.Add(dot);

                var twinkle = new DoubleAnimation(dot.Opacity, dot.Opacity * 0.2, TimeSpan.FromMilliseconds(700 + _rng.Next(900)))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever
                };
                dot.BeginAnimation(OpacityProperty, twinkle);
            }
        }

        private static void AnimateWave(Path wave, int delayMs, double targetOpacity, int durationMs, double startX)
        {
            var tx = new TranslateTransform(startX, 0);
            wave.RenderTransform = tx;

            wave.BeginAnimation(OpacityProperty, new DoubleAnimation(0, targetOpacity, TimeSpan.FromMilliseconds(durationMs))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });

            tx.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(startX, 0, TimeSpan.FromMilliseconds(durationMs + 80))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
        }
    }
}

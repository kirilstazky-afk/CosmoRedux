using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace ROBRUNRedux
{
    public class CustomBulletTracers : IDisposable
    {
        private const int VK_LBUTTON = 0x01;
        private const int CURSOR_SHOWING = 0x00000001;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct CURSORINFO
        {
            public int cbSize, flags;
            public IntPtr hCursor;
            public POINT ptScreenPos;
        }

        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CURSORINFO pci);

        private readonly Canvas _canvas;
        private readonly GameDetector _detector;
        private readonly AudioShotDetector _shotDetector;
        private readonly List<Tracer> _tracers = new List<Tracer>();
        private readonly Random _rng = new Random();
        private double _lastSpawnMs = -1000;

        private class Tracer
        {
            public Line Line;
            public Ellipse Head;
            public double StartMs, DurationMs;
        }

        public CustomBulletTracers(Canvas canvas, GameDetector detector, AudioShotDetector shotDetector)
        {
            _canvas = canvas;
            _detector = detector;
            _shotDetector = shotDetector;
        }

        public void Update(double nowMs)
        {
            var s = AppSettings.Current;
            if (!s.EnableTracers)
            {
                Clear();
                return;
            }

            bool down = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
            bool shotOk = !s.TracerRequireAudio || (_shotDetector != null && _shotDetector.WasShotRecently(70));

            if (down && shotOk && !IsCursorVisible() && _detector.IsGameForeground())
            {
                double interval = Math.Clamp(s.TracerFireIntervalMs, 40.0, 400.0);
                if (nowMs - _lastSpawnMs >= interval)
                {
                    Spawn(nowMs);
                    _lastSpawnMs = nowMs;
                }
            }

            for (int i = _tracers.Count - 1; i >= 0; i--)
            {
                var t = _tracers[i];
                double age = nowMs - t.StartMs;
                if (age >= t.DurationMs)
                {
                    _canvas.Children.Remove(t.Line);
                    _canvas.Children.Remove(t.Head);
                    _tracers.RemoveAt(i);
                    continue;
                }
                double op = 1.0 - age / t.DurationMs;
                t.Line.Opacity = op;
                t.Head.Opacity = op * 0.9;
            }
        }

        private void Spawn(double nowMs)
        {
            var s = AppSettings.Current;
            double w = SystemParameters.PrimaryScreenWidth;
            double h = SystemParameters.PrimaryScreenHeight;
            double scaleH = h / 1080.0;

            double startX = w * 0.56 + (_rng.NextDouble() - 0.5) * w * 0.02;
            double startY = h * 0.92 + (_rng.NextDouble() - 0.5) * h * 0.01;
            double endX = w * 0.50 + (_rng.NextDouble() - 0.5) * w * 0.015;
            double endY = h * 0.50 + (_rng.NextDouble() - 0.5) * h * 0.015;

            Color color = ParseColor(s.TracerColorHex);
            double thickness = Math.Clamp(s.TracerThickness, 1.0, 10.0) * Math.Clamp(scaleH, 0.75, 2.0);

            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 0.0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(220, color.R, color.G, color.B), 0.55));
            brush.GradientStops.Add(new GradientStop(Colors.White, 1.0));
            brush.Freeze();

            var line = new Line
            {
                X1 = startX, Y1 = startY, X2 = endX, Y2 = endY,
                Stroke = brush,
                StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false,
                Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 0, Opacity = 0.9, Color = color }
            };

            var head = new Ellipse
            {
                Width = thickness * 3.0,
                Height = thickness * 3.0,
                Fill = Brushes.White,
                IsHitTestVisible = false,
                Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 0, Opacity = 1.0, Color = color }
            };
            Canvas.SetLeft(head, endX - head.Width / 2);
            Canvas.SetTop(head, endY - head.Height / 2);

            _canvas.Children.Add(line);
            _canvas.Children.Add(head);

            _tracers.Add(new Tracer
            {
                Line = line, Head = head,
                StartMs = nowMs,
                DurationMs = Math.Clamp(s.TracerTrailMs, 80, 400)
            });
        }

        private static Color ParseColor(string hex)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(hex)) return Color.FromRgb(47, 128, 237);
                if (!hex.StartsWith("#")) hex = "#" + hex;
                return (Color)ColorConverter.ConvertFromString(hex);
            }
            catch { return Color.FromRgb(47, 128, 237); }
        }

        private static bool IsCursorVisible()
        {
            var ci = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
            return GetCursorInfo(ref ci) && (ci.flags & CURSOR_SHOWING) != 0;
        }

        public void Clear()
        {
            foreach (var t in _tracers)
            {
                _canvas.Children.Remove(t.Line);
                _canvas.Children.Remove(t.Head);
            }
            _tracers.Clear();
        }

        public void Dispose() { Clear(); }
    }
}

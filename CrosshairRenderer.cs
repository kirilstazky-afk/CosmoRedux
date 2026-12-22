using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace ROBRUNRedux
{
    public class CrosshairRenderer : IDisposable
    {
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

        [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CURSORINFO pci);

        private readonly Canvas _canvas;
        private readonly GameDetector _detector;

        private readonly Line _up = new Line();
        private readonly Line _down = new Line();
        private readonly Line _left = new Line();
        private readonly Line _right = new Line();
        private readonly Ellipse _centerDot = new Ellipse();
        private readonly Ellipse _ring = new Ellipse();
        private readonly Ellipse _outerRing = new Ellipse();

        private double _opacity;
        private string _lastSignature = "";

        public CrosshairRenderer(Canvas canvas, GameDetector detector)
        {
            _canvas = canvas;
            _detector = detector;

            _canvas.Children.Add(_up);
            _canvas.Children.Add(_down);
            _canvas.Children.Add(_left);
            _canvas.Children.Add(_right);
            _canvas.Children.Add(_centerDot);
            _canvas.Children.Add(_ring);
            _canvas.Children.Add(_outerRing);
            HideAll();
        }

        public void Update(double dt)
        {
            var s = AppSettings.Current;

            bool hide = !s.EnableCrosshair
                        || !_detector.IsGameForeground()
                        || (s.CrosshairHideWhenCursor && IsCursorVisible());

            double target = hide ? 0.0 : Math.Clamp(s.CrosshairOpacity / 100.0, 0.0, 1.0);
            double fadeK = 1.0 - Math.Exp(-dt / 0.06);
            _opacity += (target - _opacity) * fadeK;
            if (_opacity < 0.002) _opacity = 0;

            if (_opacity <= 0.002)
            {
                HideAll();
                return;
            }

            string sig = $"{s.CrosshairStyle}|{s.CrosshairColorHex}|{s.CrosshairSize:F1}|{s.CrosshairThickness:F1}|{s.CrosshairGap:F1}|{s.CrosshairDotSize:F1}|{s.CrosshairOutline}|{s.CrosshairOutlineThickness:F1}|{s.CrosshairOffsetX:F0}|{s.CrosshairOffsetY:F0}";

            if (sig != _lastSignature)
            {
                _lastSignature = sig;
                Build(s);
            }

            ApplyOpacity(_opacity);
        }

        private void ApplyOpacity(double op)
        {
            _up.Opacity = op;
            _down.Opacity = op;
            _left.Opacity = op;
            _right.Opacity = op;
            _centerDot.Opacity = op;
            _ring.Opacity = op * 0.85;
            _outerRing.Opacity = op * 0.35;
        }

        private void HideAll()
        {
            _up.Visibility = Visibility.Collapsed;
            _down.Visibility = Visibility.Collapsed;
            _left.Visibility = Visibility.Collapsed;
            _right.Visibility = Visibility.Collapsed;
            _centerDot.Visibility = Visibility.Collapsed;
            _ring.Visibility = Visibility.Collapsed;
            _outerRing.Visibility = Visibility.Collapsed;
        }

        private void Build(AppSettings s)
        {
            double cx = SystemParameters.PrimaryScreenWidth / 2.0 + s.CrosshairOffsetX;
            double cy = SystemParameters.PrimaryScreenHeight / 2.0 + s.CrosshairOffsetY;
            double scale = SystemParameters.PrimaryScreenHeight / 1080.0;
            if (scale < 0.5) scale = 0.5;
            if (scale > 2.5) scale = 2.5;

            Color color = ParseColor(s.CrosshairColorHex);
            double thickness = Math.Max(1.0, s.CrosshairThickness * scale);
            double gap = Math.Max(0.0, s.CrosshairGap * scale);
            double size = Math.Max(2.0, s.CrosshairSize * scale);
            double dot = Math.Max(1.0, s.CrosshairDotSize * scale);
            bool outline = s.CrosshairOutline;
            double outlineT = outline ? Math.Max(0.8, s.CrosshairOutlineThickness * scale) : 0.0;

            var mainBrush = new SolidColorBrush(color);
            mainBrush.Freeze();

            bool showCross = s.CrosshairStyle == 0 || s.CrosshairStyle == 3 || s.CrosshairStyle == 4;
            bool showDot = s.CrosshairStyle == 0 || s.CrosshairStyle == 1 || s.CrosshairStyle == 3;
            bool showRing = s.CrosshairStyle == 2 || s.CrosshairStyle == 3;
            bool showOuter = s.CrosshairStyle == 2;

            SetLine(_up, cx, cy - gap, cx, cy - gap - size, thickness, mainBrush, outline, outlineT);
            SetLine(_down, cx, cy + gap, cx, cy + gap + size, thickness, mainBrush, outline, outlineT);
            SetLine(_left, cx - gap, cy, cx - gap - size, cy, thickness, mainBrush, outline, outlineT);
            SetLine(_right, cx + gap, cy, cx + gap + size, cy, thickness, mainBrush, outline, outlineT);

            _up.Visibility = showCross ? Visibility.Visible : Visibility.Collapsed;
            _down.Visibility = showCross ? Visibility.Visible : Visibility.Collapsed;
            _left.Visibility = showCross ? Visibility.Visible : Visibility.Collapsed;
            _right.Visibility = showCross ? Visibility.Visible : Visibility.Collapsed;

            _centerDot.Width = dot;
            _centerDot.Height = dot;
            _centerDot.Fill = mainBrush;
            _centerDot.Stroke = outline ? Brushes.Black : null;
            _centerDot.StrokeThickness = outline ? outlineT : 0;
            Canvas.SetLeft(_centerDot, cx - dot / 2.0);
            Canvas.SetTop(_centerDot, cy - dot / 2.0);
            _centerDot.Visibility = showDot ? Visibility.Visible : Visibility.Collapsed;

            double ringD = Math.Max(8 * scale, gap * 2 + dot * 2);
            _ring.Width = ringD;
            _ring.Height = ringD;
            _ring.Stroke = mainBrush;
            _ring.StrokeThickness = thickness;
            _ring.Fill = Brushes.Transparent;
            Canvas.SetLeft(_ring, cx - ringD / 2.0);
            Canvas.SetTop(_ring, cy - ringD / 2.0);
            _ring.Visibility = showRing ? Visibility.Visible : Visibility.Collapsed;

            double outerD = ringD + size * 1.4;
            _outerRing.Width = outerD;
            _outerRing.Height = outerD;
            _outerRing.Stroke = mainBrush;
            _outerRing.StrokeThickness = Math.Max(0.8, thickness * 0.5);
            _outerRing.Fill = Brushes.Transparent;
            Canvas.SetLeft(_outerRing, cx - outerD / 2.0);
            Canvas.SetTop(_outerRing, cy - outerD / 2.0);
            _outerRing.Visibility = showOuter ? Visibility.Visible : Visibility.Collapsed;
        }

        private static void SetLine(Line line, double x1, double y1, double x2, double y2,
            double thickness, Brush main, bool outline, double outlineThickness)
        {
            line.X1 = x1; line.Y1 = y1; line.X2 = x2; line.Y2 = y2;
            line.StrokeThickness = thickness;
            line.StrokeStartLineCap = PenLineCap.Round;
            line.StrokeEndLineCap = PenLineCap.Round;
            line.Stroke = main;
            line.IsHitTestVisible = false;

            if (outline)
            {
                line.Effect = new DropShadowEffect
                {
                    BlurRadius = Math.Max(1.5, outlineThickness * 2.0),
                    ShadowDepth = 0,
                    Opacity = 1,
                    Color = Colors.Black
                };
            }
            else
            {
                line.Effect = null;
            }
        }

        private static Color ParseColor(string hex)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(hex)) return Colors.White;
                if (!hex.StartsWith("#")) hex = "#" + hex;
                return (Color)ColorConverter.ConvertFromString(hex);
            }
            catch { return Colors.White; }
        }

        private static bool IsCursorVisible()
        {
            var ci = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
            return GetCursorInfo(ref ci) && (ci.flags & CURSOR_SHOWING) != 0;
        }

        public void Dispose()
        {
            _canvas.Children.Clear();
        }
    }
}

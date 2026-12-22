using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ROBRUNRedux
{
    public class WardrobeItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
        public string FilePath { get; set; }
        public BitmapSource Thumbnail { get; set; }
    }

    public class AtlasDto { public List<AtlasItemDto> Items { get; set; } }
    public class AtlasItemDto
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
    }

    public class WardrobeCatalog : IDisposable
    {
        private readonly string _root;
        private BitmapImage _atlas;
        private readonly Dictionary<string, WardrobeItem> _byId = new Dictionary<string, WardrobeItem>();
        private string _lastFullId;
        private BitmapSource _lastFullSprite;

        public List<WardrobeItem> Items { get; private set; } = new List<WardrobeItem>();
        public List<string> Categories { get; private set; } = new List<string> { "All" };

        public WardrobeCatalog()
        {
            _root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Skins");
        }

        public void Load()
        {
            Items.Clear();
            _byId.Clear();
            Categories = new List<string> { "All" };

            if (!Directory.Exists(_root)) return;

            string atlasPath = Path.Combine(_root, "atlas.png");
            string jsonPath = Path.Combine(_root, "atlas.json");

            if (File.Exists(atlasPath))
            {
                _atlas = LoadBitmap(atlasPath, 0);
                if (File.Exists(jsonPath)) LoadAtlasJson(jsonPath);
                else LoadAtlasGrid(20, 12);
            }

            foreach (var file in Directory.EnumerateFiles(_root, "*.png", SearchOption.TopDirectoryOnly))
            {
                string name = Path.GetFileName(file);
                if (name.Equals("atlas.png", StringComparison.OrdinalIgnoreCase)) continue;
                string id = Path.GetFileNameWithoutExtension(file);
                var item = new WardrobeItem { Id = id, Name = id, Category = "Skins", FilePath = file };
                Items.Add(item);
                _byId[id] = item;
            }

            foreach (var it in Items)
                if (it.Thumbnail == null) it.Thumbnail = CreateThumbnail(it);

            foreach (var cat in Items.Select(i => i.Category).Where(c => !string.IsNullOrEmpty(c)).Distinct().OrderBy(c => c))
                Categories.Add(cat);
        }

        private void LoadAtlasJson(string path)
        {
            try
            {
                var dto = JsonSerializer.Deserialize<AtlasDto>(File.ReadAllText(path));
                if (dto?.Items == null) return;
                foreach (var it in dto.Items)
                {
                    var item = new WardrobeItem
                    {
                        Id = it.Id,
                        Name = string.IsNullOrEmpty(it.Name) ? it.Id : it.Name,
                        Category = string.IsNullOrEmpty(it.Category) ? "Atlas" : it.Category,
                        X = it.X, Y = it.Y, W = it.W, H = it.H
                    };
                    Items.Add(item);
                    _byId[item.Id] = item;
                }
            }
            catch { }
        }

        private void LoadAtlasGrid(int cols, int rows)
        {
            if (_atlas == null) return;
            int cw = _atlas.PixelWidth / cols, ch = _atlas.PixelHeight / rows;
            if (cw <= 0 || ch <= 0) return;
            string[] cats = { "Tops", "Tops", "Hoodies", "Hoodies", "Hoodies", "Pants", "Pants", "Belts", "Chains", "Shoes", "Head", "Bags/Wings" };
            for (int r = 0; r < rows; r++)
            {
                string cat = r < cats.Length ? cats[r] : "Atlas";
                for (int c = 0; c < cols; c++)
                {
                    string id = $"cell_{r}_{c}";
                    var item = new WardrobeItem { Id = id, Name = $"{cat} {r}-{c}", Category = cat, X = c * cw, Y = r * ch, W = cw, H = ch };
                    Items.Add(item);
                    _byId[id] = item;
                }
            }
        }

        private BitmapSource CreateThumbnail(WardrobeItem item)
        {
            try
            {
                if (_atlas != null && item.W > 0 && item.H > 0)
                {
                    if (item.X + item.W > _atlas.PixelWidth || item.Y + item.H > _atlas.PixelHeight) return null;
                    var crop = new CroppedBitmap(_atlas, new Int32Rect(item.X, item.Y, item.W, item.H));
                    crop.Freeze();
                    return crop;
                }
                if (!string.IsNullOrEmpty(item.FilePath)) return LoadBitmap(item.FilePath, 128);
            }
            catch { }
            return null;
        }

        public BitmapSource GetFullSprite(string id)
        {
            if (string.IsNullOrEmpty(id) || !_byId.TryGetValue(id, out var item)) return null;
            if (id == _lastFullId && _lastFullSprite != null) return _lastFullSprite;

            try
            {
                BitmapSource sprite = null;
                if (_atlas != null && item.W > 0 && item.H > 0)
                {
                    var crop = new CroppedBitmap(_atlas, new Int32Rect(item.X, item.Y, item.W, item.H));
                    crop.Freeze();
                    sprite = crop;
                }
                else if (!string.IsNullOrEmpty(item.FilePath))
                {
                    sprite = LoadBitmap(item.FilePath, 0);
                }

                _lastFullId = id;
                _lastFullSprite = sprite;
                return sprite;
            }
            catch { return null; }
        }

        private static BitmapImage LoadBitmap(string path, int decodeWidth)
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            if (decodeWidth > 0) bmp.DecodePixelWidth = decodeWidth;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        public void Dispose()
        {
            _atlas = null;
            _lastFullSprite = null;
            Items.Clear();
            _byId.Clear();
        }
    }

    public class DripWardrobeRenderer : IDisposable
    {
        private const int VK_RBUTTON = 0x02;
        private const int VK_CONTROL = 0x11;
        private const int VK_C = 0x43;
        private const int VK_Z = 0x5A;
        private const int VK_W = 0x57;
        private const int VK_SHIFT = 0x10;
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

        private readonly Image _image;
        private readonly GameDetector _detector;
        private readonly RawMouseInput _mouse;
        private readonly WardrobeCatalog _catalog;

        private readonly ScaleTransform _scale = new ScaleTransform(1, 1);
        private readonly SkewTransform _skew = new SkewTransform(0, 0);
        private readonly TranslateTransform _translate = new TranslateTransform(0, 0);
        private readonly TransformGroup _group;

        private BitmapSource _currentSprite;
        private string _currentId = "";
        private double _opacity, _swayX, _swayY, _velX, _velY, _time;

        public DripWardrobeRenderer(Image image, GameDetector detector, RawMouseInput mouse, WardrobeCatalog catalog)
        {
            _image = image;
            _detector = detector;
            _mouse = mouse;
            _catalog = catalog;

            _group = new TransformGroup();
            _group.Children.Add(_scale);
            _group.Children.Add(_skew);
            _group.Children.Add(_translate);

            _image.RenderTransformOrigin = new Point(0.5, 0.5);
            _image.RenderTransform = _group;
            _image.Visibility = Visibility.Collapsed;
            _image.Opacity = 0;
            _image.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 10,
                ShadowDepth = 0,
                Opacity = 0.35,
                Color = Colors.Black
            };
            Canvas.SetLeft(_image, 0);
            Canvas.SetTop(_image, 0);
        }

        public void SetOutfit(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                _currentId = ""; _currentSprite = null;
                _image.Source = null; _image.Visibility = Visibility.Collapsed;
                return;
            }
            var sprite = _catalog?.GetFullSprite(id);
            if (sprite == null) return;
            _currentId = id;
            _currentSprite = sprite;
            _image.Source = sprite;
            _image.Width = sprite.PixelWidth;
            _image.Height = sprite.PixelHeight;
        }

        public void Update(double dt)
        {
            if (dt <= 0) return;
            _time += dt;

            var s = AppSettings.Current;

            int mdx = 0, mdy = 0;
            if (_mouse != null)
                _mouse.ConsumeDelta(out mdx, out mdy);

            double targetX = Math.Clamp(-mdx * s.MouseParallaxFactor * 1.5, -45, 45);
            double targetY = Math.Clamp(-mdy * s.MouseParallaxFactor * 1.0, -25, 25);

            _velX += (targetX - _swayX) * 240.0 * dt - _velX * 32.0 * dt;
            _velY += (targetY - _swayY) * 240.0 * dt - _velY * 32.0 * dt;
            _swayX = Math.Clamp(_swayX + _velX * dt, -28, 28);
            _swayY = Math.Clamp(_swayY + _velY * dt, -18, 18);

            bool running = IsDown(VK_W) && IsDown(VK_SHIFT);
            double bob = running ? Math.Sin(_time * 12.0) * 3.0 : 0.0;
            double breathe = running ? 0.0 : Math.Sin(_time * 1.8) * 1.2;

            bool hide = !s.EnableWardrobe || string.IsNullOrEmpty(_currentId)
                        || IsDown(VK_RBUTTON) || IsDown(VK_CONTROL) || IsDown(VK_C) || IsDown(VK_Z)
                        || IsCursorVisible() || !_detector.IsGameForeground();

            double targetOpacity = hide ? 0.0 : 1.0;
            double fadeK = 1.0 - Math.Exp(-dt / 0.08);
            _opacity += (targetOpacity - _opacity) * fadeK;
            if (_opacity < 0.002) _opacity = 0;

            if (_opacity <= 0 || _currentSprite == null)
            {
                _image.Visibility = Visibility.Collapsed;
                return;
            }

            _image.Visibility = Visibility.Visible;
            _image.Opacity = _opacity * 0.96;

            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;

            double scale = Math.Clamp(s.WardrobeScale, 0.1, 4.0) * (sh / 1080.0);
            _scale.ScaleX = scale;
            _scale.ScaleY = scale;

            _skew.AngleY = Math.Clamp(_velX * 0.15, -8, 8);
            _skew.AngleX = Math.Clamp(_velY * 0.10, -5, 5);

            double ax = s.AnchorX * sw;
            double ay = s.AnchorY * sh;

            _translate.X = ax + s.WardrobeOffsetX + _swayX;
            _translate.Y = ay + s.WardrobeOffsetY + _swayY + bob + breathe;
        }

        private static bool IsDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        private static bool IsCursorVisible()
        {
            var ci = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
            return GetCursorInfo(ref ci) && (ci.flags & CURSOR_SHOWING) != 0;
        }

        public void Dispose()
        {
            _currentSprite = null;
            _image.Source = null;
        }
    }
}

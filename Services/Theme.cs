using System;
using Windows.Storage;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Lumen.Services
{
    public static class Theme
    {
        public static string Name => Store.GetString("theme", "green");
        public static string Background => Store.GetString("background", "gradient");
        public static string TileSize => Store.GetString("tileSize", "medium");
        public static string Density => Store.GetString("density", "normal");
        public static string FontSize => Store.GetString("fontSize", "medium");
        public static string GroupBy => Store.GetString("groupBy", "console");

        public static void Set(string key, string value) => Store.SetString(key, value);

        public static string Cycle(string key, string fallback, params string[] values)
        {
            var current = Store.GetString(key, fallback);
            var next = Catalog.Cycle(current, values);
            Store.SetString(key, next);
            return next;
        }

        public static Color Accent => Parse(ThemeLibrary.Current?.Accent, Color.FromArgb(255, 16, 124, 16));

        public static Color Focus => Parse(ThemeLibrary.Current?.Focus, Color.FromArgb(255, 93, 194, 30));

        public static Color Text => Parse(ThemeLibrary.Current?.Text, Color.FromArgb(255, 42, 42, 42));

        public static Color TileColor => Parse(ThemeLibrary.Current?.Tile, Color.FromArgb(255, 47, 47, 47));

        public static Color Page => Parse(ThemeLibrary.Current?.Background, Color.FromArgb(255, 230, 230, 230));

        static Color Parse(string hex, Color fallback)
        {
            if (!ThemePack.IsColor(hex)) return fallback;
            return Color.FromArgb(255, Convert.ToByte(hex.Substring(1, 2), 16), Convert.ToByte(hex.Substring(3, 2), 16), Convert.ToByte(hex.Substring(5, 2), 16));
        }
        public static Color FocusEdge => Color.FromArgb(255, 16, 124, 16);
        public static bool Dark => Name == "dark" || Background == "dark";

        public static double Tile
        {
            get
            {
                if (TileSize == "small") return 120;
                if (TileSize == "large") return 180;
                return 150;
            }
        }

        public static double Gap
        {
            get
            {
                if (Density == "compact") return 8;
                if (Density == "roomy") return 22;
                return 6;
            }
        }

        public static double Label
        {
            get
            {
                if (FontSize == "small") return 13;
                if (FontSize == "large") return 20;
                return 15;
            }
        }

        public static Brush PageBrush()
        {
            var tabImage = ThemeLibrary.AssetPath(ThemeLibrary.Current?.Backgrounds != null && ThemeLibrary.Current.Backgrounds.ContainsKey("home") ? ThemeLibrary.Current.Backgrounds["home"] : null);
            if (tabImage != null)
            {
                try { return new ImageBrush { ImageSource = new BitmapImage(new Uri(tabImage)), Stretch = Stretch.UniformToFill }; }
                catch { }
            }
            if (ThemeLibrary.Current != null) return new SolidColorBrush(Page);
            if (Background == "custom")
            {
                try
                {
                    var path = System.IO.Path.Combine(ApplicationData.Current.LocalFolder.Path, "background.png");
                    if (System.IO.File.Exists(path))
                    {
                        return new ImageBrush
                        {
                            ImageSource = new BitmapImage(new Uri(path)),
                            Stretch = Stretch.UniformToFill
                        };
                    }
                }
                catch { }
            }
            if (Background == "dark" || Name == "dark")
                return new SolidColorBrush(Color.FromArgb(255, 16, 16, 16));
            if (Background == "gray")
                return new SolidColorBrush(Color.FromArgb(255, 210, 210, 210));
            if (Background == "white")
                return new SolidColorBrush(Color.FromArgb(255, 244, 244, 244));
            var gradient = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(0, 1) };
            gradient.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 230, 230, 230), Offset = 0 });
            gradient.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 196, 196, 196), Offset = 1 });
            return gradient;
        }

        public static void ApplyFocusBrushes()
        {
            var focus = new SolidColorBrush(Focus);
            var edge = new SolidColorBrush(FocusEdge);
            Application.Current.Resources["SystemControlFocusVisualPrimaryBrush"] = focus;
            Application.Current.Resources["SystemControlFocusVisualSecondaryBrush"] = edge;
            Application.Current.Resources["FocusVisualPrimaryBrush"] = focus;
            Application.Current.Resources["FocusVisualSecondaryBrush"] = edge;
        }
    }
}

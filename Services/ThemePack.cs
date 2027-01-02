using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Lumen.Services
{
    public sealed class ThemePack
    {
        public string Id;
        public string Name;
        public string Layout = "metro";
        public string Accent = "#107C10";
        public string Background = "#E6E6E6";
        public string Text = "#2A2A2A";
        public string Tile = "#2F2F2F";
        public string Focus = "#5DC21E";
        public string Font;
        public string BootText = "Neo360";
        public string BootVideo;
        public double CornerRadius;
        public double TileSize = 150;
        public string Pivot = "metro";
        public string BannerBackground = "#F5F5F5";
        public string BannerText = "#1E1E1E";
        public readonly Dictionary<string, string> Backgrounds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, string> Sounds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, string> Icons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static string Validate(string json, ICollection<string> files)
        {
            if (string.IsNullOrWhiteSpace(json)) return "theme.json is missing or empty.";
            if (json.IndexOf('{') < 0) return "theme.json is not valid JSON.";
            var pack = Parse(json);
            if (string.IsNullOrWhiteSpace(pack.Name)) return "theme.json needs a name.";
            foreach (var color in new[] { pack.Accent, pack.Background, pack.Text, pack.Tile, pack.Focus, pack.BannerBackground, pack.BannerText })
            {
                if (!IsColor(color)) return "Theme color '" + color + "' must look like #RRGGBB.";
            }
            if (pack.Layout != "metro" && pack.Layout != "blade") return "layout must be metro or blade.";
            foreach (var path in ReferencedFiles(pack))
            {
                if (!SafeRelative(path)) return "Theme file '" + path + "' must stay inside the theme folder.";
                if (files != null && !ContainsFile(files, path)) return "Theme file '" + path + "' is missing.";
            }
            return null;
        }

        public static ThemePack Parse(string json)
        {
            var pack = new ThemePack();
            pack.Name = Field(json, "name");
            pack.Id = Field(json, "id");
            pack.Layout = Or(Field(json, "layout"), "metro");
            pack.Accent = Or(Field(json, "accent"), pack.Accent);
            pack.Background = Or(Field(json, "background"), pack.Background);
            pack.Text = Or(Field(json, "text"), pack.Text);
            pack.Tile = Or(Field(json, "tile"), pack.Tile);
            pack.Focus = Or(Field(json, "focus"), pack.Focus);
            pack.Font = Field(json, "font");
            pack.BootText = Or(Field(json, "bootText"), "Neo360");
            pack.BootVideo = Field(json, "bootVideo");
            pack.Pivot = Or(Field(json, "pivot"), "metro");
            pack.BannerBackground = Or(Field(json, "bannerBackground"), pack.BannerBackground);
            pack.BannerText = Or(Field(json, "bannerText"), pack.BannerText);
            pack.CornerRadius = Number(json, "cornerRadius", 0);
            pack.TileSize = Number(json, "tileSize", 150);
            ReadMap(json, "backgrounds", pack.Backgrounds);
            ReadMap(json, "sounds", pack.Sounds);
            ReadMap(json, "icons", pack.Icons);
            if (string.IsNullOrWhiteSpace(pack.Id)) pack.Id = Slug(pack.Name);
            return pack;
        }

        public static bool IsColor(string value)
        {
            return Regex.IsMatch(value ?? "", "^#[0-9A-Fa-f]{6}$");
        }

        public static bool SafeRelative(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            if (path.IndexOf("..", StringComparison.Ordinal) >= 0) return false;
            if (path.IndexOf(':') >= 0) return false;
            if (path.StartsWith("/") || path.StartsWith("\\")) return false;
            return true;
        }

        static List<string> ReferencedFiles(ThemePack pack)
        {
            var list = new List<string>();
            if (!string.IsNullOrEmpty(pack.Font)) list.Add(pack.Font);
            if (!string.IsNullOrEmpty(pack.BootVideo)) list.Add(pack.BootVideo);
            list.AddRange(pack.Backgrounds.Values);
            list.AddRange(pack.Sounds.Values);
            list.AddRange(pack.Icons.Values);
            return list;
        }

        static bool ContainsFile(ICollection<string> files, string path)
        {
            var want = path.Replace('\\', '/');
            foreach (var file in files)
            {
                if (string.Equals((file ?? "").Replace('\\', '/'), want, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static string Field(string json, string name)
        {
            var m = Regex.Match(json ?? "", "\"" + name + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : "";
        }

        static double Number(string json, string name, double fallback)
        {
            var m = Regex.Match(json ?? "", "\"" + name + "\"\\s*:\\s*(-?[0-9]+(?:\\.[0-9]+)?)");
            double value;
            if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return value;
            return fallback;
        }

        static void ReadMap(string json, string name, Dictionary<string, string> map)
        {
            var m = Regex.Match(json ?? "", "\"" + name + "\"\\s*:\\s*\\{([^}]*)\\}");
            if (!m.Success) return;
            foreach (Match pair in Regex.Matches(m.Groups[1].Value, "\"([^\"]+)\"\\s*:\\s*\"([^\"]*)\""))
                map[pair.Groups[1].Value] = pair.Groups[2].Value;
        }

        static string Or(string value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value;

        static string Slug(string name)
        {
            var slug = Regex.Replace((name ?? "theme").ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            return string.IsNullOrEmpty(slug) ? "theme" : slug;
        }
    }
}

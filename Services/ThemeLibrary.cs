using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Windows.Storage;

namespace Lumen.Services
{
    public static class ThemeLibrary
    {
        public static ThemePack Current { get; private set; } = BuiltIn("neo360", "Neo360", "#107C10", "#E6E6E6", "#2A2A2A", "#2F2F2F", "#5DC21E", "metro");

        public static string Root => Path.Combine(ApplicationData.Current.LocalFolder.Path, "themes");

        public static void EnsureBuiltIns()
        {
            Directory.CreateDirectory(Root);
            WriteBuiltIn(BuiltIn("neo360", "Neo360", "#107C10", "#E6E6E6", "#2A2A2A", "#2F2F2F", "#5DC21E", "metro"));
            WriteBuiltIn(BuiltIn("classic-360", "Classic 360", "#9BF00B", "#D8D8D8", "#1A1A1A", "#3A3A3A", "#9BF00B", "metro"));
            WriteBuiltIn(BuiltIn("midnight", "Midnight", "#4CC2FF", "#121820", "#F2F6FA", "#1C2834", "#4CC2FF", "blade"));
            WriteBuiltIn(BuiltIn("sunset", "Sunset", "#FF8A3D", "#F6E7D8", "#2A1A12", "#5A3424", "#FF8A3D", "metro"));
            var id = Store.GetString("themePack", "neo360");
            try { Apply(id); }
            catch { Apply("neo360"); }
        }

        public static List<ThemePack> List()
        {
            var list = new List<ThemePack>();
            if (!Directory.Exists(Root)) return list;
            foreach (var dir in Directory.GetDirectories(Root))
            {
                try
                {
                    var jsonPath = Path.Combine(dir, "theme.json");
                    if (!File.Exists(jsonPath)) continue;
                    var pack = ThemePack.Parse(File.ReadAllText(jsonPath));
                    pack.Id = Path.GetFileName(dir);
                    list.Add(pack);
                }
                catch { }
            }
            return list.OrderBy(p => p.Name).ToList();
        }

        public static void Apply(string id)
        {
            var dir = Path.Combine(Root, id ?? "");
            var jsonPath = Path.Combine(dir, "theme.json");
            if (!File.Exists(jsonPath)) throw new InvalidOperationException("Theme '" + id + "' was not found.");
            var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Select(f => f.Substring(dir.Length).TrimStart('\\', '/')).ToList();
            var json = File.ReadAllText(jsonPath);
            var error = ThemePack.Validate(json, files);
            if (error != null) throw new InvalidOperationException(error);
            var pack = ThemePack.Parse(json);
            pack.Id = id;
            Current = pack;
            Store.SetString("themePack", id);
        }

        public static void Reset() => Apply("neo360");

        public static void Delete(string id)
        {
            if (string.IsNullOrEmpty(id) || id == "neo360" || id == "classic-360" || id == "midnight" || id == "sunset")
                throw new InvalidOperationException("Built-in themes cannot be deleted.");
            var dir = Path.Combine(Root, id);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            if (string.Equals(Store.GetString("themePack", "neo360"), id, StringComparison.OrdinalIgnoreCase)) Reset();
        }

        public static async Task<string> ImportAsync(string path)
        {
            try
            {
                Directory.CreateDirectory(Root);
                string source = path;
                string temp = null;
                if (path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    temp = Path.Combine(ApplicationData.Current.TemporaryFolder.Path, "theme-import");
                    if (Directory.Exists(temp)) Directory.Delete(temp, true);
                    ZipFile.ExtractToDirectory(path, temp);
                    source = FindThemeRoot(temp);
                }
                else if (File.Exists(Path.Combine(path, "theme.json"))) source = path;
                else return "That folder has no theme.json.";

                var json = File.ReadAllText(Path.Combine(source, "theme.json"));
                var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories).Select(f => f.Substring(source.Length).TrimStart('\\', '/')).ToList();
                var error = ThemePack.Validate(json, files);
                if (error != null) return error;
                var pack = ThemePack.Parse(json);
                var dest = Path.Combine(Root, pack.Id);
                if (Directory.Exists(dest)) Directory.Delete(dest, true);
                CopyDir(source, dest);
                Apply(pack.Id);
                await Task.CompletedTask;
                return null;
            }
            catch (Exception ex)
            {
                return "Theme import failed: " + ex.Message;
            }
        }

        public static string AssetPath(string relative)
        {
            if (Current == null || string.IsNullOrEmpty(relative) || !ThemePack.SafeRelative(relative)) return null;
            var path = Path.Combine(Root, Current.Id ?? "neo360", relative.Replace('/', '\\'));
            return File.Exists(path) ? path : null;
        }

        static string FindThemeRoot(string dir)
        {
            if (File.Exists(Path.Combine(dir, "theme.json"))) return dir;
            foreach (var child in Directory.GetDirectories(dir))
                if (File.Exists(Path.Combine(child, "theme.json"))) return child;
            return dir;
        }

        static void CopyDir(string source, string dest)
        {
            Directory.CreateDirectory(dest);
            foreach (var file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(dest, Path.GetFileName(file)), true);
            foreach (var child in Directory.GetDirectories(source))
                CopyDir(child, Path.Combine(dest, Path.GetFileName(child)));
        }

        static ThemePack BuiltIn(string id, string name, string accent, string background, string text, string tile, string focus, string layout)
        {
            return new ThemePack { Id = id, Name = name, Accent = accent, Background = background, Text = text, Tile = tile, Focus = focus, Layout = layout, Pivot = layout };
        }

        static void WriteBuiltIn(ThemePack pack)
        {
            var dir = Path.Combine(Root, pack.Id);
            Directory.CreateDirectory(dir);
            var json = "{ \"id\": \"" + pack.Id + "\", \"name\": \"" + pack.Name + "\", \"layout\": \"" + pack.Layout + "\", \"accent\": \"" + pack.Accent + "\", \"background\": \"" + pack.Background + "\", \"text\": \"" + pack.Text + "\", \"tile\": \"" + pack.Tile + "\", \"focus\": \"" + pack.Focus + "\", \"bootText\": \"Neo360\", \"cornerRadius\": 0, \"tileSize\": 150, \"pivot\": \"" + pack.Pivot + "\" }";
            File.WriteAllText(Path.Combine(dir, "theme.json"), json);
        }
    }
}

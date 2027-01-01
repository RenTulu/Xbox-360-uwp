using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lumen.Services
{
    public sealed class CatalogSystem
    {
        public string Id;
        public string Name;
        public string ThumbSystem;
        public int ScreenScraperId;
        public string[] Extensions;
        public string[] FolderHints;
        public string DefaultCore;
        public string DefaultMode;
        public string StandaloneName;
        public string StandaloneProtocol;
        public string StandaloneExe;
        public string LaunchNote;
    }

    public static class Catalog
    {
        public static readonly CatalogSystem[] Systems =
        {
            Sys("nes", "NES", "Nintendo - Nintendo Entertainment System", 3, "nestopia_libretro", new[]{".nes",".unf",".fds"}, new[]{"nes","famicom","nintendo entertainment"}),
            Sys("snes", "SNES", "Nintendo - Super Nintendo Entertainment System", 4, "snes9x_libretro", new[]{".sfc",".smc",".fig"}, new[]{"snes","sfc","super nintendo"}),
            Sys("n64", "Nintendo 64", "Nintendo - Nintendo 64", 14, "mupen64plus_next_libretro", new[]{".n64",".z64",".v64"}, new[]{"n64","nintendo 64"}),
            Sys("gb", "Game Boy", "Nintendo - Game Boy", 9, "gambatte_libretro", new[]{".gb"}, new[]{"game boy","gameboy","gb"}),
            Sys("gbc", "Game Boy Color", "Nintendo - Game Boy Color", 10, "gambatte_libretro", new[]{".gbc"}, new[]{"gbc","game boy color"}),
            Sys("gba", "Game Boy Advance", "Nintendo - Game Boy Advance", 12, "mgba_libretro", new[]{".gba"}, new[]{"gba","game boy advance"}),
            Sys("genesis", "Genesis", "Sega - Mega Drive - Genesis", 1, "genesis_plus_gx_libretro", new[]{".md",".gen",".smd"}, new[]{"genesis","megadrive","mega drive"}),
            Sys("sms", "Master System", "Sega - Master System - Mark III", 2, "genesis_plus_gx_libretro", new[]{".sms"}, new[]{"master system","sms"}),
            Sys("gg", "Game Gear", "Sega - Game Gear", 21, "genesis_plus_gx_libretro", new[]{".gg"}, new[]{"game gear"}),
            Sys("ps1", "PlayStation", "Sony - PlayStation", 57, "pcsx_rearmed_libretro", new[]{".cue",".pbp",".chd",".m3u",".bin",".img"}, new[]{"ps1","psx","playstation"}, "duckstation", "DuckStation", "duckstation", "duckstation.exe"),
            Sys("ps2", "PlayStation 2", "Sony - PlayStation 2", 58, "pcsx2_libretro", new[]{".iso",".bin",".cue",".chd",".cso",".gz"}, new[]{"ps2","playstation 2"}, "xbsx2", "XBSX2", "xbsx2", "xbsx2.exe"),
            Sys("psp", "PSP", "Sony - PlayStation Portable", 61, "ppsspp_libretro", new[]{".cso",".iso"}, new[]{"psp","playstation portable"}, "ppsspp", "PPSSPP", "ppsspp", "ppsspp.exe"),
            Sys("gamecube", "GameCube", "Nintendo - GameCube", 13, "dolphin_libretro", new[]{".gcm",".gcz",".rvz",".iso",".dol"}, new[]{"gamecube","gcn"}, "dolphin", "Dolphin", "dolphin", "dolphin.exe"),
            Sys("wii", "Wii", "Nintendo - Wii", 16, "dolphin_libretro", new[]{".wbfs",".wad",".iso",".rvz"}, new[]{"wii"}, "dolphin", "Dolphin", "dolphin", "dolphin.exe"),
            Sys("switch", "Nintendo Switch", "Nintendo - Nintendo Switch", 225, "", new[]{".nsp",".xci",".nca",".nro",".nsz",".xcz"}, new[]{"switch","nintendo switch"}, "jadyx", "Jadyx", "jadyx", "", "Switch emulation needs an Xbox Series X|S and your own keys and firmware."),
            Sys("arcade", "Arcade", "MAME", 75, "fbneo_libretro", new[]{".zip",".7z"}, new[]{"arcade","mame","fbneo","fba"}),
            Sys("pce", "PC Engine", "NEC - PC Engine - TurboGrafx 16", 31, "mednafen_pce_fast_libretro", new[]{".pce"}, new[]{"pc engine","turbografx","pce"}),
        };

        static CatalogSystem Sys(string id, string name, string thumb, int ss, string core, string[] ext, string[] hints, string standalone = "", string standaloneName = "", string protocol = "", string exe = "", string note = "")
        {
            return new CatalogSystem
            {
                Id = id,
                Name = name,
                ThumbSystem = thumb,
                ScreenScraperId = ss,
                Extensions = ext,
                FolderHints = hints,
                DefaultCore = core,
                DefaultMode = string.IsNullOrEmpty(protocol) ? "retroarch" : protocol,
                StandaloneName = standaloneName,
                StandaloneProtocol = protocol,
                StandaloneExe = exe,
                LaunchNote = note
            };
        }

        public static CatalogSystem Find(string id)
        {
            return Systems.FirstOrDefault(s => s.Id == id);
        }

        public static string NormalizeExt(string extOrName)
        {
            if (string.IsNullOrEmpty(extOrName)) return "";
            var s = extOrName.Trim().ToLowerInvariant();
            int slash = Math.Max(s.LastIndexOf('/'), s.LastIndexOf('\\'));
            if (slash >= 0) s = s.Substring(slash + 1);
            int dot = s.LastIndexOf('.');
            if (dot >= 0) s = s.Substring(dot);
            else if (!s.StartsWith(".")) s = "." + s;
            return s;
        }

        public static string DetectId(string fileName, string path)
        {
            var ext = NormalizeExt(fileName);
            var full = ((path ?? "") + " " + (fileName ?? "")).ToLowerInvariant();
            var byExt = Systems.Where(s => s.Extensions.Contains(ext)).ToList();
            if (byExt.Count == 0) return null;

            var hinted = byExt.Where(s => s.FolderHints.Any(h => HintMatch(full, h))).ToList();
            if (hinted.Count == 1) return hinted[0].Id;
            if (hinted.Count > 1)
            {
                var best = hinted.OrderByDescending(s => s.FolderHints.Where(h => HintMatch(full, h)).Max(h => h.Length)).First();
                return best.Id;
            }

            if (byExt.Count == 1) return byExt[0].Id;

            if (HintMatch(full, "psp")) return Prefer(byExt, "psp");
            if (HintMatch(full, "gamecube") || HintMatch(full, "gcn") || Segment(full, "gc")) return Prefer(byExt, "gamecube");
            if (HintMatch(full, "wii")) return Prefer(byExt, "wii");
            if (HintMatch(full, "ps2") || full.Contains("playstation 2")) return Prefer(byExt, "ps2");
            if (HintMatch(full, "ps1") || HintMatch(full, "psx")) return Prefer(byExt, "ps1");
            return byExt[0].Id;
        }

        static string Prefer(List<CatalogSystem> byExt, string id)
        {
            return byExt.Any(s => s.Id == id) ? id : byExt[0].Id;
        }

        public static bool HintMatch(string path, string hint)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(hint)) return false;
            path = path.ToLowerInvariant();
            hint = hint.ToLowerInvariant();
            if (hint.IndexOf(' ') >= 0)
                return Regex.IsMatch(path, @"(^|[^a-z0-9])" + Regex.Escape(hint) + @"([^a-z0-9]|$)");
            return Segment(path, hint);
        }

        static bool Segment(string path, string hint)
        {
            var parts = Regex.Split(path.ToLowerInvariant(), @"[^a-z0-9]+");
            return parts.Any(p => p == hint);
        }

        public static List<string> ScanIds(IEnumerable<string> files)
        {
            var ids = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in files ?? Array.Empty<string>())
            {
                var id = DetectId(file, file);
                if (id == null) continue;
                var key = id + "|" + file;
                if (!seen.Add(key)) continue;
                ids.Add(key);
            }
            return ids;
        }

        public static string QuotePath(string path)
        {
            return (path ?? "").Replace("\"", "");
        }

        public static string BuildStandaloneUri(string protocol, string exe, string path)
        {
            var cmd = exe + " \"" + QuotePath(path) + "\"";
            return protocol + ":?cmd=" + Uri.EscapeDataString(cmd) + "&launchOnExit=" + Uri.EscapeDataString("neo360:");
        }

        public static string BuildJadyxUri(string path)
        {
            return "jadyx:?game=" + Uri.EscapeDataString(QuotePath(path)) + "&launchOnExit=" + Uri.EscapeDataString("neo360:");
        }

        public static string BuildRetroArchUri(string core, string path)
        {
            if (string.IsNullOrEmpty(core)) core = "";
            if (!core.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) core += ".dll";
            var cmd = "retroarch -L cores\\" + core + " \"" + QuotePath(path) + "\"";
            return "retroarch:?cmd=" + Uri.EscapeDataString(cmd) + "&launchOnExit=" + Uri.EscapeDataString("neo360:");
        }

        public static string BuildLaunchUri(string systemId, string mode, string path, string core)
        {
            var sys = Find(systemId);
            if (sys == null) return null;
            if (string.IsNullOrEmpty(mode)) mode = sys.DefaultMode;
            if (mode == "file") return null;
            if (mode == "retroarch" || string.IsNullOrEmpty(sys.StandaloneProtocol))
                return BuildRetroArchUri(string.IsNullOrEmpty(core) ? sys.DefaultCore : core, path);
            if (sys.Id == "switch" || mode == "jadyx")
                return BuildJadyxUri(path);
            return BuildStandaloneUri(sys.StandaloneProtocol, sys.StandaloneExe, path);
        }

        public static string CleanName(string title)
        {
            if (string.IsNullOrEmpty(title)) return "";
            var s = Regex.Replace(title, @"\[[^\]]*\]", " ");
            s = Regex.Replace(s, @"\([^)]*\)", " ");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s;
        }

        public static int Score(string a, string b)
        {
            a = (a ?? "").ToLowerInvariant();
            b = (b ?? "").ToLowerInvariant();
            if (a.Length == 0 || b.Length == 0) return 0;
            if (a == b) return 100;
            if (b.Contains(a) || a.Contains(b)) return 80;
            var at = a.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var bt = new HashSet<string>(b.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            int hit = at.Count(t => t.Length > 1 && bt.Contains(t));
            return (int)(100.0 * hit / Math.Max(at.Length, 1));
        }

        public static string BestMatch(string title, IList<string> names)
        {
            if (names == null || names.Count == 0) return null;
            var key = CleanName(title);
            string best = null;
            int bestScore = 0;
            foreach (var n in names)
            {
                int score = Score(key, CleanName(n));
                if (score > bestScore) { bestScore = score; best = n; }
            }
            return bestScore >= 60 ? best : null;
        }

        public static string SafeArtName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "game";
            foreach (var c in "&*/:`<>?\\|\"") s = s.Replace(c, '_');
            return s;
        }

        public static string LibretroArtUrl(string thumbSystem, string kind, string name)
        {
            return "https://thumbnails.libretro.com/" + Uri.EscapeDataString(thumbSystem ?? "") + "/" + kind + "/" + Uri.EscapeDataString(SafeArtName(name)) + ".png";
        }

        public static List<string> SplitList(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return new List<string>();
            return raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        public static string JoinList(IEnumerable<string> items)
        {
            return string.Join("\n", (items ?? Array.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)));
        }

        public static List<string> TouchRecent(IEnumerable<string> current, string id)
        {
            var list = (current ?? Array.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
            list.Remove(id);
            if (!string.IsNullOrWhiteSpace(id)) list.Insert(0, id);
            if (list.Count > 24) list = list.Take(24).ToList();
            return list;
        }

        public static List<string> TogglePin(IEnumerable<string> current, string id)
        {
            var list = (current ?? Array.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
            if (string.IsNullOrWhiteSpace(id)) return list;
            if (list.Contains(id)) list.Remove(id);
            else list.Insert(0, id);
            return list;
        }

        public static string Cycle(string current, params string[] values)
        {
            if (values == null || values.Length == 0) return current;
            int i = Array.IndexOf(values, current);
            return values[(i + 1 + values.Length) % values.Length];
        }

        public static void AccentRgb(string theme, out byte r, out byte g, out byte b)
        {
            switch (theme)
            {
                case "blue": r = 43; g = 124; b = 211; return;
                case "orange": r = 224; g = 122; b = 31; return;
                case "purple": r = 122; g = 74; b = 211; return;
                case "red": r = 196; g = 58; b = 58; return;
                case "dark": r = 93; g = 194; b = 30; return;
                default: r = 63; g = 174; b = 42; return;
            }
        }

        public static readonly string[] EmulatorIds = { "retroarch", "xbsx2", "jadyx", "dolphin", "ppsspp", "duckstation" };

        public static string EmulatorLabel(string id)
        {
            switch (id)
            {
                case "xbsx2": return "XBSX2";
                case "jadyx": return "Jadyx";
                case "dolphin": return "Dolphin";
                case "ppsspp": return "PPSSPP";
                case "duckstation": return "DuckStation";
                default: return "RetroArch";
            }
        }

        public static List<string> MyGamesCategoryIds(IEnumerable<string> systemIdsWithGames)
        {
            var ids = new List<string> { "all", "recent", "pinned" };
            var present = new HashSet<string>(systemIdsWithGames ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            foreach (var sys in Systems)
            {
                if (present.Contains(sys.Id)) ids.Add("sys:" + sys.Id);
            }
            foreach (var emu in EmulatorIds) ids.Add("emu:" + emu);
            return ids;
        }

        public static int MoveIndex(int index, int delta, int count)
        {
            if (count <= 0) return 0;
            int next = index + delta;
            if (next < 0) return 0;
            if (next >= count) return count - 1;
            return next;
        }

        public static string GroupKey(string systemId, string emulatorMode, string groupBy)
        {
            if (groupBy == "emulator") return "emu:" + (string.IsNullOrEmpty(emulatorMode) ? "retroarch" : emulatorMode);
            return systemId ?? "";
        }

        public static string DecodeQueryValue(string uri, string key)
        {
            if (string.IsNullOrEmpty(uri)) return null;
            int q = uri.IndexOf('?');
            var query = q >= 0 ? uri.Substring(q + 1) : uri;
            foreach (var part in query.Split('&'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                if (!string.Equals(part.Substring(0, eq), key, StringComparison.OrdinalIgnoreCase)) continue;
                return Uri.UnescapeDataString(part.Substring(eq + 1));
            }
            return null;
        }
    }
}

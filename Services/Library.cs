using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Lumen.Models;
using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.Storage.Pickers;
using Windows.Storage.Search;

namespace Lumen.Services
{
    public static class Library
    {
        public static readonly SystemInfo[] Systems =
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
            Sys("ps1", "PlayStation", "Sony - PlayStation", 57, "pcsx_rearmed_libretro", new[]{".cue",".pbp",".chd",".m3u",".bin"}, new[]{"ps1","psx"}, "duckstation", "DuckStation", "duckstation", "duckstation.exe"),
            Sys("ps2", "PlayStation 2", "Sony - PlayStation 2", 58, "pcsx2_libretro", new[]{".iso",".bin",".cue",".chd",".cso",".gz"}, new[]{"ps2","playstation 2"}, "xbsx2", "XBSX2", "xbsx2", "xbsx2.exe"),
            Sys("psp", "PSP", "Sony - PlayStation Portable", 61, "ppsspp_libretro", new[]{".cso",".iso"}, new[]{"psp","playstation portable"}, "ppsspp", "PPSSPP", "ppsspp", "ppsspp.exe"),
            Sys("gamecube", "GameCube", "Nintendo - GameCube", 13, "dolphin_libretro", new[]{".gcm",".gcz",".rvz",".iso",".dol"}, new[]{"gamecube"}, "dolphin", "Dolphin", "dolphin", "dolphin.exe"),
            Sys("wii", "Wii", "Nintendo - Wii", 16, "dolphin_libretro", new[]{".wbfs",".wad",".iso",".rvz"}, new[]{"wii"}, "dolphin", "Dolphin", "dolphin", "dolphin.exe"),
            Sys("switch", "Nintendo Switch", "Nintendo - Nintendo Switch", 225, "", new[]{".nsp",".xci",".nca",".nro"}, new[]{"switch"}, "jadyx", "Jadyx", "jadyx", "", "Switch emulation needs an Xbox Series X|S and your own keys and firmware."),
            Sys("arcade", "Arcade", "MAME", 75, "fbneo_libretro", new[]{".zip"}, new[]{"arcade","mame","fbneo","fba"}),
            Sys("pce", "PC Engine", "NEC - PC Engine - TurboGrafx 16", 31, "mednafen_pce_fast_libretro", new[]{".pce"}, new[]{"pc engine","turbografx","pce"}),
        };

        static SystemInfo Sys(string id, string name, string thumb, int ss, string core, string[] ext, string[] hints, string mode = "retroarch", string standalone = "", string protocol = "", string exe = "", string note = "") =>
            new SystemInfo { Id = id, Name = name, ThumbSystem = thumb, ScreenScraperId = ss, DefaultCore = core, Extensions = ext, FolderHints = hints, DefaultMode = mode, StandaloneName = standalone, StandaloneProtocol = protocol, StandaloneExe = exe, LaunchNote = note };

        public static SystemInfo FindSystem(string id) => Systems.FirstOrDefault(s => s.Id == id);

        public static async Task<bool> PickFolderAsync()
        {
            var picker = new FolderPicker { SuggestedStartLocation = PickerLocationId.ComputerFolder };
            picker.FileTypeFilter.Add("*");
            var folder = await picker.PickSingleFolderAsync();
            if (folder == null) return false;
            var tokens = Store.GetList("folders");
            foreach (var t in tokens)
            {
                try
                {
                    var existing = await StorageApplicationPermissions.FutureAccessList.GetFolderAsync(t);
                    if (existing.IsEqual(folder)) return false;
                }
                catch { }
            }
            tokens.Add(StorageApplicationPermissions.FutureAccessList.Add(folder));
            Store.SetList("folders", tokens);
            return true;
        }

        public static async Task AddRemovableAsync()
        {
            try
            {
                var devices = await KnownFolders.RemovableDevices.GetFoldersAsync();
                var tokens = Store.GetList("folders");
                foreach (var folder in devices)
                {
                    bool known = false;
                    foreach (var t in tokens)
                    {
                        try
                        {
                            var existing = await StorageApplicationPermissions.FutureAccessList.GetFolderAsync(t);
                            if (existing.IsEqual(folder)) { known = true; break; }
                        }
                        catch { }
                    }
                    if (!known) tokens.Add(StorageApplicationPermissions.FutureAccessList.Add(folder));
                }
                Store.SetList("folders", tokens);
            }
            catch { }
        }

        public static async Task<List<KeyValuePair<string, string>>> ListFoldersAsync()
        {
            var list = new List<KeyValuePair<string, string>>();
            foreach (var t in Store.GetList("folders"))
            {
                try
                {
                    var f = await StorageApplicationPermissions.FutureAccessList.GetFolderAsync(t);
                    list.Add(new KeyValuePair<string, string>(t, string.IsNullOrEmpty(f.Path) ? f.DisplayName : f.Path));
                }
                catch { }
            }
            return list;
        }

        public static async Task<List<Game>> ScanAsync()
        {
            var games = new List<Game>();
            var exts = Systems.SelectMany(s => s.Extensions).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var opts = new QueryOptions(CommonFileQuery.OrderByName, exts) { FolderDepth = FolderDepth.Deep };
            foreach (var t in Store.GetList("folders"))
            {
                try
                {
                    var folder = await StorageApplicationPermissions.FutureAccessList.GetFolderAsync(t);
                    foreach (var f in await folder.CreateFileQueryWithOptions(opts).GetFilesAsync())
                    {
                        var sys = Detect(f);
                        if (sys == null) continue;
                        var title = Path.GetFileNameWithoutExtension(f.Name);
                        games.Add(new Game
                        {
                            Id = sys.Id + "|" + (string.IsNullOrEmpty(f.Path) ? f.Name : f.Path),
                            Title = title,
                            FileName = f.Name,
                            SystemId = sys.Id,
                            SystemName = sys.Name,
                            ThumbSystem = sys.ThumbSystem,
                            ScreenScraperId = sys.ScreenScraperId,
                            Path = f.Path,
                            File = f,
                            Pinned = Store.IsPinned(sys.Id + "|" + (string.IsNullOrEmpty(f.Path) ? f.Name : f.Path))
                        });
                    }
                }
                catch { }
            }
            return games.OrderBy(g => g.SystemName).ThenBy(g => g.Title).ToList();
        }

        static SystemInfo Detect(StorageFile file)
        {
            var ext = (file.FileType ?? "").ToLowerInvariant();
            var path = ((file.Path ?? "") + " " + file.Name).ToLowerInvariant();
            var hinted = Systems.Where(s => s.FolderHints.Any(h => path.Contains(h))).ToList();
            var byExt = Systems.Where(s => s.Extensions.Contains(ext)).ToList();
            if (hinted.Count == 1) return hinted[0];
            if (byExt.Count == 1) return byExt[0];
            if (hinted.Count > 0 && byExt.Count > 0)
            {
                var both = hinted.FirstOrDefault(h => byExt.Any(b => b.Id == h.Id));
                if (both != null) return both;
            }
            if (path.Contains("\\ps2\\") || path.Contains("/ps2/") || path.Contains(" ps2") || path.Contains("playstation 2"))
                return FindSystem("ps2");
            if (path.Contains("\\switch\\") || path.Contains("/switch/") || path.Contains(" switch"))
                return FindSystem("switch");
            if (ext == ".iso" || ext == ".bin" || ext == ".img" || ext == ".cue" || ext == ".chd" || ext == ".cso")
            {
                if (path.Contains("psp")) return FindSystem("psp");
                if (path.Contains("gamecube") || path.Contains("\\gc\\") || path.Contains("/gc/")) return FindSystem("gamecube");
                if (path.Contains("wii")) return FindSystem("wii");
                if (path.Contains("ps2")) return FindSystem("ps2");
                if (path.Contains("ps1") || path.Contains("psx")) return FindSystem("ps1");
            }
            return byExt.FirstOrDefault();
        }
    }
}

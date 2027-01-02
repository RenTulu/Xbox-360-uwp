using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lumen.Services;

namespace Neo360.Tests
{
    static class Program
    {
        static int fails;

        static int Main()
        {
            DetectsEachSystem();
            HintWordsDoNotStealSiblingSystems();
            SharedDiscImagesUseFolderNames();
            ScanWalksFixtureFolders();
            GroupsByConsoleAndEmulator();
            LaunchUrisEscapeSpecialPaths();
            BoxArtNamesMatchLibretroTitles();
            SettingsPinsAndRecentsRoundTrip();
            ThemeCycleAndAccent();
            MyGamesCategoriesAndClampedNavigation();
            MediaKindsPlaylistsAndResume();
            ThemePackValidation();
            if (fails > 0)
            {
                Console.Error.WriteLine(fails + " tests failed");
                return 1;
            }
            Console.WriteLine("all unit tests passed");
            return 0;
        }

        static void DetectsEachSystem()
        {
            Expect("nes", Catalog.DetectId("mario.nes", @"D:\roms\mario.nes"));
            Expect("snes", Catalog.DetectId("game.sfc", @"D:\roms\game.sfc"));
            Expect("n64", Catalog.DetectId("game.z64", @"D:\roms\game.z64"));
            Expect("gb", Catalog.DetectId("game.gb", @"D:\roms\game.gb"));
            Expect("gbc", Catalog.DetectId("game.gbc", @"D:\roms\game.gbc"));
            Expect("gba", Catalog.DetectId("game.gba", @"D:\roms\game.gba"));
            Expect("genesis", Catalog.DetectId("game.md", @"D:\roms\game.md"));
            Expect("sms", Catalog.DetectId("game.sms", @"D:\roms\game.sms"));
            Expect("gg", Catalog.DetectId("game.gg", @"D:\roms\game.gg"));
            Expect("ps1", Catalog.DetectId("game.pbp", @"D:\roms\game.pbp"));
            Expect("psp", Catalog.DetectId("game.cso", @"D:\roms\psp\game.cso"));
            Expect("gamecube", Catalog.DetectId("game.gcm", @"D:\roms\game.gcm"));
            Expect("wii", Catalog.DetectId("game.wbfs", @"D:\roms\game.wbfs"));
            Expect("switch", Catalog.DetectId("game.nsp", @"D:\roms\game.nsp"));
            Expect("switch", Catalog.DetectId("game.nsz", @"D:\roms\game.nsz"));
            Expect("switch", Catalog.DetectId("game.xcz", @"D:\roms\game.xcz"));
            Expect("arcade", Catalog.DetectId("game.zip", @"D:\roms\arcade\game.zip"));
            Expect("pce", Catalog.DetectId("game.pce", @"D:\roms\game.pce"));
            Expect(null, Catalog.DetectId("readme.txt", @"D:\roms\readme.txt"));
        }

        static void HintWordsDoNotStealSiblingSystems()
        {
            Expect("snes", Catalog.DetectId("game.sfc", @"D:\roms\snes\game.sfc"));
            Expect("gba", Catalog.DetectId("game.gba", @"D:\roms\gba\game.gba"));
            Expect("gbc", Catalog.DetectId("game.gbc", @"D:\roms\gbc\game.gbc"));
            Expect("arcade", Catalog.DetectId("pack.zip", @"D:\roms\nes\pack.zip"));
            Expect("nes", Catalog.DetectId("game.nes", @"D:\roms\snes-backup\game.nes"));
        }

        static void SharedDiscImagesUseFolderNames()
        {
            Expect("ps2", Catalog.DetectId("Game One.iso", @"E:\roms\ps2\Game One.iso"));
            Expect("psp", Catalog.DetectId("Game One.iso", @"E:\roms\psp\Game One.iso"));
            Expect("gamecube", Catalog.DetectId("Game One.iso", @"E:\roms\gamecube\Game One.iso"));
            Expect("wii", Catalog.DetectId("Game One.iso", @"E:\roms\wii\Game One.iso"));
            Expect("ps1", Catalog.DetectId("disc.bin", @"E:\roms\ps1\disc.bin"));
            Expect("ps2", Catalog.DetectId("disc.bin", @"E:\roms\ps2\disc.bin"));
            Expect("ps2", Catalog.DetectId("loose.iso", @"E:\roms\loose.iso"));
        }

        static void ScanWalksFixtureFolders()
        {
            var root = Path.Combine(Path.GetTempPath(), "neo360-scan-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "nes"));
            Directory.CreateDirectory(Path.Combine(root, "ps2"));
            Directory.CreateDirectory(Path.Combine(root, "switch"));
            File.WriteAllText(Path.Combine(root, "nes", "Alpha.nes"), "fake");
            File.WriteAllText(Path.Combine(root, "ps2", "Game One.iso"), "fake");
            File.WriteAllText(Path.Combine(root, "switch", "Title.nsp"), "fake");
            File.WriteAllText(Path.Combine(root, "notes.txt"), "no");
            var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            var ids = Catalog.ScanIds(files);
            Expect(3, ids.Count);
            Expect(true, ids.Any(x => x.StartsWith("nes|")));
            Expect(true, ids.Any(x => x.StartsWith("ps2|")));
            Expect(true, ids.Any(x => x.StartsWith("switch|")));
            Directory.Delete(root, true);
        }

        static void GroupsByConsoleAndEmulator()
        {
            Expect("ps2", Catalog.GroupKey("ps2", "xbsx2", "console"));
            Expect("emu:xbsx2", Catalog.GroupKey("ps2", "xbsx2", "emulator"));
            Expect("emu:dolphin", Catalog.GroupKey("wii", "dolphin", "emulator"));
            Expect("emu:dolphin", Catalog.GroupKey("gamecube", "dolphin", "emulator"));
            Expect("emu:retroarch", Catalog.GroupKey("nes", "", "emulator"));
        }

        static void LaunchUrisEscapeSpecialPaths()
        {
            var path = @"E:\ROMs\PS2\Game One & Two (USA).iso";
            var xbsx2 = Catalog.BuildLaunchUri("ps2", "xbsx2", path, null);
            Expect(true, xbsx2.StartsWith("xbsx2:?cmd="));
            Expect(true, xbsx2.Contains("launchOnExit=" + Uri.EscapeDataString("neo360:")));
            Expect(false, xbsx2.Contains(" "));
            var cmd = Catalog.DecodeQueryValue(xbsx2, "cmd");
            Expect("xbsx2.exe \"" + path + "\"", cmd);

            var spaced = @"D:\games\My Game.nsp";
            var jadyx = Catalog.BuildLaunchUri("switch", "jadyx", spaced, null);
            Expect(spaced, Catalog.DecodeQueryValue(jadyx, "game"));
            Expect("neo360:", Catalog.DecodeQueryValue(jadyx, "launchOnExit"));
            Expect(false, jadyx.Contains(" "));

            var retro = Catalog.BuildLaunchUri("nes", "retroarch", @"D:\roms\A & B.nes", "nestopia_libretro");
            var retroCmd = Catalog.DecodeQueryValue(retro, "cmd");
            Expect(true, retroCmd.Contains("cores\\nestopia_libretro.dll"));
            Expect(true, retroCmd.Contains("\"D:\\roms\\A & B.nes\""));

            Expect(true, Catalog.BuildLaunchUri("gamecube", "dolphin", @"D:\gc\Zelda.iso", null).StartsWith("dolphin:?cmd="));
            Expect(true, Catalog.BuildLaunchUri("wii", "dolphin", @"D:\wii\Game.wbfs", null).StartsWith("dolphin:?cmd="));
            Expect(true, Catalog.BuildLaunchUri("psp", "ppsspp", @"D:\psp\Game.cso", null).StartsWith("ppsspp:?cmd="));
            Expect(true, Catalog.BuildLaunchUri("ps1", "duckstation", @"D:\ps1\Game.cue", null).StartsWith("duckstation:?cmd="));

            var quoted = Catalog.BuildStandaloneUri("xbsx2", "xbsx2.exe", "E:\\bad\"name.iso");
            Expect(false, Catalog.DecodeQueryValue(quoted, "cmd").Contains("bad\"name"));
        }

        static void BoxArtNamesMatchLibretroTitles()
        {
            Expect("Super Mario World", Catalog.CleanName("Super Mario World (USA) [!]"));
            var names = new List<string>
            {
                "Super Mario World (USA)",
                "Super Mario World 2 - Yoshi's Island (USA)",
                "Sonic The Hedgehog (USA, Europe)"
            };
            Expect("Super Mario World (USA)", Catalog.BestMatch("Super Mario World (USA)", names));
            Expect("Sonic The Hedgehog (USA, Europe)", Catalog.BestMatch("Sonic The Hedgehog", names));
            Expect(null, Catalog.BestMatch("Completely Unknown Title", names));
            Expect("Legend of Zelda, The_ Ocarina of Time", Catalog.SafeArtName("Legend of Zelda, The: Ocarina of Time"));
            var url = Catalog.LibretroArtUrl("Nintendo - Nintendo 64", "Named_Boxarts", "Game: Name");
            Expect(true, url.Contains("Nintendo%20-%20Nintendo%2064"));
            Expect(true, url.EndsWith("Game_%20Name.png"));
        }

        static void SettingsPinsAndRecentsRoundTrip()
        {
            var pins = Catalog.TogglePin(new string[0], "ps2|E:\\a.iso");
            pins = Catalog.TogglePin(pins, "nes|D:\\b.nes");
            Expect("nes|D:\\b.nes", pins[0]);
            pins = Catalog.TogglePin(pins, "ps2|E:\\a.iso");
            Expect(1, pins.Count);
            Expect("nes|D:\\b.nes", pins[0]);

            var recent = new List<string>();
            for (int i = 0; i < 30; i++) recent = Catalog.TouchRecent(recent, "g" + i);
            Expect(24, recent.Count);
            Expect("g29", recent[0]);
            recent = Catalog.TouchRecent(recent, "g20");
            Expect("g20", recent[0]);
            Expect(24, recent.Count);

            var joined = Catalog.JoinList(new[] { "D:\\roms", "", "E:\\usb games" });
            var split = Catalog.SplitList(joined);
            Expect(2, split.Count);
            Expect("E:\\usb games", split[1]);
        }

        static void ThemeCycleAndAccent()
        {
            Expect("blue", Catalog.Cycle("green", "green", "blue", "orange", "purple", "red", "dark"));
            Expect("green", Catalog.Cycle("dark", "green", "blue", "orange", "purple", "red", "dark"));
            Expect("green", Catalog.Cycle("missing", "green", "blue"));
            Catalog.AccentRgb("blue", out var r, out var g, out var b);
            Expect(43, r); Expect(124, g); Expect(211, b);
            Catalog.AccentRgb("dark", out r, out g, out b);
            Expect(93, r); Expect(194, g); Expect(30, b);
            Catalog.AccentRgb("green", out r, out g, out b);
            Expect(63, r);
        }

        static void MyGamesCategoriesAndClampedNavigation()
        {
            var ids = Catalog.MyGamesCategoryIds(new[] { "ps2", "switch", "nes" });
            Expect("all", ids[0]);
            Expect("recent", ids[1]);
            Expect("pinned", ids[2]);
            Expect(true, ids.Contains("sys:nes"));
            Expect(true, ids.Contains("sys:ps2"));
            Expect(true, ids.Contains("sys:switch"));
            Expect(false, ids.Contains("sys:wii"));
            Expect(true, ids.IndexOf("emu:retroarch") > ids.IndexOf("sys:switch"));
            Expect(true, ids.Contains("emu:xbsx2"));
            Expect(true, ids.Contains("emu:jadyx"));
            Expect(0, Catalog.MoveIndex(0, -1, 5));
            Expect(4, Catalog.MoveIndex(4, 1, 5));
            Expect(2, Catalog.MoveIndex(1, 1, 5));
            Expect("XBSX2", Catalog.EmulatorLabel("xbsx2"));
        }

        static void MediaKindsPlaylistsAndResume()
        {
            Expect("movie", MediaCatalog.KindOf("Film.mp4", @"D:\media\movies\Film.mp4"));
            Expect("tv", MediaCatalog.KindOf("Episode.mkv", @"D:\media\tv\Episode.mkv"));
            Expect("music", MediaCatalog.KindOf("tone.mp3", @"D:\media\tone.mp3"));
            Expect(null, MediaCatalog.KindOf("readme.txt", @"D:\media\readme.txt"));
            var playlist = "#EXTM3U\n#EXTINF:-1 tvg-id=\"fix1\" tvg-logo=\"logo.png\" group-title=\"News\",Fixture Channel\nclip.mp4\n";
            var channels = MediaCatalog.ParseM3u(playlist, @"C:\LocalState\playlist.m3u");
            Expect(1, channels.Count);
            Expect("Fixture Channel", channels[0].Name);
            Expect("News", channels[0].Group);
            Expect("fix1", channels[0].TvgId);
            Expect(@"C:\LocalState\clip.mp4", channels[0].Url);
            var absolute = MediaCatalog.ParseM3u("#EXTM3U\n#EXTINF:-1,Fixture\nC:\\media\\clip.mp4\n", @"C:\LocalState\playlist.m3u");
            Expect(@"C:\media\clip.mp4", absolute[0].Url);
            var remote = MediaCatalog.ParseM3u("#EXTM3U\n#EXTINF:-1,Live\nhttps://example.test/live.m3u8\n", "https://example.test/list.m3u");
            Expect("https://example.test/live.m3u8", remote[0].Url);
            var epg = MediaCatalog.ParseXmltv("<tv><programme start=\"20270101000000\" stop=\"20270101010000\" channel=\"fix1\"><title>Night News</title></programme></tv>");
            Expect("Night News", MediaCatalog.NowPlaying(epg, "fix1", "20270101003000"));
            Expect(0.0, MediaCatalog.ResumePosition(2, 120));
            Expect(40.0, MediaCatalog.ResumePosition(40, 120));
            Expect(0.0, MediaCatalog.ResumePosition(118, 120));
            Expect("movie", MediaCatalog.Categories()[0]);
            Expect("Recently Watched", MediaCatalog.CategoryLabel("recent"));
        }

        static void ThemePackValidation()
        {
            var good = "{ \"name\": \"USB\", \"accent\": \"#107C10\", \"background\": \"#E6E6E6\", \"text\": \"#222222\", \"tile\": \"#333333\", \"focus\": \"#5DC21E\", \"layout\": \"metro\", \"sounds\": { \"navigate\": \"nav.wav\" } }";
            Expect(null, ThemePack.Validate(good, new[] { "nav.wav" }));
            Expect("theme.json needs a name.", ThemePack.Validate("{ \"accent\": \"#107C10\" }", null));
            var badColor = ThemePack.Validate("{ \"name\": \"Bad\", \"accent\": \"green\" }", null);
            if (badColor == null || badColor.IndexOf("RRGGBB", StringComparison.Ordinal) < 0) { fails++; Console.Error.WriteLine("FAIL bad color"); }
            var missing = ThemePack.Validate(good, new string[0]);
            if (missing == null || missing.IndexOf("missing", StringComparison.Ordinal) < 0) { fails++; Console.Error.WriteLine("FAIL missing sound"); }
            var escape = ThemePack.Validate("{ \"name\": \"Bad\", \"font\": \"../secret.ttf\" }", null);
            if (escape == null) { fails++; Console.Error.WriteLine("FAIL path escape"); }
            Expect("blade", ThemePack.Parse("{ \"name\": \"Blade\", \"layout\": \"blade\" }").Layout);
        }

        static void Expect(object expected, object actual)
        {
            if (!string.Equals(Convert.ToString(expected), Convert.ToString(actual), StringComparison.Ordinal))
            {
                fails++;
                Console.Error.WriteLine("FAIL expected <" + expected + "> but was <" + actual + ">");
            }
        }
    }
}

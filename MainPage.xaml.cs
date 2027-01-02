using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Lumen.Models;
using Lumen.Services;
using Windows.Gaming.Input;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Shapes;

namespace Lumen
{
    public sealed partial class MainPage : Page
    {
        readonly List<Game> games = new List<Game>();
        readonly List<Tile> tiles = new List<Tile>();
        readonly List<TextBlock> tabLabels = new List<TextBlock>();
        readonly List<Border> tabFrames = new List<Border>();
        readonly List<KeyValuePair<string, string>> folders = new List<KeyValuePair<string, string>>();
        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly string[] tabs = { "home", "games", "music", "video", "settings" };
        double pivotSlide;
        bool headerFocus;

        int tab;
        int focus;
        int systemFilter;
        string settingsSection = "";
        string gameGroup = "";
        bool bootEnabled = true;
        bool bootSkip;
        bool detailOpen;
        bool scrapeOpen;
        bool scanOpen;
        bool browseOpen;
        bool browseMedia;
        bool browseTheme;
        bool myGamesOpen;
        string myCategoryId = "all";
        bool modalOpen;
        int browseFocus;
        string browsePath = "";
        Library.BrowseEntry browseFolder;
        readonly List<Library.BrowseEntry> browseItems = new List<Library.BrowseEntry>();
        readonly List<Border> browseVisuals = new List<Border>();
        readonly Dictionary<string, Library.BrowseEntry> browseSelected = new Dictionary<string, Library.BrowseEntry>(StringComparer.OrdinalIgnoreCase);
        readonly Stack<Library.BrowseEntry> browseStack = new Stack<Library.BrowseEntry>();
        CancellationTokenSource scanCancel;
        float bootT;
        Game detailGame;
        CancellationTokenSource scrapeCancel;
        ContentDialog openDialog;
        DateTime lastBack = DateTime.MinValue;
        DateTime ignoreBackUntil = DateTime.MinValue;
        Pad prev;
        bool keyA, keyB, keyX, keyY, keyStart, keyLeft, keyRight, keyUp, keyDown, keyLB, keyRB;
        int holdLeft, holdRight, holdUp, holdDown;
        Ellipse bootGlow;
        readonly List<Ellipse> sparks = new List<Ellipse>();

        public MainPage()
        {
            InitializeComponent();
            IsTabStop = false;
            UseSystemFocusVisuals = false;
            XYFocusKeyboardNavigation = XYFocusKeyboardNavigationMode.Disabled;
            Loaded += OnLoaded;
            SizeChanged += OnSizeChanged;
        }

        void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            ApplySafeArea();
            if (myGamesOpen) PaintMyGames();
            else if (BootRoot.Visibility != Visibility.Visible && tiles.Count > 0)
                RebuildTiles();
        }

        void ApplySafeArea()
        {
            double w = ActualWidth > 0 ? ActualWidth : 1280;
            double h = ActualHeight > 0 ? ActualHeight : 720;
            double mx = Math.Max(48, w * 0.05);
            double my = Math.Max(32, h * 0.05);
            HomeRoot.Padding = new Thickness(mx, my, mx, my);
            BrowseRoot.Padding = new Thickness(mx, my, mx, my);
            DetailRoot.Padding = new Thickness(mx, my, mx, my);
        }

        async void OnLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                Theme.ApplyFocusBrushes();
                ThemeLibrary.EnsureBuiltIns();
                ApplySafeArea();
                ApplyTheme();
                StartSmokeIfRequested();
                bootEnabled = Store.GetBool("boot", true);
                ProfileName.Text = Store.GetString("profile", "player");
                DrawProfile();
                BuildTabs();
                timer.Interval = TimeSpan.FromMilliseconds(16);
                timer.Tick += OnTick;
                timer.Start();
                Window.Current.CoreWindow.KeyDown += OnKeyDown;
                if (bootEnabled) StartBoot();
                else FinishBoot();
                await RefreshAsync();
            }
            catch (Exception ex)
            {
                ShowDetail("startup failed", ex.Message, null);
            }
        }

        public void OnResumed()
        {
            try
            {
                if (!timer.IsEnabled) timer.Start();
                StatusLine.Text = "ready";
            }
            catch (Exception ex)
            {
                ShowDetail("resume failed", ex.Message, null);
            }
        }

        public async void OnReturnedFromEmulator()
        {
            ignoreBackUntil = DateTime.UtcNow.AddSeconds(1.5);
            try
            {
                StatusLine.Text = "back from the emulator";
                await RefreshAsync();
            }
            catch (Exception ex)
            {
                ShowDetail("refresh failed", ex.Message, null);
            }
        }

        void DrawProfile()
        {
            ProfileGlyph.Children.Clear();
            var head = new Ellipse { Width = 14, Height = 14, Fill = Brush(210, 210, 210) };
            Canvas.SetLeft(head, 13); Canvas.SetTop(head, 4);
            ProfileGlyph.Children.Add(head);
            var body = new Ellipse { Width = 26, Height = 16, Fill = Brush(180, 180, 180) };
            Canvas.SetLeft(body, 7); Canvas.SetTop(body, 20);
            ProfileGlyph.Children.Add(body);
        }

        void BuildTabs()
        {
            TabRow.Children.Clear();
            tabLabels.Clear();
            tabFrames.Clear();
            foreach (var name in tabs)
            {
                var tb = new TextBlock { Text = name, FontSize = 32, FontWeight = Windows.UI.Text.FontWeights.Light, Foreground = Brush(130, 130, 130) };
                var frame = new Border
                {
                    Child = tb,
                    Margin = new Thickness(0, 0, 28, 0),
                    Padding = new Thickness(2, 0, 2, 4),
                    BorderThickness = new Thickness(0, 0, 0, 4),
                    BorderBrush = Brush(0, 0, 0, 0)
                };
                TabRow.Children.Add(frame);
                tabLabels.Add(tb);
                tabFrames.Add(frame);
            }
            PaintTabs();
        }

        void PaintTabs()
        {
            for (int i = 0; i < tabLabels.Count; i++)
            {
                bool on = i == tab;
                tabLabels[i].Foreground = on ? new SolidColorBrush(Theme.Text) : new SolidColorBrush(Windows.UI.Color.FromArgb(255, 130, 130, 130));
                tabLabels[i].FontSize = on ? 36 : 28;
                tabLabels[i].FontWeight = on ? Windows.UI.Text.FontWeights.Light : Windows.UI.Text.FontWeights.Light;
                tabFrames[i].BorderBrush = on && headerFocus ? new SolidColorBrush(Theme.Focus) : (on ? new SolidColorBrush(Theme.Focus) : Brush(0, 0, 0, 0));
                tabFrames[i].BorderThickness = new Thickness(0, 0, 0, on && headerFocus ? 6 : 4);
            }
        }

        void StartBoot()
        {
            BootRoot.Visibility = Visibility.Visible;
            HomeRoot.Opacity = 0;
            bootT = 0;
            bootSkip = false;
            BootCanvas.Children.Clear();
            sparks.Clear();
            double cx = ActualWidth > 0 ? ActualWidth / 2 : 640;
            double cy = ActualHeight > 0 ? ActualHeight / 2 : 360;
            bootGlow = new Ellipse { Width = 220, Height = 220, Fill = Brush(40, 180, 50, 70) };
            Canvas.SetLeft(bootGlow, cx - 110); Canvas.SetTop(bootGlow, cy - 110);
            BootCanvas.Children.Add(bootGlow);
            var ring = new Ellipse { Width = 120, Height = 120, Stroke = Brush(90, 220, 80), StrokeThickness = 10, Fill = Brush(10, 30, 12, 180) };
            Canvas.SetLeft(ring, cx - 60); Canvas.SetTop(ring, cy - 60);
            BootCanvas.Children.Add(ring);
            for (int i = 0; i < 10; i++)
            {
                var e = new Ellipse { Width = 10, Height = 10, Fill = Brush(140, 255, 120, 200) };
                BootCanvas.Children.Add(e);
                sparks.Add(e);
            }
            if (ThemeLibrary.Current != null && !string.IsNullOrWhiteSpace(ThemeLibrary.Current.BootText))
            {
                BootName.Text = ThemeLibrary.Current.BootText;
                BootGlow.Text = ThemeLibrary.Current.BootText;
            }
            BootBrand.Opacity = 0;
            BootBrand.RenderTransform = new TranslateTransform { Y = 18 };
            _ = Sound.PlayBootAsync();
        }

        void FinishBoot()
        {
            Sound.StopBoot();
            BootRoot.Visibility = Visibility.Collapsed;
            BootRoot.IsHitTestVisible = false;
            HomeRoot.Opacity = 1;
            RebuildTiles();
        }

        async Task RefreshAsync()
        {
            scanCancel?.Cancel();
            scanCancel = new CancellationTokenSource();
            scanOpen = true;
            ScanRoot.Visibility = Visibility.Visible;
            ScanText.Text = "Looking for games";
            var token = scanCancel.Token;
            var progress = new Progress<string>(text => ScanText.Text = text);
            try
            {
                var found = await Library.ScanAsync(progress, token);
                games.Clear();
                games.AddRange(found);
                foreach (var g in games)
                {
                    token.ThrowIfCancellationRequested();
                    await Art.LoadAsync(g);
                }
                folders.Clear();
                folders.AddRange(await Library.ListFoldersAsync());
                StatusLine.Text = games.Count == 0 ? "add a folder or USB drive to begin" : games.Count + " games";
            }
            catch (OperationCanceledException)
            {
                StatusLine.Text = "scan cancelled";
            }
            catch (Exception ex)
            {
                ShowDetail("scan failed", ex.Message, null);
            }
            finally
            {
                scanOpen = false;
                ScanRoot.Visibility = Visibility.Collapsed;
                RebuildTiles();
            }
        }

        void RebuildTiles()
        {
            tiles.Clear();
            TileCanvas.Children.Clear();
            RailCanvas.Children.Clear();
            PaintTabs();

            if (tab != 1)
            {
                myGamesOpen = false;
                MyGamesRoot.Visibility = Visibility.Collapsed;
            }
            if (tab != 2 && tab != 3)
            {
                mediaOpen = false;
                MediaRoot.Visibility = Visibility.Collapsed;
            }
            if (tab == 0) BuildHome();
            else if (tab == 1)
            {
                OpenMyGames();
                return;
            }
            else if (tab == 2)
            {
                OpenMusic();
                return;
            }
            else if (tab == 3)
            {
                OpenVideo();
                return;
            }
            else BuildSettings();
            HomeRoot.Visibility = Visibility.Visible;
            ApplyTheme();

            AddRail("folder", "folder", 0);
            AddRail("scrape", "scrape", 1);
            AddRail("about", "about", 2);
            AddRail("exit", "exit", 3);

            if (focus >= tiles.Count) focus = 0;
            double bottom = 720;
            double right = 900;
            foreach (var t in tiles)
            {
                if (t.Kind == "rail") continue;
                bottom = Math.Max(bottom, t.Y + t.H + 24);
                right = Math.Max(right, t.X + t.W + 24);
            }
            TileCanvas.Height = bottom;
            TileCanvas.Width = right;
            PaintFocus();
            ScrollFocusIntoView();
            HintText.Text = tab == 1 ? "Launch    Y Pin" : "Select";
        }

        void BuildHome()
        {
            var recent = RecentGames();
            var pinned = games.Where(g => g.Pinned).ToList();
            var featured = recent.FirstOrDefault() ?? pinned.FirstOrDefault() ?? games.FirstOrDefault();
            AddGameTile(featured, 0, 0, 316, 316, featured == null ? "no games yet" : featured.Title);
            AddAction("my games", "mygames", 322, 0, 150, 150, true);
            AddAction("music", "music", 322, 156, 150, 150, true);
            AddAction("video", "video", 478, 0, 150, 150, true);
            AddAction("emulators", "emulators", 478, 156, 150, 150, true);
            int i = 0;
            foreach (var g in pinned.Take(4))
            {
                AddGameTile(g, 634 + (i % 2) * 156, (i / 2) * 156, 150, 150, g.Title);
                i++;
            }
            double x = 0;
            foreach (var g in recent.Take(5))
            {
                AddGameTile(g, x, 322, 150, 150, g.Title);
                x += 156;
            }
        }

        void BuildGames()
        {
            double size = Theme.Tile;
            double step = size + Theme.Gap;
            var groups = GameGroups();
            double avail = TileScroll.ViewportWidth > 8 ? TileScroll.ViewportWidth : Math.Max(640, ActualWidth - 220);
            int cols = Math.Max(1, (int)(avail / step));
            AddSystemTile("all", "ALL", games.Count, "group:", 0, 0, size);
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                int slot = i + 1;
                AddSystemTile(g.Id, g.Label, g.Count, "group:" + g.Id, (slot % cols) * step, (slot / cols) * step, size);
            }
            var shown = ShownGames(groups);
            int systemRows = (groups.Count / cols) + 1;
            double y = systemRows * step + 8;
            double x = 0;
            int col = 0;
            foreach (var game in shown)
            {
                AddGameTile(game, x, y, size, size, game.Title);
                x += step;
                if (++col >= 5) { col = 0; x = 0; y += step; }
            }
            if (shown.Count == 0) AddAction("empty library", "folder", 0, y, size * 2, size, false);
        }

        sealed class GameGroup
        {
            public string Id;
            public string Label;
            public int Count;
        }

        List<GameGroup> GameGroups()
        {
            if (Theme.GroupBy == "emulator")
            {
                return games.GroupBy(g => Emulators.Mode(g.SystemId))
                    .OrderBy(g => g.Key)
                    .Select(g => new GameGroup { Id = "emu:" + g.Key, Label = g.Key, Count = g.Count() })
                    .ToList();
            }
            return Library.Systems.Where(s => games.Any(g => g.SystemId == s.Id))
                .Select(s => new GameGroup { Id = s.Id, Label = ShortLabel(s), Count = games.Count(g => g.SystemId == s.Id) })
                .ToList();
        }

        static string ShortLabel(SystemInfo s)
        {
            switch (s.Id)
            {
                case "nes": return "NES";
                case "snes": return "SNES";
                case "n64": return "N64";
                case "gb": return "GB";
                case "gbc": return "GBC";
                case "gba": return "GBA";
                case "genesis": return "GEN";
                case "sms": return "SMS";
                case "gg": return "GG";
                case "ps1": return "PS1";
                case "ps2": return "PS2";
                case "psp": return "PSP";
                case "gamecube": return "GCN";
                case "wii": return "WII";
                case "switch": return "SWITCH";
                case "arcade": return "ARC";
                case "pce": return "PCE";
                default: return s.Id.ToUpperInvariant();
            }
        }

        List<Game> ShownGames(List<GameGroup> groups)
        {
            if (string.IsNullOrEmpty(gameGroup)) return games.ToList();
            if (gameGroup.StartsWith("emu:"))
            {
                var mode = gameGroup.Substring(4);
                return games.Where(g => Emulators.Mode(g.SystemId) == mode).ToList();
            }
            return games.Where(g => g.SystemId == gameGroup).ToList();
        }

        void CycleGroup(int delta)
        {
            var groups = GameGroups();
            var ids = new List<string> { "" };
            ids.AddRange(groups.Select(g => g.Id));
            int i = ids.IndexOf(gameGroup);
            if (i < 0) i = 0;
            gameGroup = ids[(i + delta + ids.Count) % ids.Count];
            focus = 0;
            RebuildTiles();
        }

        void BuildApps()
        {
            int i = 0;
            foreach (var app in Apps.Load())
            {
                AddAction(app.Name, "app:" + i, (i % 4) * 156, (i / 4) * 156, 150, 150, true);
                i++;
            }
            AddAction("add app", "add-app", (i % 4) * 156, (i / 4) * 156, 150, 150, false);
        }

        void ApplyTheme()
        {
            Root.Background = Theme.PageBrush();
            var fontPath = ThemeLibrary.AssetPath(ThemeLibrary.Current?.Font);
            if (fontPath != null)
            {
                try
                {
                    var family = new FontFamily("ms-appdata:///local/themes/" + ThemeLibrary.Current.Id + "/" + ThemeLibrary.Current.Font.Replace('\\', '/'));
                    foreach (var label in tabLabels) label.FontFamily = family;
                }
                catch { }
            }
            var ink = Theme.Dark ? Brush(235, 235, 235) : Brush(42, 42, 42);
            HintText.Foreground = ink;
            StatusLine.Foreground = ink;
            PaintTabs();
        }

        void BuildSettings()
        {
            if (string.IsNullOrEmpty(settingsSection))
            {
                AddAction("themes", "section:themes", 0, 0, 316, 150, true);
                AddAction("boot", "section:boot", 322, 0, 316, 150, true);
                AddAction("library", "section:library", 0, 156, 316, 150, true);
                AddAction("emulators", "section:emulators", 322, 156, 316, 150, true);
                AddAction("controls", "section:controls", 0, 312, 316, 150, false);
                AddAction("about", "about", 322, 312, 316, 150, false);
                return;
            }
            AddAction("back", "section:", 0, 0, 150, 84, true);
            if (settingsSection == "themes")
            {
                AddAction("import theme", "import-theme", 0, 96, 316, 84, true);
                AddAction("reset theme", "reset-theme", 322, 96, 316, 84, true);
                int ti = 0;
                foreach (var pack in ThemeLibrary.List())
                {
                    AddAction(pack.Name, "theme:" + pack.Id, (ti % 2) * 322, 196 + (ti / 2) * 92, 306, 84, pack.Id == ThemeLibrary.Current.Id);
                    ti++;
                }
                AddAction("delete custom theme", "delete-theme", 0, 196 + ((ti + 1) / 2) * 92, 316, 84, false);
                return;
            }
            if (settingsSection == "themes-old")
            {
                AddAction("theme: " + Theme.Name, "cycle-theme", 0, 96, 316, 100, true);
                AddAction("background: " + Theme.Background, "cycle-bg", 322, 96, 316, 100, true);
                AddAction("custom image", "pick-bg", 0, 208, 316, 100, false);
                AddAction("tile size: " + Theme.TileSize, "cycle-tile", 322, 208, 316, 100, false);
                AddAction("density: " + Theme.Density, "cycle-density", 0, 320, 316, 100, false);
                AddAction("font: " + Theme.FontSize, "cycle-font", 322, 320, 316, 100, false);
                AddAction("group by: " + Theme.GroupBy, "cycle-group", 0, 432, 316, 100, true);
                return;
            }
            if (settingsSection == "boot")
            {
                AddAction(Store.GetBool("boot", true) ? "boot: on" : "boot: off", "toggle-boot", 0, 96, 316, 100, true);
                AddAction(Store.GetBool("sounds", true) ? "sounds: on" : "sounds: off", "toggle-sound", 322, 96, 316, 100, true);
                AddAction(Store.GetBool("bootSound", true) ? "boot sound: on" : "boot sound: off", "toggle-boot-sound", 0, 208, 316, 100, true);
                AddAction(Sound.HasCustomBoot() ? "custom boot sound" : "pick boot sound", "pick-boot-sound", 322, 208, 316, 100, true);
                AddAction("reset boot sound", "reset-boot-sound", 0, 320, 316, 100, false);
                AddAction("volume " + (int)Math.Round(Sound.Volume * 100), "volume", 322, 320, 316, 100, false);
                return;
            }
            if (settingsSection == "library")
            {
                AddAction("add folders", "folder", 0, 96, 316, 100, true);
                AddAction("rescan all", "rescan", 322, 96, 316, 100, true);
                AddAction("add media folders", "media-folder", 0, 528, 316, 84, true);
                AddAction("IPTV playlist", "iptv-playlist", 322, 528, 316, 84, true);
                AddAction("IPTV guide URL", "iptv-epg", 0, 620, 316, 84, false);
                AddAction("Neo360 includes no channels or playlists", "none", 322, 620, 316, 84, false);
                AddAction("scrape box art", "scrape", 0, 208, 316, 100, true);
                AddAction(Store.GetBool("artBesideGames", false) ? "art: next to games" : "art: local cache", "toggle-art", 322, 208, 316, 100, false);
                AddAction(Store.GetBool("useScreenScraper", false) ? "screenscraper: on" : "screenscraper: off", "toggle-ss", 0, 320, 316, 100, false);
                AddAction("ss account", "ss-account", 322, 320, 316, 100, false);
                AddAction("system picker", "picker", 0, 432, 316, 84, false);
                for (int f = 0; f < folders.Count; f++)
                {
                    var label = folders[f].Value;
                    if (label.Length > 24) label = label.Substring(label.Length - 24);
                    double y = 528 + f * 90;
                    AddAction("rescan " + label, "rescan:" + f, 0, y, 470, 84, false);
                    AddAction("remove", "rm:" + f, 476, y, 150, 84, false);
                }
                return;
            }
            if (settingsSection == "emulators")
            {
                int i = 0;
                foreach (var sys in Library.Systems)
                {
                    AddAction(sys.Name + " · " + Emulators.Mode(sys.Id), "sys:" + sys.Id, (i % 2) * 322, 96 + (i / 2) * 96, 316, 84, false);
                    i++;
                }
                return;
            }
            AddAction("D-pad move   A select   B back", "none", 0, 96, 640, 84, false);
            AddAction("X or Y tick folders   Start add", "none", 0, 192, 640, 84, false);
            AddAction("LB RB tabs, or systems on games", "none", 0, 288, 640, 84, false);
            AddAction("exit Neo360", "exit", 0, 384, 316, 84, true);
        }

        List<Game> RecentGames()
        {
            var ids = Store.GetList("recent");
            return ids.Select(id => games.FirstOrDefault(g => g.Id == id)).Where(g => g != null).ToList();
        }

        List<Game> FilteredGames(List<SystemInfo> systems)
        {
            if (systemFilter < 0 || systems.Count == 0) return games.ToList();
            var id = systems[Math.Min(systemFilter, systems.Count - 1)].Id;
            return games.Where(g => g.SystemId == id).ToList();
        }

        void AddGameTile(Game g, double x, double y, double w, double h, string title)
        {
            var t = new Tile { Kind = "game", Title = title, Game = g, Action = g == null ? "folder" : "launch", X = x, Y = y, W = w, H = h };
            var border = MakeTile(t, g != null && g.Art != null ? (Brush)null : Brush(70, 70, 70));
            if (g != null && g.Art != null)
            {
                var img = new Image { Source = g.Art, Stretch = Stretch.UniformToFill };
                ((Grid)border.Child).Children.Insert(0, img);
            }
            tiles.Add(t);
        }

        void AddAction(string title, string action, double x, double y, double w, double h, bool green)
        {
            var t = new Tile { Kind = green ? "green" : "plain", Title = title, Action = action, X = x, Y = y, W = w, H = h };
            var accent = Theme.Accent;
            MakeTile(t, green ? new SolidColorBrush(accent) : Brush(70, 70, 70));
            tiles.Add(t);
        }

        void AddSystemTile(string id, string label, int count, string action, double x, double y, double size)
        {
            var t = new Tile { Kind = "system", Title = label, Action = action, X = x, Y = y, W = size, H = size };
            var border = MakeTile(t, new SolidColorBrush(Theme.Accent));
            var grid = (Grid)border.Child;
            var custom = CustomIcon(id);
            if (custom != null)
                grid.Children.Insert(0, new Image { Source = custom, Stretch = Stretch.Uniform, Margin = new Thickness(18, 12, 18, 36) });
            else
                grid.Children.Insert(0, DrawController(id, label, size));
            var badge = new Border
            {
                Background = Brush(16, 16, 16, 180),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(8, 8, 0, 0),
                Padding = new Thickness(6, 2, 6, 2),
                Child = new TextBlock { Text = label + "  " + count, Foreground = Brush(255, 255, 255), FontSize = 12 }
            };
            grid.Children.Add(badge);
            tiles.Add(t);
        }

        static BitmapImage CustomIcon(string label)
        {
            try
            {
                var name = (label ?? "").ToLowerInvariant().Replace("emu:", "");
                var path = System.IO.Path.Combine(Windows.Storage.ApplicationData.Current.LocalFolder.Path, "icons", name + ".png");
                if (!System.IO.File.Exists(path)) return null;
                return new BitmapImage(new Uri(path));
            }
            catch { return null; }
        }

        Canvas DrawController(string id, string label, double size)
        {
            var canvas = new Canvas { Width = size, Height = size };
            var ink = Brush(255, 255, 255);
            var cut = Brush(40, 40, 40);
            string key = (id ?? "").ToLowerInvariant();
            double cx = size / 2;
            if (key == "ps2" || key == "ps1")
            {
                AddShape(canvas, new Rectangle { Width = 78, Height = 34, RadiusX = 12, RadiusY = 12, Fill = ink }, cx - 39, 40);
                AddShape(canvas, new Rectangle { Width = 16, Height = 28, RadiusX = 6, RadiusY = 6, Fill = ink }, cx - 40, 66);
                AddShape(canvas, new Rectangle { Width = 16, Height = 28, RadiusX = 6, RadiusY = 6, Fill = ink }, cx + 24, 66);
                AddShape(canvas, new Ellipse { Width = 12, Height = 12, Fill = cut }, cx - 16, 58);
                AddShape(canvas, new Ellipse { Width = 12, Height = 12, Fill = cut }, cx + 6, 58);
                AddShape(canvas, new Rectangle { Width = 4, Height = 14, Fill = cut }, cx - 30, 48);
                AddShape(canvas, new Rectangle { Width = 14, Height = 4, Fill = cut }, cx - 35, 53);
            }
            else if (key == "switch")
            {
                AddShape(canvas, new Rectangle { Width = 18, Height = 62, RadiusX = 8, RadiusY = 8, Fill = ink }, cx - 40, 34);
                AddShape(canvas, new Rectangle { Width = 18, Height = 62, RadiusX = 8, RadiusY = 8, Fill = ink }, cx + 22, 34);
                AddShape(canvas, new Ellipse { Width = 10, Height = 10, Fill = cut }, cx - 36, 44);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 27, 42);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 27, 54);
            }
            else if (key == "gamecube")
            {
                AddShape(canvas, new Ellipse { Width = 78, Height = 58, Fill = ink }, cx - 39, 40);
                AddShape(canvas, new Ellipse { Width = 16, Height = 16, Fill = cut }, cx - 22, 52);
                AddShape(canvas, new Ellipse { Width = 12, Height = 12, Fill = cut }, cx + 10, 62);
                AddShape(canvas, new Ellipse { Width = 10, Height = 10, Fill = cut }, cx + 8, 48);
            }
            else if (key == "n64")
            {
                AddShape(canvas, new Rectangle { Width = 14, Height = 46, RadiusX = 4, RadiusY = 4, Fill = ink }, cx - 36, 40);
                AddShape(canvas, new Rectangle { Width = 16, Height = 52, RadiusX = 4, RadiusY = 4, Fill = ink }, cx - 8, 36);
                AddShape(canvas, new Rectangle { Width = 14, Height = 46, RadiusX = 4, RadiusY = 4, Fill = ink }, cx + 22, 40);
                AddShape(canvas, new Ellipse { Width = 12, Height = 12, Fill = cut }, cx - 6, 58);
            }
            else if (key == "snes")
            {
                AddShape(canvas, new Rectangle { Width = 88, Height = 36, RadiusX = 14, RadiusY = 14, Fill = ink }, cx - 44, 48);
                AddShape(canvas, new Rectangle { Width = 4, Height = 14, Fill = cut }, cx - 30, 58);
                AddShape(canvas, new Rectangle { Width = 14, Height = 4, Fill = cut }, cx - 35, 63);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 16, 54);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 26, 60);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 16, 66);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 6, 60);
            }
            else if (key == "genesis" || key == "sms" || key == "gg" || key == "pce")
            {
                AddShape(canvas, new Rectangle { Width = 84, Height = 38, RadiusX = 16, RadiusY = 16, Fill = ink }, cx - 42, 48);
                AddShape(canvas, new Ellipse { Width = 14, Height = 14, Fill = cut }, cx - 30, 60);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 8, 62);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 18, 62);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 28, 62);
            }
            else if (key == "nes")
            {
                AddShape(canvas, new Rectangle { Width = 86, Height = 32, Fill = ink }, cx - 43, 50);
                AddShape(canvas, new Rectangle { Width = 4, Height = 14, Fill = cut }, cx - 30, 58);
                AddShape(canvas, new Rectangle { Width = 14, Height = 4, Fill = cut }, cx - 35, 63);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 16, 62);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 28, 62);
            }
            else if (key == "gba" || key == "gb" || key == "gbc" || key == "psp")
            {
                AddShape(canvas, new Rectangle { Width = 92, Height = 40, RadiusX = 10, RadiusY = 10, Fill = ink }, cx - 46, 46);
                AddShape(canvas, new Rectangle { Width = 30, Height = 20, Fill = cut }, cx - 15, 56);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 24, 56);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx + 34, 62);
            }
            else if (key == "wii")
            {
                AddShape(canvas, new Rectangle { Width = 22, Height = 74, RadiusX = 8, RadiusY = 8, Fill = ink }, cx - 11, 28);
                AddShape(canvas, new Rectangle { Width = 4, Height = 12, Fill = cut }, cx - 2, 40);
                AddShape(canvas, new Rectangle { Width = 12, Height = 4, Fill = cut }, cx - 6, 44);
                AddShape(canvas, new Ellipse { Width = 8, Height = 8, Fill = cut }, cx - 4, 60);
            }
            else
            {
                string mark = (label ?? id ?? "?").ToUpperInvariant();
                if (mark.StartsWith("EMU:")) mark = mark.Substring(4);
                if (mark.Length > 8) mark = mark.Substring(0, 8);
                AddShape(canvas, new Rectangle { Width = 70, Height = 44, RadiusX = 6, RadiusY = 6, Stroke = ink, StrokeThickness = 3 }, cx - 35, 42);
                var text = new TextBlock { Text = mark, Foreground = ink, FontSize = 13, FontWeight = Windows.UI.Text.FontWeights.SemiBold };
                canvas.Children.Add(text);
                Canvas.SetLeft(text, cx - 28);
                Canvas.SetTop(text, 54);
            }
            return canvas;
        }

        static void AddShape(Canvas canvas, FrameworkElement shape, double x, double y)
        {
            Canvas.SetLeft(shape, x);
            Canvas.SetTop(shape, y);
            canvas.Children.Add(shape);
        }

        Border MakeTile(Tile t, Brush bg)
        {
            var glow = new Border
            {
                Width = t.W + 16,
                Height = t.H + 16,
                Background = Brush(93, 194, 30, 70),
                Visibility = Visibility.Collapsed
            };
            Canvas.SetLeft(glow, t.X - 8);
            Canvas.SetTop(glow, t.Y - 8);
            TileCanvas.Children.Add(glow);
            t.Glow = glow;
            var border = new Border { Width = t.W, Height = t.H, Background = bg ?? new SolidColorBrush(Theme.TileColor), CornerRadius = new CornerRadius(ThemeLibrary.Current == null ? 0 : ThemeLibrary.Current.CornerRadius) };
            var grid = new Grid();
            grid.Children.Add(new TextBlock
            {
                Text = t.Title,
                Foreground = Brush(255, 255, 255),
                FontSize = t.H > 200 ? Theme.Label + 6 : Theme.Label,
                Margin = new Thickness(10, 0, 8, 10),
                VerticalAlignment = VerticalAlignment.Bottom,
                TextWrapping = TextWrapping.Wrap
            });
            border.Child = grid;
            Canvas.SetLeft(border, t.X);
            Canvas.SetTop(border, t.Y);
            TileCanvas.Children.Add(border);
            t.Visual = border;
            return border;
        }

        void AddRail(string title, string action, int index)
        {
            var t = new Tile { Kind = "rail", Title = title, Action = action, X = 0, Y = 8 + index * 92, W = 84, H = 84 };
            var glow = new Border
            {
                Width = t.W + 16,
                Height = t.H + 16,
                Background = Brush(93, 194, 30, 90),
                Visibility = Visibility.Collapsed
            };
            Canvas.SetLeft(glow, 0);
            Canvas.SetTop(glow, t.Y - 8);
            RailCanvas.Children.Add(glow);
            t.Glow = glow;
            var border = new Border { Width = t.W, Height = t.H, Background = new SolidColorBrush(Theme.Accent) };
            border.Child = new TextBlock { Text = title, Foreground = Brush(255, 255, 255), FontSize = 13, Margin = new Thickness(8, 0, 4, 8), VerticalAlignment = VerticalAlignment.Bottom };
            Canvas.SetLeft(border, 8);
            Canvas.SetTop(border, t.Y);
            RailCanvas.Children.Add(border);
            t.Visual = border;
            tiles.Add(t);
        }

        void PaintFocus()
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                var t = tiles[i];
                bool on = i == focus;
                t.Visual.BorderBrush = Brush(93, 194, 30);
                t.Visual.BorderThickness = new Thickness(on ? 4 : 0);
                t.Visual.Width = on ? t.W + 8 : t.W;
                t.Visual.Height = on ? t.H + 8 : t.H;
                if (t.Glow != null) t.Glow.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                if (t.Kind != "rail")
                {
                    Canvas.SetLeft(t.Visual, on ? t.X - 4 : t.X);
                    Canvas.SetTop(t.Visual, on ? t.Y - 4 : t.Y);
                }
                else if (on)
                {
                    Canvas.SetLeft(t.Visual, 4);
                    Canvas.SetTop(t.Visual, t.Y - 4);
                }
                else
                {
                    Canvas.SetLeft(t.Visual, 8);
                    Canvas.SetTop(t.Visual, t.Y);
                }
            }
        }

        void MoveFocus(int dx, int dy)
        {
            if (tiles.Count == 0) return;
            var cur = tiles[focus];
            int best = focus;
            double bestScore = 1e9;
            double railBase = Math.Max(TileCanvas.Width, 900);
            double cx = cur.X + cur.W / 2 + (cur.Kind == "rail" ? railBase : 0);
            double cy = cur.Y + cur.H / 2;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (i == focus) continue;
                var t = tiles[i];
                double tx = t.X + t.W / 2 + (t.Kind == "rail" ? railBase : 0);
                double ty = t.Y + t.H / 2;
                double vx = tx - cx, vy = ty - cy;
                if (dx < 0 && vx >= -4) continue;
                if (dx > 0 && vx <= 4) continue;
                if (dy < 0 && vy >= -4) continue;
                if (dy > 0 && vy <= 4) continue;
                double score = vx * vx + vy * vy;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            if (best != focus)
            {
                focus = best;
                PaintFocus();
                ScrollFocusIntoView();
                _ = Sound.PlayAsync(false);
            }
        }

        void ScrollFocusIntoView()
        {
            if (focus < 0 || focus >= tiles.Count) return;
            var t = tiles[focus];
            if (t.Kind == "rail") return;
            double view = TileScroll.ViewportHeight > 0 ? TileScroll.ViewportHeight : 640;
            double top = TileScroll.VerticalOffset;
            double? nextY = null;
            if (t.Y < top) nextY = Math.Max(0, t.Y - 8);
            else if (t.Y + t.H > top + view) nextY = t.Y + t.H - view + 8;
            double wide = TileScroll.ViewportWidth > 0 ? TileScroll.ViewportWidth : 900;
            double left = TileScroll.HorizontalOffset;
            double? nextX = null;
            if (t.X < left) nextX = Math.Max(0, t.X - 8);
            else if (t.X + t.W > left + wide) nextX = t.X + t.W - wide + 8;
            if (nextX != null || nextY != null) TileScroll.ChangeView(nextX, nextY, null, true);
        }

        void AnimatePivot()
        {
            if (Math.Abs(pivotSlide) < 0.5) { pivotSlide = 0; HomeRoot.RenderTransform = null; return; }
            pivotSlide *= 0.72;
            HomeRoot.RenderTransform = new TranslateTransform { X = pivotSlide };
        }

        bool AtTopOfTab()
        {
            if (tiles.Count == 0 || focus < 0 || focus >= tiles.Count) return true;
            double y = tiles[focus].Y;
            foreach (var tile in tiles)
                if (tile.Y < y - 4) return false;
            return true;
        }

        void ChangeTab(int delta)
        {
            tab = (tab + delta + tabs.Length) % tabs.Length;
            focus = 0;
            pivotSlide = delta >= 0 ? 80 : -80;
            _ = Sound.PlayAsync(true);
            RebuildTiles();
        }

        async Task ActivateAsync()
        {
            try
            {
                await ActivateCoreAsync();
            }
            catch (Exception ex)
            {
                ShowDetail("action failed", ex.Message, null);
            }
        }

        async Task ActivateCoreAsync()
        {
            _ = Sound.PlayAsync(false);
            if (focus < 0 || focus >= tiles.Count) return;
            var tile = tiles[focus];
            if (tile.Action == "none") return;
            if (tile.Action == "exit") { await ConfirmExitAsync(); return; }
            if (tile.Action != null && tile.Action.StartsWith("section:"))
            {
                settingsSection = tile.Action.Substring(8);
                focus = 0;
                RebuildTiles();
                return;
            }
            if (tile.Action != null && tile.Action.StartsWith("group:"))
            {
                gameGroup = tile.Action.Length > 6 ? tile.Action.Substring(6) : "";
                focus = 0;
                RebuildTiles();
                return;
            }
            if (tile.Action != null && tile.Action.StartsWith("theme:"))
            {
                try { ThemeLibrary.Apply(tile.Action.Substring(6)); ApplyTheme(); RebuildTiles(); }
                catch (Exception ex) { ShowDetail("theme", ex.Message, null); }
                return;
            }
            if (tile.Action == "reset-theme") { ThemeLibrary.Reset(); ApplyTheme(); RebuildTiles(); return; }
            if (tile.Action == "delete-theme")
            {
                try { ThemeLibrary.Delete(ThemeLibrary.Current.Id); ApplyTheme(); RebuildTiles(); }
                catch (Exception ex) { ShowDetail("theme", ex.Message, null); }
                return;
            }
            if (tile.Action == "import-theme")
            {
                browseTheme = true;
                browseMedia = false;
                await OpenBrowserAsync();
                return;
            }
            if (tile.Action == "cycle-theme") { Theme.Cycle("theme", "green", "green", "blue", "orange", "purple", "red", "dark"); RebuildTiles(); return; }
            if (tile.Action == "cycle-bg") { Theme.Cycle("background", "gradient", "gradient", "gray", "white", "dark", "custom"); RebuildTiles(); return; }
            if (tile.Action == "cycle-tile") { Theme.Cycle("tileSize", "medium", "small", "medium", "large"); RebuildTiles(); return; }
            if (tile.Action == "cycle-density") { Theme.Cycle("density", "normal", "compact", "normal", "roomy"); RebuildTiles(); return; }
            if (tile.Action == "cycle-font") { Theme.Cycle("fontSize", "medium", "small", "medium", "large"); RebuildTiles(); return; }
            if (tile.Action == "cycle-group") { Theme.Cycle("groupBy", "console", "console", "emulator"); gameGroup = ""; RebuildTiles(); return; }
            if (tile.Action == "pick-bg") { await PickBackgroundAsync(); return; }
            if (tile.Action == "launch" && tile.Game != null) { await LaunchGameAsync(tile.Game); return; }
            if (tile.Action == "folder")
            {
                browseMedia = false;
                await OpenBrowserAsync();
                return;
            }
            if (tile.Action == "media-folder")
            {
                await AddMediaFoldersAsync();
                return;
            }
            if (tile.Action == "iptv-playlist") { await EditIptvAsync(false); return; }
            if (tile.Action == "iptv-epg") { await EditIptvAsync(true); return; }
            if (tile.Action == "picker")
            {
                modalOpen = true;
                string err;
                try { err = await Library.PickFolderAsync(); }
                finally { modalOpen = false; }
                if (err == null) await RefreshAsync();
                else if (err != "No folder was selected." && err != "That folder is already in the library.") ShowDetail("add folder", err, null);
                else StatusLine.Text = err;
                return;
            }
            if (tile.Action == "rescan" || (tile.Action != null && tile.Action.StartsWith("rescan:")))
            {
                await RefreshAsync();
                if (!scanOpen) ShowDetail("scan finished", ScanSummary(), null);
                return;
            }
            if (tile.Action == "usb")
            {
                browseMedia = false;
                await OpenBrowserAsync();
                return;
            }
            if (tile.Action != null && tile.Action.StartsWith("rm:"))
            {
                int i = int.Parse(tile.Action.Substring(3));
                if (i >= 0 && i < folders.Count)
                {
                    await Library.RemoveFolderAsync(folders[i].Key);
                    await RefreshAsync();
                }
                return;
            }
            if (tile.Action == "scrape") { await StartScrapeAsync(games, true); return; }
            if (tile.Action == "toggle-boot") { Store.SetBool("boot", !Store.GetBool("boot", true)); RebuildTiles(); return; }
            if (tile.Action == "toggle-sound") { Store.SetBool("sounds", !Store.GetBool("sounds", true)); RebuildTiles(); return; }
            if (tile.Action == "toggle-boot-sound") { Store.SetBool("bootSound", !Store.GetBool("bootSound", true)); RebuildTiles(); return; }
            if (tile.Action == "pick-boot-sound")
            {
                modalOpen = true;
                try
                {
                    if (await Sound.PickCustomBootAsync()) StatusLine.Text = "custom boot sound saved";
                }
                catch (Exception ex) { ShowDetail("boot sound", ex.Message, null); }
                finally { modalOpen = false; }
                RebuildTiles();
                return;
            }
            if (tile.Action == "reset-boot-sound")
            {
                await Sound.ResetCustomBootAsync();
                StatusLine.Text = "boot sound reset to default";
                RebuildTiles();
                return;
            }
            if (tile.Action == "volume") { Sound.CycleVolume(); RebuildTiles(); return; }
            if (tile.Action == "toggle-art") { Store.SetBool("artBesideGames", !Store.GetBool("artBesideGames", false)); RebuildTiles(); return; }
            if (tile.Action == "toggle-ss") { Store.SetBool("useScreenScraper", !Store.GetBool("useScreenScraper", false)); RebuildTiles(); return; }
            if (tile.Action == "ss-account") { await EditScreenScraperAsync(); return; }
            if (tile.Action == "add-app") { await AddAppAsync(); return; }
            if (tile.Action == "filter")
            {
                var systems = Library.Systems.Where(s => games.Any(g => g.SystemId == s.Id)).ToList();
                systemFilter = systems.Count == 0 ? -1 : (systemFilter + 1) % systems.Count;
                RebuildTiles();
                return;
            }
            if (tile.Action != null && tile.Action.StartsWith("sys:"))
            {
                var id = tile.Action.Substring(4);
                await EditSystemAsync(id);
                return;
            }
            if (tile.Action != null && tile.Action.StartsWith("app:"))
            {
                int i = int.Parse(tile.Action.Substring(4));
                var apps = Apps.Load();
                if (i >= 0 && i < apps.Count)
                {
                    var err = await Launch.LaunchAppAsync(apps[i]);
                    if (err != null) ShowDetail("launch failed", err, null);
                }
                return;
            }
            if (tile.Action == "about")
            {
                ShowDetail("about Neo360", "Neo360 is a game frontend for Xbox Dev Mode.\nIt launches games in an installed emulator such as RetroArch.\nNo games, BIOS files, or box art are bundled.\nYou supply your own legally dumped files.", null);
                return;
            }
            if (tile.Action == "music")
            {
                tab = 2;
                OpenMusic();
                return;
            }
            if (tile.Action == "video" || tile.Action == "mymedia")
            {
                tab = 3;
                OpenVideo();
                return;
            }
            if (tile.Action == "emulators")
            {
                tab = 1;
                myCategoryId = "emu:retroarch";
                OpenMyGames();
                return;
            }
            if (tile.Action == "mygames" || tile.Action == "recent" || tile.Action == "pins")
            {
                tab = 1;
                if (tile.Action == "recent") myCategoryId = "recent";
                else if (tile.Action == "pins") myCategoryId = "pinned";
                else myCategoryId = "all";
                OpenMyGames();
            }
        }

        async Task LaunchGameAsync(Game g)
        {
            var sys = Library.FindSystem(g.SystemId);
            if (sys != null && !string.IsNullOrEmpty(sys.LaunchNote))
                StatusLine.Text = sys.LaunchNote;
            var err = await Launch.LaunchGameAsync(g);
            if (err != null) ShowDetail("launch failed", err, g);
        }

        void ShowDetail(string title, string body, Game g)
        {
            detailGame = g;
            DetailTitle.Text = title;
            DetailBody.Text = body;
            DetailArt.Source = g?.Art;
            DetailRoot.Visibility = Visibility.Visible;
            HomeRoot.Visibility = Visibility.Collapsed;
            BrowseRoot.Visibility = Visibility.Collapsed;
            MyGamesRoot.Visibility = Visibility.Collapsed;
            MediaRoot.Visibility = Visibility.Collapsed;
            PlayerRoot.Visibility = Visibility.Collapsed;
            detailOpen = true;
        }

        void HideDetail()
        {
            DetailRoot.Visibility = Visibility.Collapsed;
            if (playerOpen)
            {
                PlayerRoot.Visibility = Visibility.Visible;
                HomeRoot.Visibility = Visibility.Collapsed;
            }
            else if (mediaOpen)
            {
                MediaRoot.Visibility = Visibility.Visible;
                HomeRoot.Visibility = Visibility.Collapsed;
            }
            else if (myGamesOpen)
            {
                MyGamesRoot.Visibility = Visibility.Visible;
                HomeRoot.Visibility = Visibility.Collapsed;
            }
            else HomeRoot.Visibility = Visibility.Visible;
            detailOpen = false;
            detailGame = null;
        }

        async Task StartScrapeAsync(IList<Game> list, bool missingOnly)
        {
            scrapeCancel = new CancellationTokenSource();
            scrapeOpen = true;
            ScrapeRoot.Visibility = Visibility.Visible;
            var progress = new Progress<ScrapeProgress>(p =>
            {
                ScrapeBar.Maximum = Math.Max(1, p.Total);
                ScrapeBar.Value = p.Done;
                ScrapeText.Text = p.Done + " / " + p.Total + "   found " + p.Found + "\n" + (p.Current ?? "");
            });
            try
            {
                await Scraper.ScrapeManyAsync(list.ToList(), missingOnly, progress, scrapeCancel.Token);
            }
            catch (OperationCanceledException) { }
            scrapeOpen = false;
            ScrapeRoot.Visibility = Visibility.Collapsed;
            RebuildTiles();
        }

        async Task PinOrMenuAsync()
        {
            Tile tile = focus >= 0 && focus < tiles.Count ? tiles[focus] : null;
            var g = detailOpen ? detailGame : tile?.Game;
            if (g == null)
            {
                if (tile != null && tile.Action == "filter")
                {
                    var systems = Library.Systems.Where(s => games.Any(x => x.SystemId == s.Id)).ToList();
                    if (systemFilter >= 0 && systems.Count > 0)
                        await StartScrapeAsync(FilteredGames(systems), true);
                    else
                        await StartScrapeAsync(games, true);
                }
                else if (tile != null && tile.Action != null && tile.Action.StartsWith("sys:"))
                {
                    var id = tile.Action.Substring(4);
                    await StartScrapeAsync(games.Where(x => x.SystemId == id).ToList(), true);
                }
                return;
            }
            if (!detailOpen)
            {
                Store.TogglePin(g.Id);
                g.Pinned = Store.IsPinned(g.Id);
                RebuildTiles();
                StatusLine.Text = g.Pinned ? "pinned " + g.Title : "unpinned " + g.Title;
                return;
            }
            ShowDetail(g.Title, "Y again scrapes this game.\n\n" + DetailBody.Text, g);
            await Scraper.ScrapeOneAsync(g, null, CancellationToken.None);
            await Art.LoadAsync(g);
            var matches = await Scraper.SuggestMatchesAsync(g, CancellationToken.None);
            ShowDetail(g.Title, DetailsText(g) + "\n\nmatches:\n" + string.Join("\n", matches), g);
        }

        async Task EditSystemAsync(string id)
        {
            var sys = Library.FindSystem(id);
            var mode = new ComboBox { Header = "Launch mode" };
            mode.Items.Add("retroarch");
            if (sys != null && !string.IsNullOrEmpty(sys.StandaloneProtocol))
                mode.Items.Add(sys.StandaloneProtocol);
            mode.Items.Add("file");
            mode.SelectedItem = Emulators.Mode(id);
            if (mode.SelectedItem == null) mode.SelectedIndex = 0;
            var core = new TextBox { Header = "RetroArch core", Text = Emulators.GetCore(id) };
            var pfn = new TextBox { Header = "Package family name", Text = Emulators.GetPackage(id) };
            var panel = new StackPanel();
            panel.Children.Add(mode);
            panel.Children.Add(core);
            panel.Children.Add(pfn);
            var dlg = new ContentDialog { Title = sys?.Name ?? id, Content = panel, PrimaryButtonText = "Save", CloseButtonText = "Cancel" };
            var result = await ShowDialogAsync(dlg);
            if (result != ContentDialogResult.Primary) return;
            Emulators.SetMode(id, mode.SelectedItem as string ?? "retroarch");
            Emulators.SetCore(id, core.Text.Trim());
            Emulators.SetPackage(id, pfn.Text.Trim());
            RebuildTiles();
        }

        async Task AddAppAsync()
        {
            var name = new TextBox { Header = "Name" };
            var protocol = new TextBox { Header = "Protocol, for example retroarch:" };
            var pfn = new TextBox { Header = "Package family name (optional)" };
            var panel = new StackPanel();
            panel.Children.Add(name);
            panel.Children.Add(protocol);
            panel.Children.Add(pfn);
            var dlg = new ContentDialog { Title = "Add app", Content = panel, PrimaryButtonText = "Save", CloseButtonText = "Cancel" };
            var result = await ShowDialogAsync(dlg);
            if (result != ContentDialogResult.Primary) return;
            if (string.IsNullOrWhiteSpace(name.Text)) return;
            var apps = Apps.Load();
            apps.Add(new AppShortcut { Name = name.Text.Trim(), Protocol = protocol.Text.Trim(), PackageFamilyName = pfn.Text.Trim() });
            Apps.Save(apps);
            RebuildTiles();
        }

        async Task EditScreenScraperAsync()
        {
            var user = new TextBox { Header = "ScreenScraper user", Text = Store.GetString("ssUser") };
            var pass = new PasswordBox { Header = "ScreenScraper password" };
            var dev = new TextBox { Header = "Developer id", Text = Store.GetString("ssDevId") };
            var devPass = new PasswordBox { Header = "Developer password" };
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = "These stay on this console. Nothing is built into the app.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
            panel.Children.Add(user);
            panel.Children.Add(pass);
            panel.Children.Add(dev);
            panel.Children.Add(devPass);
            var dlg = new ContentDialog { Title = "ScreenScraper account", Content = panel, PrimaryButtonText = "Save", CloseButtonText = "Cancel" };
            var result = await ShowDialogAsync(dlg);
            if (result != ContentDialogResult.Primary) return;
            Store.SetString("ssUser", user.Text.Trim());
            if (!string.IsNullOrEmpty(pass.Password)) Store.SetString("ssPass", pass.Password);
            Store.SetString("ssDevId", dev.Text.Trim());
            if (!string.IsNullOrEmpty(devPass.Password)) Store.SetString("ssDevPass", devPass.Password);
            StatusLine.Text = "screenscraper account saved";
        }

        async Task OpenBrowserAsync()
        {
            try
            {
                browseOpen = true;
                browseSelected.Clear();
                browseStack.Clear();
                browseFolder = null;
                browsePath = "drives";
                BrowseRoot.Visibility = Visibility.Visible;
                HomeRoot.Visibility = Visibility.Collapsed;
                await LoadBrowseRootsAsync();
            }
            catch (Exception ex)
            {
                browseOpen = false;
                BrowseRoot.Visibility = Visibility.Collapsed;
                HomeRoot.Visibility = Visibility.Visible;
                ShowDetail("folder browser", ex.Message, null);
            }
        }

        async Task LoadBrowseRootsAsync()
        {
            browseItems.Clear();
            browseItems.AddRange(await Library.ListRootsAsync());
            browseFocus = 0;
            PaintBrowse();
        }

        void PaintBrowse()
        {
            BrowseCanvas.Children.Clear();
            browseVisuals.Clear();
            BrowsePath.Text = string.IsNullOrEmpty(browsePath) ? "drives" : browsePath;
            BrowseCount.Text = browseSelected.Count + (browseSelected.Count == 1 ? " folder selected" : " folders selected");
            double y = 0;
            for (int i = 0; i < browseItems.Count; i++)
            {
                var item = browseItems[i];
                bool on = i == browseFocus;
                bool ticked = item.Folder != null && browseSelected.ContainsKey(item.Path);
                var row = new Border
                {
                    Width = 1040,
                    Height = 64,
                    Background = Brush(on ? (byte)93 : (byte)70, on ? (byte)194 : (byte)70, on ? (byte)30 : (byte)70),
                    BorderBrush = Brush(93, 194, 30),
                    BorderThickness = new Thickness(on ? 4 : 0)
                };
                var text = new TextBlock
                {
                    Text = (ticked ? "[x]  " : "[ ]  ") + item.Name,
                    Foreground = Brush(255, 255, 255),
                    FontSize = 20,
                    Margin = new Thickness(16, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                row.Child = text;
                Canvas.SetLeft(row, 0);
                Canvas.SetTop(row, y);
                BrowseCanvas.Children.Add(row);
                browseVisuals.Add(row);
                y += 72;
            }
            BrowseCanvas.Height = Math.Max(600, y + 12);
            if (browseFocus >= 0 && browseFocus < browseVisuals.Count)
            {
                double top = browseFocus * 72;
                BrowseScroll.ChangeView(null, Math.Max(0, top - 40), null, true);
            }
        }

        void MoveBrowse(int delta)
        {
            if (browseItems.Count == 0) return;
            browseFocus = Math.Max(0, Math.Min(browseItems.Count - 1, browseFocus + delta));
            PaintBrowse();
        }

        void ToggleBrowseSelect()
        {
            if (browseFocus < 0 || browseFocus >= browseItems.Count) return;
            var item = browseItems[browseFocus];
            if (item.Folder == null || string.IsNullOrEmpty(item.Path))
            {
                StatusLine.Text = "That row is only a notice.";
                return;
            }
            if (browseSelected.ContainsKey(item.Path)) browseSelected.Remove(item.Path);
            else browseSelected[item.Path] = item;
            PaintBrowse();
        }

        async Task BrowseActivateAsync()
        {
            try
            {
                if (browseFocus < 0 || browseFocus >= browseItems.Count) return;
                var item = browseItems[browseFocus];
                if (item.Folder == null) return;
                var children = await Library.ListChildrenAsync(item.Folder);
                browseStack.Push(browseFolder);
                browseFolder = item;
                browsePath = item.Path;
                browseItems.Clear();
                browseItems.AddRange(children);
                browseFocus = 0;
                PaintBrowse();
            }
            catch (Exception ex)
            {
                ShowDetail("folder browser", "Could not open that folder: " + ex.Message, null);
            }
        }

        async Task BrowseBackAsync()
        {
            try
            {
                if (browseFolder == null)
                {
                    CloseBrowser();
                    return;
                }
                var parent = browseStack.Count > 0 ? browseStack.Pop() : null;
                browseFolder = parent;
                if (parent == null)
                {
                    browsePath = "drives";
                    await LoadBrowseRootsAsync();
                    return;
                }
                browsePath = parent.Path;
                browseItems.Clear();
                browseItems.AddRange(await Library.ListChildrenAsync(parent.Folder));
                browseFocus = 0;
                PaintBrowse();
            }
            catch (Exception ex)
            {
                ShowDetail("folder browser", ex.Message, null);
            }
        }

        async Task AddBrowseSelectionAsync()
        {
            try
            {
                if (browseSelected.Count == 0)
                {
                    ShowDetail("folder browser", "Tick at least one folder with X or Y, then press Start.", null);
                    return;
                }
                string err;
                if (browseTheme)
                {
                    var chosen = browseSelected.Values.FirstOrDefault();
                    CloseBrowser();
                    var themeError = chosen == null ? "Pick a theme folder." : await ThemeLibrary.ImportAsync(chosen.Path);
                    tab = 4;
                    settingsSection = "themes";
                    RebuildTiles();
                    if (themeError != null) ShowDetail("theme", themeError, null);
                    else StatusLine.Text = "theme applied";
                    return;
                }
                if (browseMedia)
                {
                    err = await MediaLibrary.SaveMediaFoldersAsync(browseSelected.Values);
                    CloseBrowser();
                    await RefreshMediaAsync();
                    OpenMyMedia();
                    if (err != null) ShowDetail("media folders", err, null);
                    return;
                }
                err = await Library.SaveSelectedFoldersAsync(browseSelected.Values);
                CloseBrowser();
                if (err != null) ShowDetail("add folders", err, null);
                await RefreshAsync();
                if (err == null) ShowDetail("scan finished", ScanSummary(), null);
            }
            catch (Exception ex)
            {
                ShowDetail("add folders", ex.Message, null);
            }
        }

        void CloseBrowser()
        {
            browseOpen = false;
            BrowseRoot.Visibility = Visibility.Collapsed;
            if (browseTheme)
            {
                browseTheme = false;
                tab = 4;
                settingsSection = "themes";
                HomeRoot.Visibility = Visibility.Visible;
                RebuildTiles();
            }
            else if (browseMedia)
            {
                browseMedia = false;
                OpenMyMedia();
            }
            else HomeRoot.Visibility = Visibility.Visible;
        }

        string ScanSummary()
        {
            var lines = new List<string> { games.Count + " games" };
            foreach (var group in games.GroupBy(g => g.SystemName).OrderBy(g => g.Key))
                lines.Add(group.Key + ": " + group.Count());
            return string.Join("\n", lines);
        }

        async Task PickBackgroundAsync()
        {
            modalOpen = true;
            try
            {
                var picker = new Windows.Storage.Pickers.FileOpenPicker
                {
                    SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.ComputerFolder,
                    ViewMode = Windows.Storage.Pickers.PickerViewMode.Thumbnail
                };
                picker.FileTypeFilter.Add(".png");
                picker.FileTypeFilter.Add(".jpg");
                picker.FileTypeFilter.Add(".jpeg");
                Windows.Storage.StorageFile file = null;
                try { file = await picker.PickSingleFileAsync(); }
                catch { file = null; }
                if (file == null)
                {
                    var local = await Windows.Storage.ApplicationData.Current.LocalFolder.TryGetItemAsync("background.png") as Windows.Storage.StorageFile;
                    if (local == null)
                    {
                        StatusLine.Text = "Put background.png in LocalState, then choose custom image again.";
                        return;
                    }
                    Theme.Set("background", "custom");
                    StatusLine.Text = "custom background saved";
                    RebuildTiles();
                    return;
                }
                await file.CopyAsync(Windows.Storage.ApplicationData.Current.LocalFolder, "background.png", Windows.Storage.NameCollisionOption.ReplaceExisting);
                Theme.Set("background", "custom");
                StatusLine.Text = "custom background saved";
                RebuildTiles();
            }
            catch (Exception ex)
            {
                ShowDetail("background", ex.Message, null);
            }
            finally { modalOpen = false; }
        }

        static string DetailsText(Game g)
        {
            return g.SystemName + "\n" + g.Path +
                   (string.IsNullOrEmpty(g.Year) ? "" : "\n" + g.Year) +
                   (string.IsNullOrEmpty(g.Genre) ? "" : "\n" + g.Genre) +
                   (string.IsNullOrEmpty(g.Description) ? "" : "\n\n" + g.Description);
        }

        void OnTick(object sender, object e)
        {
            try { TickCore(); }
            catch (Exception ex) { StatusLine.Text = ex.Message; }
        }

        void TickCore()
        {
            SmokeTick();
            AnimateMyGames();
            PlayerTick();
            PaintMiniBar();
            AnimatePivot();
            PollPad();
            if (BootRoot.Visibility == Visibility.Visible)
            {
                bootT += 0.016f;
                double cx = ActualWidth > 0 ? ActualWidth / 2 : 640;
                double cy = ActualHeight > 0 ? ActualHeight / 2 : 360;
                float pulse = 0.5f + 0.5f * (float)Math.Sin(bootT * 3.0f);
                bootGlow.Width = 200 + 40 * pulse;
                bootGlow.Height = 200 + 40 * pulse;
                Canvas.SetLeft(bootGlow, cx - bootGlow.Width / 2);
                Canvas.SetTop(bootGlow, cy - bootGlow.Height / 2);
                for (int i = 0; i < sparks.Count; i++)
                {
                    float a = bootT * 1.6f + i * 0.63f;
                    float rad = 150f - Math.Min(bootT, 2.2f) * 40f;
                    Canvas.SetLeft(sparks[i], cx + Math.Cos(a) * rad - 5);
                    Canvas.SetTop(sparks[i], cy + Math.Sin(a * 1.15f) * rad * 0.72f - 5);
                }
                if (bootT > 1.15f)
                {
                    float reveal = Math.Min(1f, (bootT - 1.15f) / 0.7f);
                    BootBrand.Opacity = reveal;
                    var slide = BootBrand.RenderTransform as TranslateTransform;
                    if (slide != null) slide.Y = 18 * (1f - reveal);
                    bootGlow.Opacity = 1f - reveal * 0.55f;
                }
                if (bootT > 2.5f)
                {
                    float fade = Math.Min(1f, (bootT - 2.5f) / 1.1f);
                    HomeRoot.Opacity = fade;
                    BootRoot.Opacity = 1f - fade;
                }
                if (bootSkip || bootT > 3.7f) FinishBoot();
            }
        }

        void PollPad()
        {
            var edge = new Pad();
            var pads = Gamepad.Gamepads;
            if (!smokeOn && pads.Count > 0)
            {
                var r = pads[0].GetCurrentReading();
                var buttons = r.Buttons;
                edge.A = buttons.HasFlag(GamepadButtons.A);
                edge.B = buttons.HasFlag(GamepadButtons.B);
                edge.X = buttons.HasFlag(GamepadButtons.X);
                edge.Y = buttons.HasFlag(GamepadButtons.Y);
                edge.Start = buttons.HasFlag(GamepadButtons.Menu);
                edge.LB = buttons.HasFlag(GamepadButtons.LeftShoulder);
                edge.RB = buttons.HasFlag(GamepadButtons.RightShoulder);
                edge.Left = buttons.HasFlag(GamepadButtons.DPadLeft) || r.LeftThumbstickX < -0.6;
                edge.Right = buttons.HasFlag(GamepadButtons.DPadRight) || r.LeftThumbstickX > 0.6;
                edge.Up = buttons.HasFlag(GamepadButtons.DPadUp) || r.LeftThumbstickY > 0.6;
                edge.Down = buttons.HasFlag(GamepadButtons.DPadDown) || r.LeftThumbstickY < -0.6;
            }
            if (!smokeOn)
            {
                edge.A |= keyA; edge.B |= keyB; edge.X |= keyX; edge.Y |= keyY; edge.Start |= keyStart;
                edge.Left |= keyLeft; edge.Right |= keyRight; edge.Up |= keyUp; edge.Down |= keyDown;
                edge.LB |= keyLB; edge.RB |= keyRB;
            }
            MergeSmoke(ref edge);
            keyA = keyB = keyX = keyY = keyStart = keyLeft = keyRight = keyUp = keyDown = keyLB = keyRB = false;

            bool a = Press(edge.A, ref prev.A);
            bool b = Press(edge.B, ref prev.B);
            bool x = Press(edge.X, ref prev.X);
            bool y = Press(edge.Y, ref prev.Y);
            bool start = Press(edge.Start, ref prev.Start);
            bool lb = Press(edge.LB, ref prev.LB);
            bool rb = Press(edge.RB, ref prev.RB);
            bool left = Repeat(edge.Left, ref holdLeft);
            bool right = Repeat(edge.Right, ref holdRight);
            bool up = Repeat(edge.Up, ref holdUp);
            bool down = Repeat(edge.Down, ref holdDown);
            bool leftTap = Press(edge.Left, ref prev.Left);
            bool rightTap = Press(edge.Right, ref prev.Right);
            bool upTap = Press(edge.Up, ref prev.Up);
            bool downTap = Press(edge.Down, ref prev.Down);

            if (BootRoot.Visibility == Visibility.Visible)
            {
                if (a || start) bootSkip = true;
                return;
            }
            if (b)
            {
                smokeBSeen++;
                if (nowPlayingOpen) CloseNowPlaying();
                else if (playerOpen) HandlePlayerInput(false, true, false, false, false, false, false, false, false, false);
                else HandleBackRequest();
                return;
            }
            if (modalOpen) return;
            if (browseOpen)
            {
                if (up) MoveBrowse(-1);
                if (down) MoveBrowse(1);
                if (a) _ = BrowseActivateAsync();
                if (x || y) ToggleBrowseSelect();
                if (start) _ = AddBrowseSelectionAsync();
                return;
            }
            if (scanOpen) return;
            if (scrapeOpen) return;
            if (detailOpen)
            {
                if (a && detailGame != null) _ = LaunchGameAsync(detailGame);
                if (y) _ = PinOrMenuAsync();
                return;
            }
            if (nowPlayingOpen)
            {
                HandleNowPlayingInput(a, x, y, lb, rb, leftTap, rightTap);
                return;
            }
            if (playerOpen)
            {
                HandlePlayerInput(a, b, lb, rb, leftTap, rightTap, upTap, downTap, edge.Left, edge.Right);
                return;
            }
            if (start && musicBackground)
            {
                OpenNowPlaying();
                return;
            }
            if (lb || rb)
            {
                headerFocus = false;
                ChangeTab(lb ? -1 : 1);
                return;
            }
            if (headerFocus)
            {
                if (left) ChangeTab(-1);
                if (right) ChangeTab(1);
                if (down) { headerFocus = false; PaintTabs(); }
                return;
            }
            if (myGamesOpen)
            {
                if (up && myCategoryIndex == 0) { headerFocus = true; PaintTabs(); return; }
                HandleMyGamesInput(a, x, y, false, false, left, right, up, down);
                return;
            }
            if (mediaOpen)
            {
                if (up && mediaCategoryIndex == 0) { headerFocus = true; PaintTabs(); return; }
                HandleMediaInput(a, x, y, false, false, left, right, up, down);
                return;
            }
            if (up && AtTopOfTab())
            {
                headerFocus = true;
                PaintTabs();
                return;
            }
            if (left) MoveFocus(-1, 0);
            if (right) MoveFocus(1, 0);
            if (up) MoveFocus(0, -1);
            if (down) MoveFocus(0, 1);
            if (a) _ = ActivateAsync();
            if (y) _ = PinOrMenuAsync();
        }

        public void ShowCrash(string text)
        {
            try { ShowDetail("Neo360 error", text, null); }
            catch { StatusLine.Text = "error logged to crash.log"; }
        }

        public void HandleBackRequest()
        {
            try { HandleBackCore(); }
            catch (Exception ex) { ShowCrash(ex.ToString()); }
        }

        void HandleBackCore()
        {
            if (DateTime.UtcNow < ignoreBackUntil) return;
            if ((DateTime.UtcNow - lastBack).TotalMilliseconds < 350) return;
            lastBack = DateTime.UtcNow;

            if (openDialog != null)
            {
                try { openDialog.Hide(); } catch { }
                return;
            }
            if (modalOpen) return;
            if (browseOpen)
            {
                _ = BrowseBackAsync();
                return;
            }
            if (scanOpen)
            {
                scanCancel?.Cancel();
                return;
            }
            if (scrapeOpen)
            {
                scrapeCancel?.Cancel();
                return;
            }
            if (detailOpen)
            {
                HideDetail();
                if (browseOpen)
                {
                    BrowseRoot.Visibility = Visibility.Visible;
                    HomeRoot.Visibility = Visibility.Collapsed;
                }
                return;
            }
            if (nowPlayingOpen)
            {
                CloseNowPlaying();
                return;
            }
            if (playerOpen)
            {
                HandlePlayerInput(false, true, false, false, false, false, false, false, false, false);
                return;
            }
            if (myGamesOpen)
            {
                CloseMyGames();
                return;
            }
            if (mediaOpen)
            {
                CloseMyMedia();
                return;
            }
            if (BootRoot.Visibility == Visibility.Visible) return;
            if (tab == 4 && !string.IsNullOrEmpty(settingsSection))
            {
                settingsSection = "";
                focus = 0;
                RebuildTiles();
                return;
            }
            if (tab != 0)
            {
                tab = 0;
                focus = 0;
                RebuildTiles();
            }
        }

        async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dlg)
        {
            openDialog = dlg;
            modalOpen = true;
            try { return await dlg.ShowAsync(); }
            finally
            {
                modalOpen = false;
                openDialog = null;
            }
        }

        async Task ConfirmExitAsync()
        {
            var dlg = new ContentDialog
            {
                Title = "Exit Neo360",
                Content = "Close the frontend?",
                PrimaryButtonText = "Exit",
                CloseButtonText = "Cancel"
            };
            if (await ShowDialogAsync(dlg) == ContentDialogResult.Primary)
                Application.Current.Exit();
        }

        static bool Press(bool now, ref bool prev)
        {
            bool p = now && !prev;
            prev = now;
            return p;
        }

        static bool Repeat(bool held, ref int counter)
        {
            if (!held) { counter = 0; return false; }
            counter++;
            return counter == 1 || (counter > 18 && counter % 6 == 0);
        }

        void OnKeyDown(CoreWindow sender, KeyEventArgs e)
        {
            if (e.VirtualKey == VirtualKey.GamepadB || e.VirtualKey == VirtualKey.Escape)
            {
                e.Handled = true;
                if (!modalOpen) keyB = true;
                else if (openDialog != null) HandleBackRequest();
                return;
            }
            if (modalOpen) return;
            switch (e.VirtualKey)
            {
                case VirtualKey.Left: keyLeft = true; break;
                case VirtualKey.Right: keyRight = true; break;
                case VirtualKey.Up: keyUp = true; break;
                case VirtualKey.Down: keyDown = true; break;
                case VirtualKey.Enter:
                case VirtualKey.GamepadA: keyA = true; break;
                case VirtualKey.GamepadX:
                case VirtualKey.X: keyX = true; break;
                case VirtualKey.GamepadY: keyY = true; break;
                case VirtualKey.GamepadMenu: keyStart = true; break;
                case VirtualKey.Q: keyLB = true; break;
                case VirtualKey.E: keyRB = true; break;
            }
        }

        static SolidColorBrush Brush(byte r, byte g, byte b, byte a = 255) =>
            new SolidColorBrush(Color.FromArgb(a, r, g, b));

        sealed class Tile
        {
            public string Kind, Title, Action;
            public Game Game;
            public double X, Y, W, H;
            public Border Visual;
            public Border Glow;
        }

        struct Pad
        {
            public bool A, B, X, Y, Start, LB, RB, Left, Right, Up, Down;
        }
    }
}

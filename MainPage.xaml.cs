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
        readonly string[] tabs = { "home", "games", "apps", "settings" };

        int tab;
        int focus;
        int systemFilter;
        bool bootEnabled = true;
        bool bootSkip;
        bool detailOpen;
        bool scrapeOpen;
        bool scanOpen;
        bool browseOpen;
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
        }

        async void OnLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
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

        public async void OnReturnedFromEmulator()
        {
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
                var tb = new TextBlock { Text = name, FontSize = 28, Foreground = Brush(130, 130, 130) };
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
                tabLabels[i].Foreground = on ? Brush(16, 124, 16) : Brush(130, 130, 130);
                tabLabels[i].FontWeight = on ? Windows.UI.Text.FontWeights.SemiBold : Windows.UI.Text.FontWeights.Normal;
                tabFrames[i].BorderBrush = on ? Brush(93, 194, 30) : Brush(0, 0, 0, 0);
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

            if (tab == 0) BuildHome();
            else if (tab == 1) BuildGames();
            else if (tab == 2) BuildApps();
            else BuildSettings();

            AddRail("folder", "folder", 0);
            AddRail("scrape", "scrape", 1);
            AddRail("about", "about", 2);

            if (focus >= tiles.Count) focus = 0;
            double bottom = 720;
            foreach (var t in tiles)
                if (t.Kind != "rail") bottom = Math.Max(bottom, t.Y + t.H + 24);
            TileCanvas.Height = bottom;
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
            AddAction("Recent", "recent", 322, 0, 150, 150, true);
            AddAction("My Pins", "pins", 322, 156, 150, 150, true);
            int i = 0;
            foreach (var g in pinned.Take(4))
            {
                AddGameTile(g, 478 + (i % 2) * 156, (i / 2) * 156, 150, 150, g.Title);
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
            var systems = Library.Systems.Where(s => games.Any(g => g.SystemId == s.Id)).ToList();
            AddAction(systemFilter < 0 || systems.Count == 0 ? "all systems" : systems[Math.Min(systemFilter, systems.Count - 1)].Name, "filter", 0, 0, 150, 150, true);
            var shown = FilteredGames(systems);
            double x = 156, y = 0;
            int col = 1;
            foreach (var g in shown)
            {
                AddGameTile(g, x, y, 150, 150, g.Title);
                x += 156;
                if (++col >= 5) { col = 0; x = 0; y += 156; }
            }
            if (shown.Count == 0) AddAction("empty library", "folder", 156, 0, 316, 150, false);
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

        void BuildSettings()
        {
            AddAction("add folders", "folder", 0, 0, 316, 150, true);
            AddAction("rescan all", "rescan", 322, 0, 316, 150, true);
            AddAction("scrape box art", "scrape", 0, 156, 316, 150, true);
            AddAction(Store.GetBool("boot", true) ? "boot: on" : "boot: off", "toggle-boot", 322, 156, 150, 150, true);
            AddAction(Store.GetBool("sounds", true) ? "sounds: on" : "sounds: off", "toggle-sound", 478, 156, 160, 150, true);
            AddAction(Store.GetBool("artBesideGames", false) ? "art: next to games" : "art: local cache", "toggle-art", 0, 312, 316, 150, false);
            AddAction(Store.GetBool("useScreenScraper", false) ? "screenscraper: on" : "screenscraper: off", "toggle-ss", 322, 312, 150, 150, false);
            AddAction("ss account", "ss-account", 478, 312, 160, 150, false);
            AddAction(Store.GetBool("bootSound", true) ? "boot sound: on" : "boot sound: off", "toggle-boot-sound", 0, 468, 150, 84, true);
            AddAction(Sound.HasCustomBoot() ? "custom boot sound" : "pick boot sound", "pick-boot-sound", 156, 468, 150, 84, true);
            AddAction("reset boot sound", "reset-boot-sound", 312, 468, 150, 84, false);
            AddAction("volume " + (int)Math.Round(Sound.Volume * 100), "volume", 468, 468, 150, 84, false);
            int i = 0;
            foreach (var sys in Library.Systems)
            {
                AddAction(sys.Name + " · " + Emulators.Mode(sys.Id), "sys:" + sys.Id, (i % 4) * 156, 558 + (i / 4) * 90, 150, 84, false);
                i++;
            }
            double folderY = 558 + ((Library.Systems.Length + 3) / 4) * 90 + 12;
            AddAction("system picker", "picker", 0, folderY, 316, 84, false);
            folderY += 96;
            for (int f = 0; f < folders.Count; f++)
            {
                var label = folders[f].Value;
                if (label.Length > 24) label = label.Substring(label.Length - 24);
                double y = folderY + f * 90;
                AddAction("rescan " + label, "rescan:" + f, 0, y, 470, 84, false);
                AddAction("remove", "rm:" + f, 476, y, 150, 84, false);
            }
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
            MakeTile(t, green ? Brush(63, 174, 42) : Brush(70, 70, 70));
            tiles.Add(t);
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
            var border = new Border { Width = t.W, Height = t.H, Background = bg ?? Brush(40, 40, 40) };
            var grid = new Grid();
            grid.Children.Add(new TextBlock
            {
                Text = t.Title,
                Foreground = Brush(255, 255, 255),
                FontSize = t.H > 200 ? 22 : 15,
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
            var border = new Border { Width = t.W, Height = t.H, Background = Brush(63, 174, 42) };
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
            double cx = cur.X + cur.W / 2 + (cur.Kind == "rail" ? 900 : 0);
            double cy = cur.Y + cur.H / 2;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (i == focus) continue;
                var t = tiles[i];
                double tx = t.X + t.W / 2 + (t.Kind == "rail" ? 900 : 0);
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
            if (t.Y < top) TileScroll.ChangeView(null, Math.Max(0, t.Y - 8), null, true);
            else if (t.Y + t.H > top + view) TileScroll.ChangeView(null, t.Y + t.H - view + 8, null, true);
        }

        void ChangeTab(int delta)
        {
            tab = (tab + delta + tabs.Length) % tabs.Length;
            focus = 0;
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
            if (tile.Action == "launch" && tile.Game != null) { await LaunchGameAsync(tile.Game); return; }
            if (tile.Action == "folder")
            {
                await OpenBrowserAsync();
                return;
            }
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
            if (tile.Action == "recent" || tile.Action == "pins")
            {
                tab = 1;
                RebuildTiles();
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
            detailOpen = true;
        }

        void HideDetail()
        {
            DetailRoot.Visibility = Visibility.Collapsed;
            HomeRoot.Visibility = Visibility.Visible;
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
            modalOpen = true;
            ContentDialogResult result;
            try { result = await dlg.ShowAsync(); }
            finally { modalOpen = false; }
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
            modalOpen = true;
            ContentDialogResult result;
            try { result = await dlg.ShowAsync(); }
            finally { modalOpen = false; }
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
            modalOpen = true;
            ContentDialogResult result;
            try { result = await dlg.ShowAsync(); }
            finally { modalOpen = false; }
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
                var err = await Library.SaveSelectedFoldersAsync(browseSelected.Values);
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
            HomeRoot.Visibility = Visibility.Visible;
        }

        string ScanSummary()
        {
            var lines = new List<string> { games.Count + " games" };
            foreach (var group in games.GroupBy(g => g.SystemName).OrderBy(g => g.Key))
                lines.Add(group.Key + ": " + group.Count());
            return string.Join("\n", lines);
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
            if (pads.Count > 0)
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
            edge.A |= keyA; edge.B |= keyB; edge.X |= keyX; edge.Y |= keyY; edge.Start |= keyStart;
            edge.Left |= keyLeft; edge.Right |= keyRight; edge.Up |= keyUp; edge.Down |= keyDown;
            edge.LB |= keyLB; edge.RB |= keyRB;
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

            if (BootRoot.Visibility == Visibility.Visible)
            {
                if (a || start) bootSkip = true;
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
                if (b) _ = BrowseBackAsync();
                return;
            }
            if (scanOpen)
            {
                if (b) scanCancel?.Cancel();
                return;
            }
            if (scrapeOpen)
            {
                if (b) scrapeCancel?.Cancel();
                return;
            }
            if (detailOpen)
            {
                if (b)
                {
                    HideDetail();
                    if (browseOpen)
                    {
                        BrowseRoot.Visibility = Visibility.Visible;
                        HomeRoot.Visibility = Visibility.Collapsed;
                    }
                }
                if (a && detailGame != null) _ = LaunchGameAsync(detailGame);
                if (y) _ = PinOrMenuAsync();
                return;
            }
            if (lb) ChangeTab(-1);
            if (rb) ChangeTab(1);
            if (left) MoveFocus(-1, 0);
            if (right) MoveFocus(1, 0);
            if (up) MoveFocus(0, -1);
            if (down) MoveFocus(0, 1);
            if (a) _ = ActivateAsync();
            if (y) _ = PinOrMenuAsync();
            if (b && tab != 0) { tab = 0; RebuildTiles(); }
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
            if (modalOpen) return;
            switch (e.VirtualKey)
            {
                case VirtualKey.Left: keyLeft = true; break;
                case VirtualKey.Right: keyRight = true; break;
                case VirtualKey.Up: keyUp = true; break;
                case VirtualKey.Down: keyDown = true; break;
                case VirtualKey.Enter:
                case VirtualKey.GamepadA: keyA = true; break;
                case VirtualKey.Escape:
                case VirtualKey.GamepadB: keyB = true; break;
                case VirtualKey.GamepadX: keyX = true; break;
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

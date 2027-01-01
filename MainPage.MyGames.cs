using System;
using System.Collections.Generic;
using System.Linq;
using Lumen.Models;
using Lumen.Services;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Shapes;

namespace Lumen
{
    public sealed partial class MainPage
    {
        readonly List<string> myCategories = new List<string>();
        readonly List<Game> myCovers = new List<Game>();
        int myCategoryIndex;
        int myCoverIndex;
        double myCoverShown;
        readonly List<FrameworkElement> myCoverVisuals = new List<FrameworkElement>();

        void OpenMyGames()
        {
            myGamesOpen = true;
            HomeRoot.Visibility = Visibility.Collapsed;
            BrowseRoot.Visibility = Visibility.Collapsed;
            MyGamesRoot.Visibility = Visibility.Visible;
            BuildMyCategories();
            if (!string.IsNullOrEmpty(myCategoryId))
            {
                int found = myCategories.IndexOf(myCategoryId);
                if (found >= 0) myCategoryIndex = found;
            }
            myCategoryIndex = Catalog.MoveIndex(myCategoryIndex, 0, myCategories.Count);
            myCoverIndex = 0;
            myCoverShown = 0;
            PaintMyGames();
        }

        void CloseMyGames()
        {
            myGamesOpen = false;
            MyGamesRoot.Visibility = Visibility.Collapsed;
            tab = 0;
            focus = 0;
            HomeRoot.Visibility = Visibility.Visible;
            RebuildTiles();
        }

        void BuildMyCategories()
        {
            myCategories.Clear();
            myCategories.AddRange(Catalog.MyGamesCategoryIds(games.Select(g => g.SystemId)));
        }

        List<Game> GamesForCategory(string id)
        {
            if (id == "recent") return RecentGames();
            if (id == "pinned") return games.Where(g => g.Pinned).ToList();
            if (id != null && id.StartsWith("sys:"))
            {
                var sys = id.Substring(4);
                return games.Where(g => g.SystemId == sys).ToList();
            }
            if (id != null && id.StartsWith("emu:"))
            {
                var mode = id.Substring(4);
                return games.Where(g => Emulators.Mode(g.SystemId) == mode).ToList();
            }
            return games.ToList();
        }

        string CategoryLabel(string id)
        {
            if (id == "all") return "All Games";
            if (id == "recent") return "Recently Played";
            if (id == "pinned") return "Pinned";
            if (id != null && id.StartsWith("sys:"))
            {
                var sys = Library.FindSystem(id.Substring(4));
                return sys == null ? id : sys.Name;
            }
            if (id != null && id.StartsWith("emu:")) return Catalog.EmulatorLabel(id.Substring(4));
            return id ?? "";
        }

        void HandleMyGamesInput(bool a, bool x, bool y, bool lb, bool rb, bool left, bool right, bool up, bool down)
        {
            if (up || lb) MoveMyCategory(-1);
            if (down || rb) MoveMyCategory(1);
            if (left) MoveMyCover(-1);
            if (right) MoveMyCover(1);
            if (a) _ = ActivateMyGamesAsync();
            if (y) PinMyCover();
            if (x) _ = RescrapeMyCoverAsync();
        }

        void MoveMyCategory(int delta)
        {
            int next = Catalog.MoveIndex(myCategoryIndex, delta, myCategories.Count);
            if (next == myCategoryIndex) return;
            myCategoryIndex = next;
            myCategoryId = myCategories[myCategoryIndex];
            myCoverIndex = 0;
            myCoverShown = 0;
            PaintMyGames();
            _ = Sound.PlayAsync(false);
        }

        void MoveMyCover(int delta)
        {
            if (myCovers.Count == 0) return;
            int next = Catalog.MoveIndex(myCoverIndex, delta, myCovers.Count);
            if (next == myCoverIndex) return;
            myCoverIndex = next;
            PaintMyGamesCarousel();
            PaintMyGamesStatus();
            _ = Sound.PlayAsync(false);
        }

        async System.Threading.Tasks.Task ActivateMyGamesAsync()
        {
            if (myCategories.Count == 0) return;
            var id = myCategories[myCategoryIndex];
            if (myCovers.Count == 0 && id.StartsWith("emu:"))
            {
                var emu = id.Substring(4);
                var err = await Launch.LaunchAppAsync(new AppShortcut { Name = Catalog.EmulatorLabel(emu), Protocol = emu + ":" });
                if (err != null) ShowDetail("open emulator", err + "\nNo games in this library use " + Catalog.EmulatorLabel(emu) + ".", null);
                return;
            }
            if (myCoverIndex < 0 || myCoverIndex >= myCovers.Count) return;
            await LaunchGameAsync(myCovers[myCoverIndex]);
        }

        void PinMyCover()
        {
            if (myCoverIndex < 0 || myCoverIndex >= myCovers.Count) return;
            var g = myCovers[myCoverIndex];
            Store.TogglePin(g.Id);
            g.Pinned = Store.IsPinned(g.Id);
            StatusLine.Text = g.Pinned ? "pinned " + g.Title : "unpinned " + g.Title;
            PaintMyGamesStatus();
        }

        async System.Threading.Tasks.Task RescrapeMyCoverAsync()
        {
            if (myCoverIndex < 0 || myCoverIndex >= myCovers.Count) return;
            var g = myCovers[myCoverIndex];
            await Scraper.ScrapeOneAsync(g, null, System.Threading.CancellationToken.None);
            await Art.LoadAsync(g);
            PaintMyGames();
        }

        void PaintMyGames()
        {
            if (!myGamesOpen) return;
            if (myCategories.Count == 0) BuildMyCategories();
            myCategoryIndex = Catalog.MoveIndex(myCategoryIndex, 0, Math.Max(1, myCategories.Count));
            var id = myCategories.Count == 0 ? "all" : myCategories[myCategoryIndex];
            myCategoryId = id;
            myCovers.Clear();
            myCovers.AddRange(GamesForCategory(id));
            myCoverIndex = Catalog.MoveIndex(myCoverIndex, 0, Math.Max(1, myCovers.Count));
            if (myCovers.Count == 0) myCoverIndex = 0;

            LayoutMyGamesChrome();
            PaintMyGamesBackground();
            PaintMyGamesList();
            PaintMyGamesCarousel();
            MyGamesTitle.Text = CategoryLabel(id);
            MyGamesSubtitle.Text = myCovers.Count == 1 ? "1 game" : myCovers.Count + " games";
            PaintMyGamesStatus();
        }

        void LayoutMyGamesChrome()
        {
            double w = ActualWidth > 0 ? ActualWidth : 1280;
            double h = ActualHeight > 0 ? ActualHeight : 720;
            double mx = Math.Max(36, w * 0.05);
            double my = Math.Max(28, h * 0.05);
            MyGamesList.Margin = new Thickness(mx, my + 24, 0, my + 70);
            MyGamesList.Width = Math.Max(220, w * 0.30);
            MyGamesHeading.Margin = new Thickness(0, my, mx, 0);
            MyGamesCarousel.Margin = new Thickness(mx + MyGamesList.Width + 12, my + 90, mx, my + 80);
            MyGamesStatus.Margin = new Thickness(mx, 0, mx, my + 36);
        }

        void PaintMyGamesBackground()
        {
            MyGamesBg.Children.Clear();
            double w = ActualWidth > 0 ? ActualWidth : 1280;
            double h = ActualHeight > 0 ? ActualHeight : 720;
            MyGamesBg.Width = w;
            MyGamesBg.Height = h;
            Catalog.AccentRgb(Theme.Name, out var ar, out var ag, out var ab);
            var wash = new Rectangle
            {
                Width = w,
                Height = h,
                Fill = new SolidColorBrush(Color.FromArgb(255, 214, 220, 214))
            };
            MyGamesBg.Children.Add(wash);
            var glow = new Ellipse
            {
                Width = w * 0.85,
                Height = h * 0.95,
                Fill = new SolidColorBrush(Color.FromArgb(90, ar, ag, ab))
            };
            Canvas.SetLeft(glow, w * 0.35);
            Canvas.SetTop(glow, h * 0.05);
            MyGamesBg.Children.Add(glow);
            double ringStep = Math.Min(w, h) / 10;
            for (int i = 1; i <= 7; i++)
            {
                var ring = new Ellipse
                {
                    Width = ringStep * i,
                    Height = ringStep * i,
                    Stroke = new SolidColorBrush(Color.FromArgb((byte)(50 - i * 4), ar, ag, ab)),
                    StrokeThickness = 2,
                    Fill = null
                };
                Canvas.SetLeft(ring, w * 0.58 - ring.Width / 2);
                Canvas.SetTop(ring, h * 0.48 - ring.Height / 2);
                MyGamesBg.Children.Add(ring);
            }
        }

        void PaintMyGamesList()
        {
            MyGamesList.Children.Clear();
            for (int i = 0; i < myCategories.Count; i++)
            {
                int dist = i - myCategoryIndex;
                if (dist < -4 || dist > 6) continue;
                bool on = dist == 0;
                double size = on ? 40 : Math.Max(16, 28 - Math.Abs(dist) * 3);
                byte fade = on ? (byte)255 : (byte)Math.Max(70, 190 - Math.Abs(dist) * 28);
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, on ? 8 : 2, 0, on ? 8 : 2), Opacity = fade / 255.0 };
                if (on)
                {
                    row.Children.Add(new Rectangle
                    {
                        Width = 12,
                        Height = 12,
                        Fill = new SolidColorBrush(Theme.Focus),
                        Margin = new Thickness(0, 0, 10, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
                else row.Children.Add(new Rectangle { Width = 12, Height = 12, Margin = new Thickness(0, 0, 10, 0) });

                var id = myCategories[i];
                if (id.StartsWith("sys:"))
                {
                    var glyph = DrawController(id.Substring(4), CategoryLabel(id), on ? 36 : 24);
                    glyph.Margin = new Thickness(0, 0, 8, 0);
                    row.Children.Add(glyph);
                }
                row.Children.Add(new TextBlock
                {
                    Text = CategoryLabel(id),
                    FontSize = size,
                    Foreground = new SolidColorBrush(on ? Color.FromArgb(255, 20, 20, 20) : Color.FromArgb(255, (byte)(40 + (255 - fade) / 3), (byte)(40 + (255 - fade) / 3), (byte)(40 + (255 - fade) / 3))),
                    FontWeight = on ? Windows.UI.Text.FontWeights.SemiBold : Windows.UI.Text.FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center
                });
                if (on)
                {
                    row.BorderBrush = null;
                    var frame = new Border
                    {
                        BorderBrush = new SolidColorBrush(Theme.Focus),
                        BorderThickness = new Thickness(3),
                        Padding = new Thickness(6, 2, 10, 2),
                        Child = row
                    };
                    MyGamesList.Children.Add(frame);
                }
                else MyGamesList.Children.Add(row);
            }
        }

        void PaintMyGamesCarousel()
        {
            MyGamesCarousel.Children.Clear();
            myCoverVisuals.Clear();
            if (myCovers.Count == 0)
            {
                var empty = new TextBlock
                {
                    Text = myCategoryId != null && myCategoryId.StartsWith("emu:") ? "No games for this emulator. A opens it." : "No games in this category.",
                    Foreground = new SolidColorBrush(Color.FromArgb(255, 30, 30, 30)),
                    FontSize = 22
                };
                Canvas.SetLeft(empty, 20);
                Canvas.SetTop(empty, 80);
                MyGamesCarousel.Children.Add(empty);
                return;
            }

            int start = Math.Max(0, myCoverIndex - 1);
            int end = Math.Min(myCovers.Count - 1, myCoverIndex + 6);
            for (int i = end; i >= start; i--)
            {
                var visual = MakeCover(myCovers[i], i == myCoverIndex);
                myCoverVisuals.Add(visual);
                MyGamesCarousel.Children.Add(visual);
            }
            LayoutMyCovers();
        }

        FrameworkElement MakeCover(Game g, bool focused)
        {
            double w = focused ? 250 : 170;
            double h = focused ? 340 : 230;
            var root = new Canvas { Width = w, Height = h + 70 };
            var card = new Border
            {
                Width = w,
                Height = h,
                Background = new SolidColorBrush(Color.FromArgb(255, 36, 36, 36)),
                BorderBrush = new SolidColorBrush(focused ? Theme.Focus : Color.FromArgb(255, 20, 20, 20)),
                BorderThickness = new Thickness(focused ? 4 : 1)
            };
            var grid = new Grid();
            if (g.Art != null)
                grid.Children.Add(new Image { Source = g.Art, Stretch = Stretch.UniformToFill });
            else
            {
                grid.Children.Add(DrawController(g.SystemId, ShortLabel(Library.FindSystem(g.SystemId) ?? new SystemInfo { Id = g.SystemId }), Math.Min(w, h) * 0.7));
                grid.Children.Add(new TextBlock
                {
                    Text = g.Title,
                    Foreground = new SolidColorBrush(Colors.White),
                    FontSize = 16,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(10),
                    VerticalAlignment = VerticalAlignment.Bottom
                });
            }
            var banner = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(220, 245, 245, 245)),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(8, 8, 0, 0),
                Padding = new Thickness(8, 2, 8, 2),
                Child = new TextBlock { Text = ShortLabel(Library.FindSystem(g.SystemId) ?? new SystemInfo { Id = g.SystemId, Name = g.SystemName }), Foreground = new SolidColorBrush(Color.FromArgb(255, 30, 30, 30)), FontSize = 12 }
            };
            grid.Children.Add(banner);
            card.Child = grid;
            root.Children.Add(card);

            var reflection = new Border
            {
                Width = w,
                Height = 56,
                Opacity = 0.28,
                Background = card.Background
            };
            reflection.RenderTransform = new ScaleTransform { ScaleY = -1 };
            reflection.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0);
            Canvas.SetTop(reflection, h + 4);
            root.Children.Add(reflection);

            root.Projection = new PlaneProjection { RotationY = focused ? 0 : -28 };
            root.Tag = g.Id;
            return root;
        }

        void LayoutMyCovers()
        {
            // Visuals were added from the far cover back to the focused cover.
            int n = myCoverVisuals.Count;
            for (int v = 0; v < n; v++)
            {
                var el = myCoverVisuals[v];
                int coverIndex = Math.Min(myCovers.Count - 1, myCoverIndex + 6) - v;
                double slot = coverIndex - myCoverShown;
                double x = 10 + Math.Max(0, slot) * 118;
                double y = 20 + Math.Max(0, slot) * 16;
                double scale = slot <= 0.05 ? 1 : Math.Max(0.62, 1 - slot * 0.08);
                el.RenderTransform = new ScaleTransform { ScaleX = scale, ScaleY = scale };
                Canvas.SetLeft(el, x);
                Canvas.SetTop(el, y);
                Canvas.SetZIndex(el, 40 - (int)Math.Round(Math.Abs(slot) * 4));
            }
        }

        void AnimateMyGames()
        {
            if (!myGamesOpen || myCovers.Count == 0) return;
            double delta = myCoverIndex - myCoverShown;
            if (Math.Abs(delta) < 0.01)
            {
                myCoverShown = myCoverIndex;
                return;
            }
            myCoverShown += delta * 0.22;
            LayoutMyCovers();
        }

        void PaintMyGamesStatus()
        {
            if (myCovers.Count == 0)
            {
                MyGamesStatus.Text = "0 of 0";
                return;
            }
            var g = myCovers[Math.Min(myCoverIndex, myCovers.Count - 1)];
            MyGamesStatus.Text = (myCoverIndex + 1) + " of " + myCovers.Count + "  |  " + g.Title + "  |  " + g.SystemName + (g.Pinned ? "  |  pinned" : "");
        }
    }
}

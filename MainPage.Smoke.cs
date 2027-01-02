using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using Lumen.Services;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media.Imaging;

namespace Lumen
{
    public sealed partial class MainPage
    {
        bool smokeOn;
        int smokeSeq;
        bool smokeA, smokeB, smokeX, smokeY, smokeStart, smokeLB, smokeRB, smokeLeft, smokeRight, smokeUp, smokeDown;
        bool smokeBusy;
        int smokeStateTick;
        int smokeBSeen;

        void StartSmokeIfRequested()
        {
            try
            {
                var flag = Path.Combine(ApplicationData.Current.LocalFolder.Path, "neo360-smoke.on");
                smokeOn = File.Exists(flag);
                if (!smokeOn) return;
                Store.SetBool("boot", true);
                Directory.CreateDirectory(Path.Combine(ApplicationData.Current.LocalFolder.Path, "smoke-shots"));
                WriteSmokeState(0, "started");
            }
            catch { smokeOn = false; }
        }

        void MergeSmoke(ref Pad edge)
        {
            if (!smokeOn) return;
            edge.A |= smokeA; edge.B |= smokeB; edge.X |= smokeX; edge.Y |= smokeY; edge.Start |= smokeStart;
            edge.LB |= smokeLB; edge.RB |= smokeRB;
            edge.Left |= smokeLeft; edge.Right |= smokeRight; edge.Up |= smokeUp; edge.Down |= smokeDown;
            smokeA = smokeB = smokeX = smokeY = smokeStart = smokeLB = smokeRB = false;
            smokeLeft = smokeRight = smokeUp = smokeDown = false;
        }

        void SmokeTick()
        {
            if (!smokeOn || smokeBusy) return;
            smokeStateTick++;
            if (smokeStateTick % 30 == 0)
            {
                try { WriteSmokeState(smokeSeq, "tick"); } catch { }
            }
            try
            {
                var cmdPath = Path.Combine(ApplicationData.Current.LocalFolder.Path, "neo360-smoke.cmd");
                if (!File.Exists(cmdPath)) return;
                string line;
                using (var stream = new FileStream(cmdPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream))
                    line = reader.ReadToEnd().Trim();
                if (string.IsNullOrEmpty(line)) return;
                var parts = line.Split('|');
                if (parts.Length < 2) return;
                int seq;
                if (!int.TryParse(parts[0], out seq) || seq <= smokeSeq) return;
                smokeSeq = seq;
                File.WriteAllText(cmdPath, "");
                var cmd = parts[1].ToUpperInvariant();
                var arg = parts.Length > 2 ? parts[2] : "";
                if (cmd == "SHOT")
                {
                    smokeBusy = true;
                    _ = CaptureSmokeAsync(seq, arg);
                    return;
                }
                ApplySmokeCommand(cmd);
                WriteSmokeState(seq, cmd);
            }
            catch (Exception ex)
            {
                try { WriteSmokeState(smokeSeq, "error " + ex.Message); } catch { }
            }
        }

        void ApplySmokeCommand(string cmd)
        {
            switch (cmd)
            {
                case "A": smokeA = true; break;
                case "B": smokeB = true; break;
                case "X": smokeX = true; break;
                case "Y": smokeY = true; break;
                case "START": smokeStart = true; break;
                case "LB": smokeLB = true; break;
                case "RB": smokeRB = true; break;
                case "LEFT": smokeLeft = true; break;
                case "RIGHT": smokeRight = true; break;
                case "UP": smokeUp = true; break;
                case "DOWN": smokeDown = true; break;
                case "PING": break;
            }
        }

        async System.Threading.Tasks.Task CaptureSmokeAsync(int seq, string name)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(name)) name = "shot-" + seq;
                foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
                var rtb = new RenderTargetBitmap();
                await rtb.RenderAsync(Root);
                var pixels = await rtb.GetPixelsAsync();
                var folder = await ApplicationData.Current.LocalFolder.CreateFolderAsync("smoke-shots", CreationCollisionOption.OpenIfExists);
                var file = await folder.CreateFileAsync(name + ".png", CreationCollisionOption.ReplaceExisting);
                using (var stream = await file.OpenAsync(FileAccessMode.ReadWrite))
                {
                    var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
                    encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)rtb.PixelWidth, (uint)rtb.PixelHeight, 96, 96, pixels.ToArray());
                    await encoder.FlushAsync();
                }
                WriteSmokeState(seq, "shot " + name);
            }
            catch (Exception ex)
            {
                WriteSmokeState(seq, "error " + ex.Message);
            }
            finally { smokeBusy = false; }
        }

        void WriteSmokeState(int seq, string last)
        {
            var title = "";
            if (focus >= 0 && focus < tiles.Count) title = tiles[focus].Title ?? "";
            var category = myGamesOpen && myCategories.Count > 0 ? CategoryLabel(myCategories[Math.Min(myCategoryIndex, myCategories.Count - 1)]) : "";
            var cover = myGamesOpen && myCovers.Count > 0 ? myCovers[Math.Min(myCoverIndex, myCovers.Count - 1)].Title : "";
            var names = string.Join(";", browseItems.Select(b => (b.Name ?? "").Replace(";", " ")));
            var sb = new StringBuilder();
            sb.Append("seq=").Append(seq).Append('\n');
            sb.Append("last=").Append(last).Append('\n');
            sb.Append("boot=").Append(BootRoot.Visibility == Visibility.Visible ? "1" : "0").Append('\n');
            sb.Append("scan=").Append(scanOpen ? "1" : "0").Append('\n');
            sb.Append("tab=").Append(tab).Append('\n');
            sb.Append("settings=").Append(settingsSection ?? "").Append('\n');
            sb.Append("browse=").Append(browseOpen ? "1" : "0").Append('\n');
            sb.Append("browsePath=").Append(browsePath ?? "").Append('\n');
            sb.Append("browseFocus=").Append(browseFocus).Append('\n');
            sb.Append("browseNames=").Append(names).Append('\n');
            sb.Append("selected=").Append(browseSelected.Count).Append('\n');
            sb.Append("detail=").Append(detailOpen ? "1" : "0").Append('\n');
            sb.Append("detailTitle=").Append(DetailTitle.Text ?? "").Append('\n');
            sb.Append("mygames=").Append(myGamesOpen ? "1" : "0").Append('\n');
            sb.Append("category=").Append(category).Append('\n');
            sb.Append("categoryIndex=").Append(myCategoryIndex).Append('\n');
            sb.Append("coverIndex=").Append(myCoverIndex).Append('\n');
            sb.Append("cover=").Append(cover).Append('\n');
            sb.Append("games=").Append(games.Count).Append('\n');
            sb.Append("focus=").Append(title).Append('\n');
            sb.Append("status=").Append(StatusLine.Text ?? "").Append('\n');
            sb.Append("media=").Append(MediaIsOpen ? "1" : "0").Append('\n');
            sb.Append("mediaCategory=").Append(MediaCategoryLabel).Append('\n');
            sb.Append("mediaCount=").Append(MediaCount).Append('\n');
            sb.Append("iptvCount=").Append(IptvCount).Append('\n');
            sb.Append("player=").Append(PlayerIsOpen ? "1" : "0").Append('\n');
            sb.Append("overlay=").Append(PlayerOverlayVisible ? "1" : "0").Append('\n');
            sb.Append("bSeen=").Append(smokeBSeen).Append('\n');
            sb.Append("playerB=").Append(lastPlayerB ?? "").Append('\n');
            sb.Append("overlayWhy=").Append(overlayWhy ?? "").Append('\n');
            sb.Append("paused=").Append(PlayerIsPaused ? "1" : "0").Append('\n');
            sb.Append("playerTitle=").Append(PlayerTitleText).Append('\n');
            sb.Append("playerError=").Append(playerError ?? "").Append('\n');
            sb.Append("theme=").Append(ThemeLibrary.Current?.Name ?? "").Append('\n');
            sb.Append("header=").Append(headerFocus ? "1" : "0").Append('\n');
            sb.Append("tabName=").Append(tabs[Math.Max(0, Math.Min(tab, tabs.Length - 1))]).Append('\n');
            sb.Append("nowPlaying=").Append(NowPlayingIsOpen ? "1" : "0").Append('\n');
            sb.Append("music=").Append(MusicIsPlaying ? "1" : "0").Append('\n');
            sb.Append("mini=").Append(MiniBarVisible ? "1" : "0").Append('\n');
            sb.Append("smtc=").Append(TransportTitle).Append('\n');
            sb.Append("nowTitle=").Append(NowPlayingTitle).Append('\n');
            File.WriteAllText(Path.Combine(ApplicationData.Current.LocalFolder.Path, "neo360-smoke.state"), sb.ToString());
        }
    }
}

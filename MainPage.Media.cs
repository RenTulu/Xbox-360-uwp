using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Lumen.Services;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Streams;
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
        readonly List<MediaItem> mediaItems = new List<MediaItem>();
        readonly List<MediaItem> mediaShown = new List<MediaItem>();
        readonly List<IptvChannel> iptvChannels = new List<IptvChannel>();
        readonly List<EpgProgram> epgPrograms = new List<EpgProgram>();
        List<string> mediaCategories = MediaCatalog.VideoCategories();
        int mediaCategoryIndex;
        int mediaCoverIndex;
        bool mediaOpen;
        bool playerOpen;
        bool playerOverlay = true;
        string lastPlayerB = "";
        bool playerPaused;
        int playerIndex;
        int audioTrack;
        int subtitleTrack;
        int seekHold;
        DateTime overlayUntil = DateTime.MinValue;
        MediaPlayer mediaPlayer;
        object ffmpegSource;
        string playerError = "";

        async System.Threading.Tasks.Task RefreshMediaAsync()
        {
            try
            {
                mediaItems.Clear();
                mediaItems.AddRange(await MediaLibrary.ScanAsync(CancellationToken.None));
                await LoadIptvAsync();
            }
            catch (Exception ex)
            {
                StatusLine.Text = "media scan failed: " + ex.Message;
            }
        }

        async System.Threading.Tasks.Task LoadIptvAsync()
        {
            iptvChannels.Clear();
            epgPrograms.Clear();
            var playlist = Store.GetString("iptvPlaylist");
            if (string.IsNullOrWhiteSpace(playlist))
            {
                var local = System.IO.Path.Combine(ApplicationData.Current.LocalFolder.Path, "playlist.m3u");
                if (File.Exists(local)) playlist = local;
            }
            if (string.IsNullOrWhiteSpace(playlist)) return;
            try
            {
                var text = await MediaLibrary.LoadPlaylistTextAsync(playlist);
                iptvChannels.AddRange(MediaCatalog.ParseM3u(text, playlist));
            }
            catch (Exception ex)
            {
                StatusLine.Text = "playlist failed: " + ex.Message;
            }
            var epg = Store.GetString("iptvEpg");
            if (string.IsNullOrWhiteSpace(epg)) return;
            try
            {
                var xml = await MediaLibrary.LoadPlaylistTextAsync(epg);
                epgPrograms.AddRange(MediaCatalog.ParseXmltv(xml));
            }
            catch { }
        }

        async System.Threading.Tasks.Task EditIptvAsync(bool epg)
        {
            var box = new TextBox { Header = epg ? "XMLTV guide URL" : "M3U or M3U8 URL or file path", Text = Store.GetString(epg ? "iptvEpg" : "iptvPlaylist") };
            var note = new TextBlock { Text = "Neo360 includes no channels or playlists. Add only a playlist you are allowed to use.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
            var panel = new StackPanel();
            panel.Children.Add(note);
            panel.Children.Add(box);
            var dlg = new ContentDialog { Title = epg ? "IPTV guide" : "IPTV playlist", Content = panel, PrimaryButtonText = "Save", CloseButtonText = "Cancel" };
            if (await ShowDialogAsync(dlg) != ContentDialogResult.Primary) return;
            Store.SetString(epg ? "iptvEpg" : "iptvPlaylist", box.Text.Trim());
            await LoadIptvAsync();
            StatusLine.Text = epg ? "guide saved" : "playlist saved";
        }

        void OpenMusic()
        {
            mediaCategories = MediaCatalog.MusicCategories();
            mediaCategoryIndex = 0;
            OpenMyMedia();
        }

        void OpenVideo()
        {
            mediaCategories = MediaCatalog.VideoCategories();
            mediaCategoryIndex = 0;
            OpenMyMedia();
        }

        void OpenMyMedia()
        {
            mediaOpen = true;
            myGamesOpen = false;
            HomeRoot.Visibility = Visibility.Collapsed;
            MyGamesRoot.Visibility = Visibility.Collapsed;
            MediaRoot.Visibility = Visibility.Visible;
            mediaCategoryIndex = Catalog.MoveIndex(mediaCategoryIndex, 0, mediaCategories.Count);
            mediaCoverIndex = 0;
            PaintMyMedia();
            _ = RefreshMediaThenPaintAsync();
        }

        async System.Threading.Tasks.Task RefreshMediaThenPaintAsync()
        {
            await RefreshMediaAsync();
            if (mediaOpen) PaintMyMedia();
        }

        void CloseMyMedia()
        {
            mediaOpen = false;
            MediaRoot.Visibility = Visibility.Collapsed;
            tab = 0;
            focus = 0;
            HomeRoot.Visibility = Visibility.Visible;
            RebuildTiles();
        }

        List<MediaItem> MediaForCategory(string id)
        {
            if (id == "recent")
            {
                var ids = Store.GetList("mediaRecent");
                var found = ids.Select(x => mediaItems.FirstOrDefault(m => m.Id == x) ?? iptvChannels.Select(ChannelItem).FirstOrDefault(m => m.Id == x)).Where(m => m != null);
                if (mediaCategories.Contains("songs")) return found.Where(m => m.Kind == "music").ToList();
                return found.Where(m => m.Kind != "music").ToList();
            }
            if (id == "iptv") return iptvChannels.Select(ChannelItem).ToList();
            if (id == "songs") return mediaItems.Where(m => m.Kind == "music").ToList();
            if (id == "queue") return musicQueue.ToList();
            return mediaItems.Where(m => m.Kind == id).ToList();
        }

        static MediaItem ChannelItem(IptvChannel c)
        {
            return new MediaItem
            {
                Id = "iptv|" + c.Url,
                Title = c.Name,
                Path = c.Url,
                Kind = "iptv",
                Group = c.Group,
                Logo = c.Logo,
                TvgId = c.TvgId
            };
        }

        void HandleMediaInput(bool a, bool x, bool y, bool lb, bool rb, bool left, bool right, bool up, bool down)
        {
            if (up || lb) MoveMediaCategory(-1);
            if (down || rb) MoveMediaCategory(1);
            if (left) MoveMediaCover(-1);
            if (right) MoveMediaCover(1);
            if (a)
            {
                if (mediaCoverIndex >= 0 && mediaCoverIndex < mediaShown.Count && mediaShown[mediaCoverIndex].Kind == "music")
                    _ = PlayMusicAsync(mediaCoverIndex);
                else
                    _ = PlayMediaAsync(mediaCoverIndex);
            }
            if (y) ToggleMediaFavorite();
            if (x) _ = AddMediaFoldersAsync();
        }

        void MoveMediaCategory(int delta)
        {
            int next = Catalog.MoveIndex(mediaCategoryIndex, delta, mediaCategories.Count);
            if (next == mediaCategoryIndex) return;
            mediaCategoryIndex = next;
            mediaCoverIndex = 0;
            PaintMyMedia();
            _ = Sound.PlayAsync(false);
        }

        void MoveMediaCover(int delta)
        {
            if (mediaShown.Count == 0) return;
            int next = Catalog.MoveIndex(mediaCoverIndex, delta, mediaShown.Count);
            if (next == mediaCoverIndex) return;
            mediaCoverIndex = next;
            PaintMyMedia();
            _ = Sound.PlayAsync(false);
        }

        void ToggleMediaFavorite()
        {
            if (mediaCoverIndex < 0 || mediaCoverIndex >= mediaShown.Count) return;
            var item = mediaShown[mediaCoverIndex];
            if (item.Kind != "iptv") return;
            MediaLibrary.ToggleFavorite(item.Id);
            PaintMyMedia();
        }

        async System.Threading.Tasks.Task AddMediaFoldersAsync()
        {
            browseMedia = true;
            await OpenBrowserAsync();
        }

        void PaintMyMedia()
        {
            if (!mediaOpen) return;
            var id = mediaCategories[mediaCategoryIndex];
            mediaShown.Clear();
            mediaShown.AddRange(MediaForCategory(id));
            mediaCoverIndex = Catalog.MoveIndex(mediaCoverIndex, 0, Math.Max(1, mediaShown.Count));
            if (mediaShown.Count == 0) mediaCoverIndex = 0;

            double w = ActualWidth > 0 ? ActualWidth : 1280;
            double h = ActualHeight > 0 ? ActualHeight : 720;
            MediaRoot.Background = new SolidColorBrush(Color.FromArgb(255, 214, 220, 214));
            MediaBg.Children.Clear();
            MediaBg.Width = w;
            MediaBg.Height = h;
            Catalog.AccentRgb(Theme.Name, out var ar, out var ag, out var ab);
            var glow = new Ellipse { Width = w * 0.62, Height = h * 0.78, Fill = new SolidColorBrush(Color.FromArgb(90, ar, ag, ab)) };
            Canvas.SetLeft(glow, w * 0.34);
            Canvas.SetTop(glow, h * 0.12);
            MediaBg.Children.Add(glow);

            MediaList.Children.Clear();
            for (int i = 0; i < mediaCategories.Count; i++)
            {
                bool on = i == mediaCategoryIndex;
                var row = new Border
                {
                    BorderBrush = new SolidColorBrush(on ? Theme.Focus : Colors.Transparent),
                    BorderThickness = new Thickness(on ? 3 : 0),
                    Padding = new Thickness(8, 4, 8, 4),
                    Margin = new Thickness(0, 2, 0, 2),
                    Child = new TextBlock
                    {
                        Text = (on ? "■  " : "") + MediaCatalog.CategoryLabel(mediaCategories[i]),
                        FontSize = on ? 28 : 18,
                        Foreground = new SolidColorBrush(on ? Color.FromArgb(255, 20, 20, 20) : Color.FromArgb(255, 90, 90, 90))
                    }
                };
                MediaList.Children.Add(row);
            }

            MediaTitle.Text = MediaCatalog.CategoryLabel(id);
            MediaSubtitle.Text = mediaShown.Count == 1 ? "1 item" : mediaShown.Count + " items";
            if (id == "iptv" && iptvChannels.Count == 0)
                MediaSubtitle.Text = "Add your own playlist in settings. Neo360 includes no channels.";

            MediaCarousel.Children.Clear();
            if (mediaShown.Count == 0)
            {
                var empty = new TextBlock
                {
                    Text = id == "iptv" ? "No playlist loaded. X adds media folders. Settings can load your M3U." : "No media here. X adds a media folder.",
                    FontSize = 20,
                    Foreground = new SolidColorBrush(Color.FromArgb(255, 30, 30, 30)),
                    TextWrapping = TextWrapping.Wrap,
                    Width = 420
                };
                MediaCarousel.Children.Add(empty);
            }
            else
            {
                int start = Math.Max(0, mediaCoverIndex - 1);
                int end = Math.Min(mediaShown.Count - 1, mediaCoverIndex + 5);
                for (int i = end; i >= start; i--)
                {
                    var card = MakeMediaCard(mediaShown[i], i == mediaCoverIndex);
                    double slot = i - mediaCoverIndex;
                    Canvas.SetLeft(card, 8 + Math.Max(0, slot) * 120);
                    Canvas.SetTop(card, 12 + Math.Max(0, slot) * 14);
                    Canvas.SetZIndex(card, 20 - i);
                    MediaCarousel.Children.Add(card);
                }
                var current = mediaShown[mediaCoverIndex];
                var guide = "";
                if (current.Kind == "iptv")
                {
                    var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                    guide = MediaCatalog.NowPlaying(epgPrograms, current.TvgId, stamp);
                    if (MediaLibrary.IsFavorite(current.Id)) guide = (guide + "  favorite").Trim();
                }
                MediaStatus.Text = (mediaCoverIndex + 1) + " of " + mediaShown.Count + "  |  " + current.Title + "  |  " + (current.Group ?? current.Kind) + (string.IsNullOrEmpty(guide) ? "" : "  |  " + guide);
                return;
            }
            MediaStatus.Text = "0 of 0";
        }

        Border MakeMediaCard(MediaItem item, bool focused)
        {
            double w = focused ? 240 : 160;
            double h = focused ? 150 : 100;
            var grid = new Grid();
            grid.Children.Add(new TextBlock
            {
                Text = item.Title,
                Foreground = new SolidColorBrush(Colors.White),
                Margin = new Thickness(8),
                VerticalAlignment = VerticalAlignment.Bottom,
                TextWrapping = TextWrapping.Wrap
            });
            var poster = PosterPath(item);
            if (poster != null)
            {
                try { grid.Children.Insert(0, new Image { Source = new BitmapImage(new Uri(poster)), Stretch = Stretch.UniformToFill }); }
                catch { }
            }
            grid.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(220, 245, 245, 245)),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(6),
                Padding = new Thickness(6, 1, 6, 1),
                Child = new TextBlock { Text = (item.Group ?? item.Kind ?? "").ToUpperInvariant(), FontSize = 11, Foreground = new SolidColorBrush(Colors.Black) }
            });
            return new Border
            {
                Width = w,
                Height = h,
                Background = new SolidColorBrush(Color.FromArgb(255, 32, 32, 32)),
                BorderBrush = new SolidColorBrush(focused ? Theme.Focus : Color.FromArgb(255, 20, 20, 20)),
                BorderThickness = new Thickness(focused ? 4 : 1),
                Child = grid
            };
        }

        static string PosterPath(MediaItem item)
        {
            try
            {
                if (!string.IsNullOrEmpty(item.Logo) && File.Exists(item.Logo)) return item.Logo;
                if (string.IsNullOrEmpty(item.Path) || item.Path.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return null;
                foreach (var ext in new[] { ".jpg", ".png", ".jpeg" })
                {
                    var side = System.IO.Path.ChangeExtension(item.Path, ext);
                    if (File.Exists(side)) return side;
                }
                var frame = System.IO.Path.Combine(ApplicationData.Current.LocalFolder.Path, "media-art", SafeName(item.Id) + ".png");
                if (File.Exists(frame)) return frame;
            }
            catch { }
            return null;
        }

        static string SafeName(string id)
        {
            foreach (var c in System.IO.Path.GetInvalidFileNameChars()) id = id.Replace(c, '_');
            return id;
        }

        async System.Threading.Tasks.Task PlayMediaAsync(int index)
        {
            if (index < 0 || index >= mediaShown.Count) return;
            playerIndex = index;
            var item = mediaShown[index];
            playerOpen = true;
            playerOverlay = true;
            overlayWhy = "play";
            playerPaused = false;
            playerError = "";
            overlayUntil = DateTime.UtcNow.AddSeconds(4);
            MediaRoot.Visibility = Visibility.Collapsed;
            PlayerRoot.Visibility = Visibility.Visible;
            PlayerTitle.Text = item.Title;
            PlayerHint.Text = "A pause   B overlay   LB RB next";
            try
            {
                await StartPlaybackAsync(item);
                MediaLibrary.RememberWatch(item.Id, 0);
                _ = CapturePosterAsync(item);
            }
            catch (Exception ex)
            {
                playerError = ex.Message;
                PlayerHint.Text = "Could not play: " + ex.Message;
            }
            PaintPlayerOverlay();
        }

        async System.Threading.Tasks.Task StartPlaybackAsync(MediaItem item)
        {
            if (musicBackground) StopMusic();
            EnsurePlayer();
            EnsureTransport();
            ffmpegSource = null;
            var resume = MediaCatalog.ResumePosition(MediaLibrary.SavedPosition(item.Id), 0);
            bool live = item.Kind == "iptv" || (item.Path ?? "").IndexOf(".m3u8", StringComparison.OrdinalIgnoreCase) >= 0;
            try
            {
                await StartFfmpegAsync(item);
            }
            catch
            {
                await StartNativeAsync(item);
            }
            if (!live && resume > 0 && mediaPlayer.PlaybackSession != null)
                mediaPlayer.PlaybackSession.Position = TimeSpan.FromSeconds(resume);
            mediaPlayer.Play();
            playerPaused = false;
            UpdateTransportDisplay(true);
        }

        void EnsurePlayer()
        {
            if (mediaPlayer != null) return;
            mediaPlayer = new MediaPlayer { AutoPlay = true, AudioCategory = MediaPlayerAudioCategory.Media };
            mediaPlayer.CommandManager.IsEnabled = false;
            PlayerView.SetMediaPlayer(mediaPlayer);
        }

        async System.Threading.Tasks.Task StartNativeAsync(MediaItem item)
        {
            MediaSource source;
            if ((item.Path ?? "").StartsWith("http", StringComparison.OrdinalIgnoreCase))
                source = MediaSource.CreateFromUri(new Uri(item.Path));
            else
            {
                var file = await StorageFile.GetFileFromPathAsync(item.Path);
                source = MediaSource.CreateFromStorageFile(file);
            }
            await AttachSubtitleAsync(source, item);
            mediaPlayer.Source = source;
        }

        async System.Threading.Tasks.Task StartFfmpegAsync(MediaItem item)
        {
            var config = new FFmpegInteropX.MediaSourceConfig();
            FFmpegInteropX.FFmpegMediaSource ff;
            if ((item.Path ?? "").StartsWith("http", StringComparison.OrdinalIgnoreCase))
                ff = await FFmpegInteropX.FFmpegMediaSource.CreateFromUriAsync(item.Path, config);
            else
            {
                var file = await StorageFile.GetFileFromPathAsync(item.Path);
                var stream = await file.OpenAsync(FileAccessMode.Read);
                ff = await FFmpegInteropX.FFmpegMediaSource.CreateFromStreamAsync(stream, config);
            }
            ffmpegSource = ff;
            var playback = ff.CreateMediaPlaybackItem();
            await AttachSubtitleAsync(playback.Source, item);
            mediaPlayer.Source = playback;
            ff.PlaybackSession = mediaPlayer.PlaybackSession;
        }

        async System.Threading.Tasks.Task AttachSubtitleAsync(MediaSource source, MediaItem item)
        {
            try
            {
                if (source == null || string.IsNullOrEmpty(item.Path) || item.Path.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return;
                var srt = MediaCatalog.SidecarSubtitle(item.Path);
                if (!File.Exists(srt)) return;
                var file = await StorageFile.GetFileFromPathAsync(srt);
                source.ExternalTimedTextSources.Add(TimedTextSource.CreateFromStream(await file.OpenReadAsync()));
            }
            catch { }
            await System.Threading.Tasks.Task.CompletedTask;
        }

        async System.Threading.Tasks.Task CapturePosterAsync(MediaItem item)
        {
            try
            {
                if (item.Kind == "music" || item.Kind == "iptv" || string.IsNullOrEmpty(item.Path) || item.Path.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return;
                if (PosterPath(item) != null) return;
                var file = await StorageFile.GetFileFromPathAsync(item.Path);
                var clip = await Windows.Media.Editing.MediaClip.CreateFromFileAsync(file);
                var comp = new Windows.Media.Editing.MediaComposition();
                comp.Clips.Add(clip);
                var thumb = await comp.GetThumbnailAsync(TimeSpan.FromMilliseconds(400), 320, 180, Windows.Media.Editing.VideoFramePrecision.NearestFrame);
                var folder = await ApplicationData.Current.LocalFolder.CreateFolderAsync("media-art", CreationCollisionOption.OpenIfExists);
                var dest = await folder.CreateFileAsync(SafeName(item.Id) + ".png", CreationCollisionOption.ReplaceExisting);
                using (var output = await dest.OpenAsync(FileAccessMode.ReadWrite))
                    await RandomAccessStream.CopyAsync(thumb, output);
            }
            catch { }
        }

        string lastPlayerInput = "";

        void HandlePlayerInput(bool a, bool b, bool lb, bool rb, bool left, bool right, bool up, bool down, bool leftHeld, bool rightHeld)
        {
            lastPlayerInput = (a ? "A" : "") + (b ? "B" : "") + (lb ? "LB" : "") + (rb ? "RB" : "") + (left ? "L" : "") + (right ? "R" : "") + (up ? "U" : "") + (down ? "D" : "") + (leftHeld ? "l" : "") + (rightHeld ? "r" : "");
            if (b)
            {
                lastPlayerB = playerOverlay ? "hide" : "close";
                if (playerOverlay)
                {
                    playerOverlay = false;
                    playerOverlayVisibleRecently = false;
                    PaintPlayerOverlay();
                    return;
                }
                ClosePlayer();
                return;
            }
            if (a || lb || rb || left || right || up || down || leftHeld || rightHeld) ShowPlayerOverlay();
            if (a && mediaPlayer != null)
            {
                if (playerPaused) mediaPlayer.Play();
                else mediaPlayer.Pause();
                playerPaused = !playerPaused;
            }
            if (left || leftHeld) SeekPlayer(leftHeld ? -1 : -1, leftHeld);
            if (right || rightHeld) SeekPlayer(1, rightHeld);
            if (up) CycleTrack(true);
            if (down) CycleTrack(false);
            if (lb) _ = PlayMediaAsync(Catalog.MoveIndex(playerIndex, -1, mediaShown.Count));
            if (rb) _ = PlayMediaAsync(Catalog.MoveIndex(playerIndex, 1, mediaShown.Count));
            PaintPlayerOverlay();
        }

        bool playerOverlayVisibleRecently;

        string overlayWhy = "";

        void ShowPlayerOverlay()
        {
            playerOverlay = true;
            overlayWhy = "input " + lastPlayerInput;
            playerOverlayVisibleRecently = true;
            overlayUntil = DateTime.UtcNow.AddSeconds(4);
        }

        void SeekPlayer(int direction, bool held)
        {
            if (mediaPlayer?.PlaybackSession == null) return;
            if (mediaShown.Count > 0 && mediaShown[Math.Min(playerIndex, mediaShown.Count - 1)].Kind == "iptv") return;
            seekHold = held ? seekHold + 1 : 0;
            double step = seekHold > 12 ? 30 : (seekHold > 4 ? 15 : 5);
            var next = mediaPlayer.PlaybackSession.Position + TimeSpan.FromSeconds(direction * step);
            if (next < TimeSpan.Zero) next = TimeSpan.Zero;
            mediaPlayer.PlaybackSession.Position = next;
        }

        void CycleTrack(bool audio)
        {
            try
            {
                var item = mediaPlayer?.Source as MediaPlaybackItem;
                if (item == null) return;
                if (audio && item.AudioTracks.Count > 0)
                {
                    audioTrack = (audioTrack + 1) % item.AudioTracks.Count;
                    item.AudioTracks.SelectedIndex = audioTrack;
                    PlayerHint.Text = "audio track " + (audioTrack + 1);
                }
                else if (!audio && item.TimedMetadataTracks.Count > 0)
                {
                    subtitleTrack = (subtitleTrack + 1) % (item.TimedMetadataTracks.Count + 1);
                    for (uint i = 0; i < item.TimedMetadataTracks.Count; i++)
                    {
                        item.TimedMetadataTracks.SetPresentationMode(i, subtitleTrack == i + 1
                            ? TimedMetadataTrackPresentationMode.PlatformPresented
                            : TimedMetadataTrackPresentationMode.Disabled);
                    }
                    PlayerHint.Text = subtitleTrack == 0 ? "subtitles off" : "subtitle track " + subtitleTrack;
                }
            }
            catch { }
        }

        void ClosePlayer()
        {
            try
            {
                if (mediaPlayer != null && mediaShown.Count > 0)
                {
                    var item = mediaShown[Math.Min(playerIndex, mediaShown.Count - 1)];
                    var pos = mediaPlayer.PlaybackSession == null ? 0 : mediaPlayer.PlaybackSession.Position.TotalSeconds;
                    MediaLibrary.RememberWatch(item.Id, pos);
                    mediaPlayer.Pause();
                    mediaPlayer.Source = null;
                }
            }
            catch { }
            ffmpegSource = null;
            playerOpen = false;
            UpdateTransportStatus();
            PlayerRoot.Visibility = Visibility.Collapsed;
            if (mediaOpen)
            {
                MediaRoot.Visibility = Visibility.Visible;
                PaintMyMedia();
            }
        }

        void PlayerTick()
        {
            if (!playerOpen) return;
            if (playerOverlay && DateTime.UtcNow > overlayUntil)
            {
                playerOverlay = false;
                playerOverlayVisibleRecently = false;
                PaintPlayerOverlay();
            }
            if (mediaPlayer?.PlaybackSession != null && mediaShown.Count > 0)
            {
                var pos = mediaPlayer.PlaybackSession.Position;
                var dur = mediaPlayer.PlaybackSession.NaturalDuration;
                PlayerTime.Text = FormatTime(pos) + " / " + FormatTime(dur);
                if (dur.TotalSeconds > 0) PlayerBar.Width = Math.Max(0, Math.Min(520, 520 * pos.TotalSeconds / dur.TotalSeconds));
            }
        }

        void PaintPlayerOverlay()
        {
            PlayerOverlay.Visibility = playerOverlay ? Visibility.Visible : Visibility.Collapsed;
            double mx = Math.Max(36, (ActualWidth > 0 ? ActualWidth : 1280) * 0.05);
            double my = Math.Max(28, (ActualHeight > 0 ? ActualHeight : 720) * 0.05);
            PlayerOverlay.Margin = new Thickness(mx, my, mx, my);
            PlayerState.Text = playerPaused ? "Paused" : (string.IsNullOrEmpty(playerError) ? "Playing" : playerError);
        }

        static string FormatTime(TimeSpan t)
        {
            if (t.TotalHours >= 1) return t.ToString(@"h\:mm\:ss");
            return t.ToString(@"m\:ss");
        }

        public bool PlayerOverlayVisible => playerOverlay;
        public bool PlayerIsOpen => playerOpen;
        public bool PlayerIsPaused => playerPaused;
        public bool MediaIsOpen => mediaOpen;
        public string MediaCategoryLabel => mediaCategories.Count == 0 ? "" : MediaCatalog.CategoryLabel(mediaCategories[Math.Min(mediaCategoryIndex, mediaCategories.Count - 1)]);
        public int MediaCount => mediaItems.Count;
        public int IptvCount => iptvChannels.Count;
        public string PlayerTitleText => PlayerTitle?.Text ?? "";
    }
}

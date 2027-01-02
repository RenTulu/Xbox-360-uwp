using System;
using System.Collections.Generic;
using System.Linq;
using Lumen.Services;
using Windows.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media.Imaging;

namespace Lumen
{
    public sealed partial class MainPage
    {
        SystemMediaTransportControls transport;
        MediaPlaybackList playbackList;
        readonly List<MediaItem> musicQueue = new List<MediaItem>();
        bool nowPlayingOpen;
        bool musicBackground;
        bool shuffleOn;
        int repeatMode;
        string nowTitle = "";
        string nowArtist = "";
        string nowAlbum = "";
        string transportTitle = "";

        void EnsureTransport()
        {
            if (transport != null) return;
            transport = SystemMediaTransportControls.GetForCurrentView();
            transport.IsEnabled = true;
            transport.IsPlayEnabled = true;
            transport.IsPauseEnabled = true;
            transport.IsNextEnabled = true;
            transport.IsPreviousEnabled = true;
            transport.IsStopEnabled = true;
            transport.ButtonPressed += OnTransportButton;
            if (mediaPlayer != null) mediaPlayer.CommandManager.IsEnabled = false;
        }

        async void OnTransportButton(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs args)
        {
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (mediaPlayer == null) return;
                switch (args.Button)
                {
                    case SystemMediaTransportControlsButton.Play:
                        mediaPlayer.Play();
                        playerPaused = false;
                        break;
                    case SystemMediaTransportControlsButton.Pause:
                        mediaPlayer.Pause();
                        playerPaused = true;
                        break;
                    case SystemMediaTransportControlsButton.Stop:
                        mediaPlayer.Pause();
                        playerPaused = true;
                        break;
                    case SystemMediaTransportControlsButton.Next:
                        SkipMusic(1);
                        break;
                    case SystemMediaTransportControlsButton.Previous:
                        SkipMusic(-1);
                        break;
                }
                UpdateTransportStatus();
                PaintNowPlaying();
                PaintMiniBar();
            });
        }

        async System.Threading.Tasks.Task PlayMusicAsync(int index)
        {
            var tracks = mediaShown.Where(m => m.Kind == "music").ToList();
            if (tracks.Count == 0 && index >= 0 && index < mediaShown.Count) tracks.Add(mediaShown[index]);
            if (tracks.Count == 0) return;
            musicQueue.Clear();
            musicQueue.AddRange(tracks);
            int start = 0;
            if (index >= 0 && index < mediaShown.Count)
            {
                int found = musicQueue.FindIndex(m => m.Id == mediaShown[index].Id);
                if (found >= 0) start = found;
            }

            EnsurePlayer();
            EnsureTransport();
            mediaPlayer.AudioCategory = MediaPlayerAudioCategory.Media;
            mediaPlayer.CommandManager.IsEnabled = false;
            playbackList = new MediaPlaybackList { ShuffleEnabled = shuffleOn, AutoRepeatEnabled = repeatMode == 1 };
            foreach (var track in musicQueue)
            {
                try
                {
                    var file = await StorageFile.GetFileFromPathAsync(track.Path);
                    var item = new MediaPlaybackItem(MediaSource.CreateFromStorageFile(file));
                    item.Source.CustomProperties["id"] = track.Id;
                    playbackList.Items.Add(item);
                }
                catch { }
            }
            if (playbackList.Items.Count == 0) return;
            playbackList.StartingItem = playbackList.Items[Math.Min(start, playbackList.Items.Count - 1)];
            playbackList.CurrentItemChanged += PlaybackList_CurrentItemChanged;
            mediaPlayer.MediaEnded -= MusicEnded;
            mediaPlayer.MediaEnded += MusicEnded;
            mediaPlayer.Source = playbackList;
            mediaPlayer.Play();
            playerPaused = false;
            musicBackground = true;
            nowPlayingOpen = true;
            playerOpen = false;
            MediaRoot.Visibility = Visibility.Collapsed;
            PlayerRoot.Visibility = Visibility.Collapsed;
            NowPlayingRoot.Visibility = Visibility.Visible;
            await RefreshNowPlayingAsync();
        }

        async void PlaybackList_CurrentItemChanged(MediaPlaybackList sender, CurrentMediaPlaybackItemChangedEventArgs args)
        {
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => { _ = RefreshNowPlayingAsync(); });
        }

        void MusicEnded(MediaPlayer sender, object args)
        {
            if (repeatMode != 2 || playbackList == null) return;
            var ignored = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                try
                {
                    mediaPlayer.PlaybackSession.Position = TimeSpan.Zero;
                    mediaPlayer.Play();
                }
                catch { }
            });
        }

        void SkipMusic(int delta)
        {
            if (playbackList == null || musicQueue.Count == 0) return;
            try
            {
                if (delta > 0) playbackList.MoveNext();
                else playbackList.MovePrevious();
                mediaPlayer.Play();
                playerPaused = false;
            }
            catch { }
        }

        void HandleNowPlayingInput(bool a, bool x, bool y, bool lb, bool rb, bool left, bool right)
        {
            if (a && mediaPlayer != null)
            {
                if (playerPaused) mediaPlayer.Play();
                else mediaPlayer.Pause();
                playerPaused = !playerPaused;
            }
            if (lb) SkipMusic(-1);
            if (rb) SkipMusic(1);
            if (y)
            {
                shuffleOn = !shuffleOn;
                if (playbackList != null) playbackList.ShuffleEnabled = shuffleOn;
            }
            if (x)
            {
                repeatMode = (repeatMode + 1) % 3;
                if (playbackList != null) playbackList.AutoRepeatEnabled = repeatMode == 1;
            }
            if (left || right) SeekPlayer(right ? 1 : -1, false);
            UpdateTransportStatus();
            PaintNowPlaying();
            PaintMiniBar();
        }

        void CloseNowPlaying()
        {
            nowPlayingOpen = false;
            NowPlayingRoot.Visibility = Visibility.Collapsed;
            if (mediaOpen)
            {
                MediaRoot.Visibility = Visibility.Visible;
                PaintMyMedia();
            }
            else
            {
                HomeRoot.Visibility = Visibility.Visible;
            }
            PaintMiniBar();
        }

        void OpenNowPlaying()
        {
            if (!musicBackground) return;
            nowPlayingOpen = true;
            HomeRoot.Visibility = Visibility.Collapsed;
            MediaRoot.Visibility = Visibility.Collapsed;
            MyGamesRoot.Visibility = Visibility.Collapsed;
            NowPlayingRoot.Visibility = Visibility.Visible;
            MiniBar.Visibility = Visibility.Collapsed;
            PaintNowPlaying();
        }

        void StopMusic()
        {
            musicBackground = false;
            nowPlayingOpen = false;
            playbackList = null;
            try
            {
                if (mediaPlayer != null)
                {
                    mediaPlayer.Pause();
                    mediaPlayer.Source = null;
                }
            }
            catch { }
            if (NowPlayingRoot != null) NowPlayingRoot.Visibility = Visibility.Collapsed;
            if (transport != null)
            {
                transport.PlaybackStatus = MediaPlaybackStatus.Closed;
                transport.DisplayUpdater.ClearAll();
                transport.DisplayUpdater.Update();
            }
            PaintMiniBar();
        }

        async System.Threading.Tasks.Task RefreshNowPlayingAsync()
        {
            var track = CurrentMusic();
            if (track == null) return;
            nowTitle = track.Title;
            nowArtist = "";
            nowAlbum = "";
            try
            {
                var file = await StorageFile.GetFileFromPathAsync(track.Path);
                var props = await file.Properties.GetMusicPropertiesAsync();
                if (!string.IsNullOrWhiteSpace(props.Title)) nowTitle = props.Title;
                nowArtist = props.Artist ?? "";
                nowAlbum = props.Album ?? "";
                var thumb = await file.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.MusicView, 300);
                if (thumb != null && thumb.Size > 0)
                {
                    var image = new BitmapImage();
                    await image.SetSourceAsync(thumb);
                    NowArt.Source = image;
                    thumb.Seek(0);
                    transport.DisplayUpdater.Thumbnail = RandomAccessStreamReference.CreateFromStream(thumb);
                }
            }
            catch { }
            MediaLibrary.RememberWatch(track.Id, 0);
            PaintNowPlaying();
            PaintMiniBar();
            UpdateTransportDisplay(false);
        }

        MediaItem CurrentMusic()
        {
            if (playbackList == null || musicQueue.Count == 0) return musicQueue.FirstOrDefault();
            int index = (int)playbackList.CurrentItemIndex;
            if (index < 0 || index >= musicQueue.Count) index = 0;
            return musicQueue[index];
        }

        void PaintNowPlaying()
        {
            if (NowPlayingRoot == null) return;
            NowTitle.Text = string.IsNullOrEmpty(nowTitle) ? "Nothing playing" : nowTitle;
            NowArtist.Text = string.IsNullOrEmpty(nowArtist) ? "Unknown artist" : nowArtist;
            NowAlbum.Text = nowAlbum ?? "";
            NowMode.Text = (playerPaused ? "Paused" : "Playing") + "    shuffle " + (shuffleOn ? "on" : "off") + "    repeat " + (repeatMode == 0 ? "off" : repeatMode == 1 ? "all" : "one");
            var lines = new List<string>();
            int current = playbackList == null ? 0 : (int)playbackList.CurrentItemIndex;
            for (int i = 0; i < musicQueue.Count && i < 8; i++)
                lines.Add((i == current ? "> " : "  ") + musicQueue[i].Title);
            NowQueue.Text = string.Join("\n", lines);
        }

        void PaintMiniBar()
        {
            if (MiniBar == null) return;
            bool show = musicBackground && !nowPlayingOpen && !playerOpen && BootRoot.Visibility != Visibility.Visible;
            MiniBar.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show) return;
            MiniText.Text = (playerPaused ? "Paused  " : "Playing  ") + nowTitle + (string.IsNullOrEmpty(nowArtist) ? "" : "  ·  " + nowArtist) + "    Menu opens now playing";
        }

        void UpdateTransportDisplay(bool video)
        {
            EnsureTransport();
            var updater = transport.DisplayUpdater;
            updater.ClearAll();
            if (video)
            {
                updater.Type = MediaPlaybackType.Video;
                updater.VideoProperties.Title = PlayerTitle?.Text ?? nowTitle;
            }
            else
            {
                updater.Type = MediaPlaybackType.Music;
                updater.MusicProperties.Title = nowTitle ?? "";
                updater.MusicProperties.Artist = nowArtist ?? "";
                updater.MusicProperties.AlbumTitle = nowAlbum ?? "";
            }
            updater.Update();
            transportTitle = video ? (PlayerTitle?.Text ?? "") : (nowTitle ?? "");
            UpdateTransportStatus();
        }

        void UpdateTransportStatus()
        {
            if (transport == null) return;
            if (!musicBackground && !playerOpen) transport.PlaybackStatus = MediaPlaybackStatus.Closed;
            else transport.PlaybackStatus = playerPaused ? MediaPlaybackStatus.Paused : MediaPlaybackStatus.Playing;
        }

        public bool NowPlayingIsOpen => nowPlayingOpen;
        public bool MusicIsPlaying => musicBackground && !playerPaused;
        public bool MiniBarVisible => MiniBar != null && MiniBar.Visibility == Visibility.Visible;
        public string TransportTitle => transportTitle ?? "";
        public string NowPlayingTitle => nowTitle ?? "";
    }
}

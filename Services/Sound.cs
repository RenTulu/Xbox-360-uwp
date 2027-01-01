using System;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;

namespace Lumen.Services
{
    public static class Sound
    {
        static readonly MediaPlayer UiPlayer = new MediaPlayer();
        static readonly MediaPlayer BootPlayer = new MediaPlayer();

        public static double Volume
        {
            get
            {
                var raw = Store.GetString("volume", "70");
                if (!int.TryParse(raw, out var v)) v = 70;
                return Math.Max(0, Math.Min(100, v)) / 100.0;
            }
        }

        public static void CycleVolume()
        {
            int v = (int)Math.Round(Volume * 100);
            v = v >= 100 ? 0 : v + 25;
            Store.SetString("volume", v.ToString());
            ApplyVolume();
        }

        public static void ApplyVolume()
        {
            UiPlayer.Volume = Volume;
            BootPlayer.Volume = Volume;
        }

        public static async Task PlayAsync(bool whoosh)
        {
            if (!Store.GetBool("sounds", true)) return;
            try
            {
                ApplyVolume();
                var wav = MakeUi(whoosh ? 0.26 : 0.07, whoosh ? 180 : 860, whoosh ? 700 : 400, whoosh);
                var stream = new InMemoryRandomAccessStream();
                await stream.WriteAsync(wav.AsBuffer());
                stream.Seek(0);
                UiPlayer.Source = MediaSource.CreateFromStream(stream, "audio/wav");
                UiPlayer.Play();
            }
            catch { }
        }

        public static async Task PlayBootAsync()
        {
            if (!Store.GetBool("bootSound", true)) return;
            try
            {
                ApplyVolume();
                var custom = await CustomBootFileAsync();
                if (custom != null)
                {
                    BootPlayer.Source = MediaSource.CreateFromStorageFile(custom);
                    BootPlayer.Play();
                    return;
                }

                var wav = MakeBoot();
                var stream = new InMemoryRandomAccessStream();
                await stream.WriteAsync(wav.AsBuffer());
                stream.Seek(0);
                BootPlayer.Source = MediaSource.CreateFromStream(stream, "audio/wav");
                BootPlayer.Play();
            }
            catch { }
        }

        public static void StopBoot()
        {
            try { BootPlayer.Pause(); } catch { }
        }

        public static async Task<bool> PickCustomBootAsync()
        {
            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.ComputerFolder,
                ViewMode = PickerViewMode.List
            };
            picker.FileTypeFilter.Add(".wav");
            picker.FileTypeFilter.Add(".mp3");
            StorageFile file = null;
            try { file = await picker.PickSingleFileAsync(); }
            catch { file = null; }
            if (file == null)
            {
                foreach (var name in new[] { "boot.wav", "boot.mp3" })
                {
                    file = await ApplicationData.Current.LocalFolder.TryGetItemAsync(name) as StorageFile;
                    if (file != null) break;
                }
            }
            if (file == null) return false;
            var ext = (file.FileType ?? ".wav").ToLowerInvariant();
            if (ext != ".wav" && ext != ".mp3") return false;
            await ResetCustomBootAsync();
            var dest = await file.CopyAsync(ApplicationData.Current.LocalFolder, "boot-custom" + ext, NameCollisionOption.ReplaceExisting);
            Store.SetString("bootSoundFile", dest.Name);
            return true;
        }

        public static async Task ResetCustomBootAsync()
        {
            foreach (var name in new[] { "boot-custom.wav", "boot-custom.mp3" })
            {
                try
                {
                    var item = await ApplicationData.Current.LocalFolder.TryGetItemAsync(name) as StorageFile;
                    if (item != null) await item.DeleteAsync();
                }
                catch { }
            }
            Store.SetString("bootSoundFile", "");
        }

        public static bool HasCustomBoot()
        {
            return !string.IsNullOrEmpty(Store.GetString("bootSoundFile"));
        }

        static async Task<StorageFile> CustomBootFileAsync()
        {
            var name = Store.GetString("bootSoundFile");
            if (string.IsNullOrEmpty(name)) return null;
            return await ApplicationData.Current.LocalFolder.TryGetItemAsync(name) as StorageFile;
        }

        static byte[] MakeUi(double seconds, double startHz, double endHz, bool noise)
        {
            const int rate = 22050;
            int samples = Math.Max(1, (int)(seconds * rate));
            var pcm = new short[samples];
            uint rng = 0xC0FFEE;
            for (int i = 0; i < samples; i++)
            {
                double t = (double)i / samples;
                double env = t < 0.08 ? t / 0.08 : 1.0 - t;
                double hz = startHz + (endHz - startHz) * t;
                double s = Math.Sin(2 * Math.PI * hz * i / rate);
                if (noise)
                {
                    rng = rng * 1664525u + 1013904223u;
                    double n = ((rng >> 16) / 32768.0) - 1.0;
                    s = 0.35 * s + 0.65 * n;
                }
                pcm[i] = (short)(Math.Max(-1, Math.Min(1, s * env * 0.32)) * 32000);
            }
            return Wav(pcm, rate);
        }

        // Original boot cue, timed to the orb reveal. Not a recreation of any console startup sound.
        static byte[] MakeBoot()
        {
            const int rate = 22050;
            const double seconds = 3.6;
            int samples = (int)(seconds * rate);
            var pcm = new short[samples];
            uint rng = 0x51F15E;
            double lp = 0;
            for (int i = 0; i < samples; i++)
            {
                double t = i / (double)rate;
                rng = rng * 1664525u + 1013904223u;
                double noise = ((rng >> 16) / 32768.0) - 1.0;
                lp += 0.08 * (noise - lp);

                double whooshEnv = t < 1.25 ? Math.Sin(Math.PI * Math.Min(1.0, t / 1.25)) : 0;
                double whooshHz = 140 + 520 * Math.Min(1.0, t / 1.2);
                double whoosh = (0.55 * lp + 0.45 * Math.Sin(2 * Math.PI * whooshHz * t)) * whooshEnv * 0.28;

                double padEnv = t < 0.35 ? t / 0.35 : (t > 3.1 ? Math.Max(0, (3.6 - t) / 0.5) : 1);
                double shimmer = 0.5 + 0.5 * Math.Sin(2 * Math.PI * 5.5 * t);
                double pad = (
                    Math.Sin(2 * Math.PI * 196.0 * t) +
                    0.7 * Math.Sin(2 * Math.PI * 246.9 * t) +
                    0.45 * Math.Sin(2 * Math.PI * 293.7 * t) +
                    0.25 * Math.Sin(2 * Math.PI * 392.0 * t + shimmer)
                ) * padEnv * 0.07;

                double chime = 0;
                if (t >= 1.15)
                {
                    double u = t - 1.15;
                    double decay = Math.Exp(-u * 2.4);
                    chime = (
                        Math.Sin(2 * Math.PI * 784.0 * u) +
                        0.45 * Math.Sin(2 * Math.PI * 1174.7 * u) +
                        0.22 * Math.Sin(2 * Math.PI * 1568.0 * u)
                    ) * decay * 0.22;
                }

                double mix = whoosh + pad + chime;
                pcm[i] = (short)(Math.Max(-1, Math.Min(1, mix)) * 30000);
            }
            return Wav(pcm, rate);
        }

        static byte[] Wav(short[] pcm, int rate)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + pcm.Length * 2);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(rate);
                w.Write(rate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                w.Write(pcm.Length * 2);
                foreach (var s in pcm) w.Write(s);
                return ms.ToArray();
            }
        }
    }
}

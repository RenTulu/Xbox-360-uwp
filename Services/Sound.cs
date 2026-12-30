using System;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace Lumen.Services
{
    public static class Sound
    {
        static readonly MediaPlayer Player = new MediaPlayer { Volume = 0.5 };

        public static async Task PlayAsync(bool whoosh)
        {
            if (!Store.GetBool("sounds", true)) return;
            try
            {
                var wav = Make(whoosh ? 0.26 : 0.07, whoosh ? 180 : 860, whoosh ? 700 : 400, whoosh);
                var stream = new InMemoryRandomAccessStream();
                await stream.WriteAsync(wav.AsBuffer());
                stream.Seek(0);
                Player.Source = MediaSource.CreateFromStream(stream, "audio/wav");
                Player.Play();
            }
            catch { }
        }

        static byte[] Make(double seconds, double startHz, double endHz, bool noise)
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

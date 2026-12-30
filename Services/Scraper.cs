using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Lumen.Models;
using Windows.Data.Json;

namespace Lumen.Services
{
    public sealed class ScrapeProgress
    {
        public int Done;
        public int Total;
        public int Found;
        public string Current;
    }

    public static class Scraper
    {
        static readonly HttpClient Http = CreateClient();
        static readonly Dictionary<string, List<string>> IndexCache = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        static HttpClient CreateClient()
        {
            var c = new HttpClient();
            c.Timeout = TimeSpan.FromSeconds(20);
            c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Neo360Frontend/1.0");
            return c;
        }

        public static string CleanName(string title)
        {
            if (string.IsNullOrEmpty(title)) return "";
            var s = Regex.Replace(title, @"\[[^\]]*\]", " ");
            s = Regex.Replace(s, @"\([^)]*\)", " ");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s;
        }

        public static async Task ScrapeManyAsync(IList<Game> games, bool missingOnly, IProgress<ScrapeProgress> progress, CancellationToken cancel)
        {
            var work = games.Where(g => !missingOnly || g.Art == null).ToList();
            int done = 0, found = 0;
            var gate = new SemaphoreSlim(2);
            var tasks = work.Select(async g =>
            {
                await gate.WaitAsync(cancel);
                try
                {
                    cancel.ThrowIfCancellationRequested();
                    progress?.Report(new ScrapeProgress { Done = done, Total = work.Count, Found = found, Current = g.Title });
                    if (await ScrapeOneAsync(g, null, cancel)) Interlocked.Increment(ref found);
                    await Art.LoadAsync(g);
                }
                catch (OperationCanceledException) { throw; }
                catch { }
                finally
                {
                    gate.Release();
                    var d = Interlocked.Increment(ref done);
                    progress?.Report(new ScrapeProgress { Done = d, Total = work.Count, Found = found, Current = g.Title });
                }
            });
            await Task.WhenAll(tasks);
        }

        public static async Task<bool> ScrapeOneAsync(Game g, string forcedName, CancellationToken cancel)
        {
            if (Store.GetBool("useScreenScraper", false) && HasScreenScraperAccount())
            {
                if (await TryScreenScraperAsync(g, cancel)) return true;
            }
            return await TryLibretroAsync(g, forcedName, cancel);
        }

        public static async Task<List<string>> SuggestMatchesAsync(Game g, CancellationToken cancel)
        {
            var names = await LoadIndexAsync(g.ThumbSystem, cancel);
            var key = CleanName(g.Title);
            return names
                .Select(n => new { Name = n, Score = Score(key, CleanName(n)) })
                .OrderByDescending(x => x.Score)
                .Take(8)
                .Select(x => x.Name)
                .ToList();
        }

        static bool HasScreenScraperAccount()
        {
            return !string.IsNullOrWhiteSpace(Store.GetString("ssUser")) &&
                   !string.IsNullOrWhiteSpace(Store.GetString("ssPass")) &&
                   !string.IsNullOrWhiteSpace(Store.GetString("ssDevId")) &&
                   !string.IsNullOrWhiteSpace(Store.GetString("ssDevPass"));
        }

        static async Task<bool> TryLibretroAsync(Game g, string forcedName, CancellationToken cancel)
        {
            var candidates = new List<string>();
            if (!string.IsNullOrEmpty(forcedName)) candidates.Add(forcedName);
            candidates.Add(g.Title);
            candidates.Add(CleanName(g.Title));
            var index = await LoadIndexAsync(g.ThumbSystem, cancel);
            var best = BestMatch(g.Title, index);
            if (!string.IsNullOrEmpty(best)) candidates.Insert(0, best);

            var kinds = new List<string> { "Named_Boxarts" };
            if (Store.GetBool("scrapeSnaps", false)) kinds.Add("Named_Snaps");
            if (Store.GetBool("scrapeTitles", false)) kinds.Add("Named_Titles");

            foreach (var name in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                foreach (var kind in kinds)
                {
                    cancel.ThrowIfCancellationRequested();
                    var url = "https://thumbnails.libretro.com/" + Uri.EscapeDataString(g.ThumbSystem) + "/" + kind + "/" + Uri.EscapeDataString(Art.Safe(name)) + ".png";
                    var bytes = await DownloadAsync(url, cancel);
                    if (bytes == null) continue;
                    await Art.SaveBytesAsync(g, bytes);
                    g.MatchName = name;
                    return true;
                }
            }
            return false;
        }

        static async Task<bool> TryScreenScraperAsync(Game g, CancellationToken cancel)
        {
            try
            {
                var qs = "devid=" + Uri.EscapeDataString(Store.GetString("ssDevId")) +
                         "&devpassword=" + Uri.EscapeDataString(Store.GetString("ssDevPass")) +
                         "&softname=Neo360&output=json" +
                         "&ssid=" + Uri.EscapeDataString(Store.GetString("ssUser")) +
                         "&sspassword=" + Uri.EscapeDataString(Store.GetString("ssPass")) +
                         "&systemeid=" + g.ScreenScraperId +
                         "&romnom=" + Uri.EscapeDataString(g.FileName ?? g.Title);
                var json = await Http.GetStringAsync("https://www.screenscraper.fr/api2/jeuInfos.php?" + qs);
                cancel.ThrowIfCancellationRequested();
                var root = JsonObject.Parse(json);
                var response = root.GetNamedObject("response", null);
                var jeu = response?.GetNamedObject("jeu", null);
                if (jeu == null) return false;

                g.Year = ReadText(jeu, "dates");
                g.Genre = ReadText(jeu, "genres");
                g.Description = ReadText(jeu, "synopsis");

                string mediaUrl = null;
                if (jeu.ContainsKey("medias"))
                {
                    foreach (var item in jeu.GetNamedArray("medias"))
                    {
                        var media = item.GetObject();
                        var type = media.GetNamedString("type", "");
                        if (type == "box-2D" || type == "box-2d")
                        {
                            mediaUrl = media.GetNamedString("url", "");
                            break;
                        }
                    }
                }
                if (string.IsNullOrEmpty(mediaUrl)) return false;
                var bytes = await DownloadAsync(mediaUrl, cancel);
                if (bytes == null) return false;
                await Art.SaveBytesAsync(g, bytes);
                return true;
            }
            catch (OperationCanceledException) { throw; }
            catch { return false; }
        }

        static string ReadText(JsonObject jeu, string key)
        {
            try
            {
                if (!jeu.ContainsKey(key)) return "";
                var v = jeu[key];
                if (v.ValueType == JsonValueType.String) return v.GetString();
                if (v.ValueType == JsonValueType.Array)
                {
                    var arr = v.GetArray();
                    if (arr.Count == 0) return "";
                    var first = arr[0].GetObject();
                    if (first.ContainsKey("text")) return first.GetNamedString("text", "");
                    if (first.ContainsKey("nom")) return first.GetNamedString("nom", "");
                }
            }
            catch { }
            return "";
        }

        static async Task<List<string>> LoadIndexAsync(string thumbSystem, CancellationToken cancel)
        {
            if (IndexCache.TryGetValue(thumbSystem, out var cached)) return cached;
            var names = new List<string>();
            try
            {
                var url = "https://thumbnails.libretro.com/" + Uri.EscapeDataString(thumbSystem) + "/Named_Boxarts/";
                var html = await Http.GetStringAsync(url);
                cancel.ThrowIfCancellationRequested();
                foreach (Match m in Regex.Matches(html, "href=\"([^\"]+\\.png)\"", RegexOptions.IgnoreCase))
                {
                    var file = Uri.UnescapeDataString(m.Groups[1].Value);
                    if (file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                        names.Add(file.Substring(0, file.Length - 4));
                }
            }
            catch { }
            IndexCache[thumbSystem] = names;
            return names;
        }

        static string BestMatch(string title, List<string> names)
        {
            if (names == null || names.Count == 0) return null;
            var key = CleanName(title);
            string best = null;
            int bestScore = 0;
            foreach (var n in names)
            {
                int score = Score(key, CleanName(n));
                if (score > bestScore) { bestScore = score; best = n; }
            }
            return bestScore >= 60 ? best : null;
        }

        static int Score(string a, string b)
        {
            a = (a ?? "").ToLowerInvariant();
            b = (b ?? "").ToLowerInvariant();
            if (a.Length == 0 || b.Length == 0) return 0;
            if (a == b) return 100;
            if (b.Contains(a) || a.Contains(b)) return 80;
            var at = a.Split(' ');
            var bt = new HashSet<string>(b.Split(' '));
            int hit = at.Count(t => t.Length > 1 && bt.Contains(t));
            return (int)(100.0 * hit / Math.Max(at.Length, 1));
        }

        static async Task<byte[]> DownloadAsync(string url, CancellationToken cancel)
        {
            try
            {
                using (var resp = await Http.GetAsync(url, cancel))
                {
                    if (!resp.IsSuccessStatusCode) return null;
                    var bytes = await resp.Content.ReadAsByteArrayAsync();
                    return bytes != null && bytes.Length > 32 ? bytes : null;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { return null; }
        }
    }
}

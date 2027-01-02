using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lumen.Services
{
    public sealed class MediaItem
    {
        public string Id;
        public string Title;
        public string Path;
        public string Kind;
        public string Group;
        public string Logo;
        public string TvgId;
    }

    public sealed class IptvChannel
    {
        public string Name;
        public string Url;
        public string Group;
        public string Logo;
        public string TvgId;
    }

    public sealed class EpgProgram
    {
        public string ChannelId;
        public string Title;
        public string Start;
        public string Stop;
    }

    public static class MediaCatalog
    {
        public static readonly string[] VideoExt = { ".mp4", ".mkv", ".avi", ".mov", ".webm", ".ts", ".m4v" };
        public static readonly string[] AudioExt = { ".mp3", ".flac", ".aac", ".ogg", ".wav" };

        public static string KindOf(string fileName, string path)
        {
            var ext = Catalog.NormalizeExt(fileName);
            var full = ((path ?? "") + " " + (fileName ?? "")).ToLowerInvariant();
            if (AudioExt.Contains(ext)) return "music";
            if (!VideoExt.Contains(ext)) return null;
            if (Catalog.HintMatch(full, "movie") || Catalog.HintMatch(full, "movies") || Catalog.HintMatch(full, "film") || Catalog.HintMatch(full, "films"))
                return "movie";
            if (Catalog.HintMatch(full, "tv") || Catalog.HintMatch(full, "show") || Catalog.HintMatch(full, "shows") || Catalog.HintMatch(full, "series") || Catalog.HintMatch(full, "episode"))
                return "tv";
            return "movie";
        }

        public static List<string> Categories()
        {
            return VideoCategories();
        }

        public static List<string> VideoCategories()
        {
            return new List<string> { "movie", "tv", "iptv", "recent" };
        }

        public static List<string> MusicCategories()
        {
            return new List<string> { "songs", "queue", "recent" };
        }

        public static string CategoryLabel(string id)
        {
            switch (id)
            {
                case "tv": return "TV/Videos";
                case "music": return "Music";
                case "songs": return "Songs";
                case "queue": return "Queue";
                case "iptv": return "IPTV";
                case "recent": return "Recently Watched";
                default: return "Movies";
            }
        }

        public static List<IptvChannel> ParseM3u(string text, string baseUrl)
        {
            var list = new List<IptvChannel>();
            if (string.IsNullOrWhiteSpace(text)) return list;
            IptvChannel pending = null;
            foreach (var raw in text.Replace("\r", "").Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#EXTM3U")) continue;
                if (line.StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase))
                {
                    pending = new IptvChannel
                    {
                        Name = AfterComma(line),
                        Group = Attr(line, "group-title"),
                        Logo = Attr(line, "tvg-logo"),
                        TvgId = Attr(line, "tvg-id")
                    };
                    if (string.IsNullOrWhiteSpace(pending.Group)) pending.Group = "Channels";
                    if (string.IsNullOrWhiteSpace(pending.Name)) pending.Name = "Channel";
                    continue;
                }
                if (line.StartsWith("#")) continue;
                var channel = pending ?? new IptvChannel { Name = line, Group = "Channels" };
                channel.Url = ResolveUrl(baseUrl, line);
                list.Add(channel);
                pending = null;
            }
            return list;
        }

        public static List<EpgProgram> ParseXmltv(string xml)
        {
            var list = new List<EpgProgram>();
            if (string.IsNullOrWhiteSpace(xml)) return list;
            foreach (Match m in Regex.Matches(xml, "<programme\\b([^>]*)>(.*?)</programme>", RegexOptions.Singleline | RegexOptions.IgnoreCase))
            {
                var attrs = m.Groups[1].Value;
                var body = m.Groups[2].Value;
                var title = Regex.Match(body, "<title\\b[^>]*>(.*?)</title>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                list.Add(new EpgProgram
                {
                    ChannelId = Attr(attrs, "channel"),
                    Start = Attr(attrs, "start"),
                    Stop = Attr(attrs, "stop"),
                    Title = title.Success ? Decode(title.Groups[1].Value.Trim()) : ""
                });
            }
            return list;
        }

        public static string NowPlaying(IList<EpgProgram> programs, string channelId, string stamp)
        {
            if (programs == null || string.IsNullOrEmpty(channelId)) return "";
            foreach (var p in programs)
            {
                if (!string.Equals(p.ChannelId, channelId, StringComparison.OrdinalIgnoreCase)) continue;
                if (string.CompareOrdinal(p.Start, stamp) <= 0 && (string.IsNullOrEmpty(p.Stop) || string.CompareOrdinal(stamp, p.Stop) < 0))
                    return p.Title;
            }
            return "";
        }

        public static double ResumePosition(double saved, double duration)
        {
            if (saved < 5) return 0;
            if (duration > 0 && saved > duration - 8) return 0;
            return saved;
        }

        public static string SidecarSubtitle(string mediaPath)
        {
            if (string.IsNullOrEmpty(mediaPath)) return null;
            return Path.ChangeExtension(mediaPath, ".srt");
        }

        static string AfterComma(string line)
        {
            int i = line.LastIndexOf(',');
            return i >= 0 && i < line.Length - 1 ? line.Substring(i + 1).Trim() : "";
        }

        static string Attr(string line, string name)
        {
            var m = Regex.Match(line ?? "", name + "=\"([^\"]*)\"", RegexOptions.IgnoreCase);
            return m.Success ? Decode(m.Groups[1].Value) : "";
        }

        static string Decode(string s)
        {
            return (s ?? "").Replace("&amp;", "&").Replace("&quot;", "\"").Replace("&lt;", "<").Replace("&gt;", ">");
        }

        public static string ResolveUrl(string baseUrl, string entry)
        {
            if (string.IsNullOrWhiteSpace(entry)) return entry;
            if (entry.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                entry.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                entry.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                return entry;
            if (entry.Length >= 2 && entry[1] == ':') return entry;
            if (entry.StartsWith("\\\\")) return entry;
            if (string.IsNullOrWhiteSpace(baseUrl)) return entry;
            try
            {
                if (baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    return new Uri(new Uri(baseUrl), entry).ToString();
            }
            catch { }
            var dir = baseUrl;
            if (!dir.EndsWith("\\") && !dir.EndsWith("/"))
            {
                int slash = Math.Max(dir.LastIndexOf('\\'), dir.LastIndexOf('/'));
                dir = slash >= 0 ? dir.Substring(0, slash + 1) : "";
            }
            return dir + entry.Replace('/', '\\');
        }
    }
}

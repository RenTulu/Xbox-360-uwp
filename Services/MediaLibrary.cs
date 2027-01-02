using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Search;

namespace Lumen.Services
{
    public static class MediaLibrary
    {
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };

        public static async Task<string> SaveMediaFoldersAsync(IEnumerable<Library.BrowseEntry> selected)
        {
            int added = 0;
            foreach (var item in selected)
            {
                if (item?.Folder == null || string.IsNullOrEmpty(item.Path)) continue;
                var paths = Store.GetList("mediaFolderPaths");
                if (!paths.Any(p => string.Equals(p, item.Path, StringComparison.OrdinalIgnoreCase)))
                {
                    paths.Add(item.Path);
                    Store.SetList("mediaFolderPaths", paths);
                    added++;
                }
            }
            await Task.CompletedTask;
            return added == 0 ? "Those media folders are already added." : null;
        }

        public static async Task<List<MediaItem>> ScanAsync(CancellationToken cancel)
        {
            var items = new List<MediaItem>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var exts = MediaCatalog.VideoExt.Concat(MediaCatalog.AudioExt).ToList();
            foreach (var path in Store.GetList("mediaFolderPaths"))
            {
                cancel.ThrowIfCancellationRequested();
                try
                {
                    var folder = await StorageFolder.GetFolderFromPathAsync(path);
                    var opts = new QueryOptions(CommonFileQuery.OrderByName, exts) { FolderDepth = FolderDepth.Deep };
                    var files = await folder.CreateFileQueryWithOptions(opts).GetFilesAsync();
                    foreach (var file in files)
                    {
                        cancel.ThrowIfCancellationRequested();
                        var kind = MediaCatalog.KindOf(file.Name, file.Path ?? file.Name);
                        if (kind == null) continue;
                        var id = kind + "|" + (file.Path ?? file.Name);
                        if (!seen.Add(id)) continue;
                        items.Add(new MediaItem
                        {
                            Id = id,
                            Title = Path.GetFileNameWithoutExtension(file.Name),
                            Path = file.Path,
                            Kind = kind,
                            Group = kind
                        });
                    }
                }
                catch { }
            }
            return items.OrderBy(i => i.Title).ToList();
        }

        public static async Task<string> LoadPlaylistTextAsync(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) return "";
            if (source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return await Http.GetStringAsync(source);
            var file = await StorageFile.GetFileFromPathAsync(source);
            return await FileIO.ReadTextAsync(file);
        }

        public static void RememberWatch(string id, double seconds)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            Store.SetList("mediaRecent", Catalog.TouchRecent(Store.GetList("mediaRecent"), id));
            Store.SetString("resume." + id, Math.Max(0, seconds).ToString("0.###"));
        }

        public static double SavedPosition(string id)
        {
            double value;
            return double.TryParse(Store.GetString("resume." + id), out value) ? value : 0;
        }

        public static bool IsFavorite(string id) => Store.GetList("iptvFav").Contains(id);

        public static void ToggleFavorite(string id)
        {
            Store.SetList("iptvFav", Catalog.TogglePin(Store.GetList("iptvFav"), id));
        }
    }
}

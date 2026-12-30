using System;
using System.IO;
using System.Threading.Tasks;
using Lumen.Models;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI.Xaml.Media.Imaging;

namespace Lumen.Services
{
    public static class Art
    {
        public static string Safe(string s)
        {
            if (string.IsNullOrEmpty(s)) return "game";
            foreach (var c in "&*/:`<>?\\|\"") s = s.Replace(c, '_');
            return s;
        }

        public static string CacheName(Game g) => Safe(g.SystemId + "_" + g.Title) + ".png";

        public static async Task<StorageFolder> CacheFolderAsync()
        {
            return await ApplicationData.Current.LocalFolder.CreateFolderAsync("art", CreationCollisionOption.OpenIfExists);
        }

        public static async Task<bool> LoadAsync(Game g)
        {
            try
            {
                var local = await TrySidecarAsync(g);
                if (local != null)
                {
                    g.Art = await FromFileAsync(local);
                    return g.Art != null;
                }

                var dir = await CacheFolderAsync();
                var cached = await dir.TryGetItemAsync(CacheName(g)) as StorageFile;
                if (cached != null)
                {
                    g.Art = await FromFileAsync(cached);
                    return g.Art != null;
                }
            }
            catch { }
            g.Art = null;
            return false;
        }

        static async Task<StorageFile> TrySidecarAsync(Game g)
        {
            if (g.File == null) return null;
            try
            {
                var folder = await g.File.GetParentAsync();
                if (folder == null) return null;
                var stem = Path.GetFileNameWithoutExtension(g.File.Name);
                foreach (var name in new[] { stem + ".png", stem + ".jpg", stem + ".jpeg", g.Title + ".png" })
                {
                    var item = await folder.TryGetItemAsync(name) as StorageFile;
                    if (item != null) return item;
                }
                foreach (var media in new[] { "media", "covers", "boxart", "images" })
                {
                    var sub = await folder.TryGetItemAsync(media) as StorageFolder;
                    if (sub == null) continue;
                    foreach (var name in new[] { stem + ".png", stem + ".jpg", g.Title + ".png" })
                    {
                        var item = await sub.TryGetItemAsync(name) as StorageFile;
                        if (item != null) return item;
                    }
                }
            }
            catch { }
            return null;
        }

        public static async Task<BitmapImage> FromFileAsync(StorageFile file)
        {
            var bmp = new BitmapImage();
            using (var stream = await file.OpenReadAsync())
                await bmp.SetSourceAsync(stream);
            return bmp;
        }

        public static async Task SaveBytesAsync(Game g, byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return;
            if (Store.GetBool("artBesideGames", false) && g.File != null)
            {
                try
                {
                    var folder = await g.File.GetParentAsync();
                    var dest = await folder.CreateFileAsync(Path.GetFileNameWithoutExtension(g.File.Name) + ".png", CreationCollisionOption.ReplaceExisting);
                    await FileIO.WriteBytesAsync(dest, bytes);
                    return;
                }
                catch { }
            }
            var dir = await CacheFolderAsync();
            var file = await dir.CreateFileAsync(CacheName(g), CreationCollisionOption.ReplaceExisting);
            await FileIO.WriteBytesAsync(file, bytes);
        }
    }
}

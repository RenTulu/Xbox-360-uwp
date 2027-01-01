using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Lumen.Models;
using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.Storage.Pickers;
using Windows.Storage.Search;
using Windows.UI.Core;
using Windows.UI.Xaml;

namespace Lumen.Services
{
    public static class Library
    {
        public static readonly SystemInfo[] Systems = Catalog.Systems.Select(s => new SystemInfo
        {
            Id = s.Id,
            Name = s.Name,
            ThumbSystem = s.ThumbSystem,
            ScreenScraperId = s.ScreenScraperId,
            DefaultCore = s.DefaultCore,
            Extensions = s.Extensions,
            FolderHints = s.FolderHints,
            DefaultMode = s.DefaultMode,
            StandaloneName = s.StandaloneName,
            StandaloneProtocol = s.StandaloneProtocol,
            StandaloneExe = s.StandaloneExe,
            LaunchNote = s.LaunchNote
        }).ToArray();

        public static SystemInfo FindSystem(string id) => Systems.FirstOrDefault(s => s.Id == id);

        public sealed class BrowseEntry
        {
            public string Name { get; set; }
            public string Path { get; set; }
            public StorageFolder Folder { get; set; }
        }

        public static async Task<List<BrowseEntry>> ListRootsAsync()
        {
            var roots = new List<BrowseEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool denied = false;

            void Add(string name, StorageFolder folder)
            {
                if (folder == null) return;
                var path = string.IsNullOrEmpty(folder.Path) ? name : folder.Path;
                if (!seen.Add(path)) return;
                roots.Add(new BrowseEntry { Name = name, Path = path, Folder = folder });
            }

            Add("LocalState", ApplicationData.Current.LocalFolder);

            try
            {
                foreach (var device in await KnownFolders.RemovableDevices.GetFoldersAsync())
                {
                    Add(string.IsNullOrEmpty(device.Path) ? device.Name : device.Path, device);
                    try
                    {
                        foreach (var child in await device.GetFoldersAsync())
                            Add(string.IsNullOrEmpty(child.Path) ? child.Name : child.Path, child);
                    }
                    catch { }
                }
            }
            catch (Exception)
            {
                denied = true;
            }

            for (char letter = 'D'; letter <= 'Z'; letter++)
            {
                var path = letter + ":\\";
                try
                {
                    Add(path, await StorageFolder.GetFolderFromPathAsync(path));
                }
                catch (UnauthorizedAccessException) { denied = true; }
                catch { }
            }

            foreach (var extra in new[] { @"D:\DevelopmentFiles", @"E:\DevelopmentFiles", @"S:\DevelopmentFiles" })
            {
                try { Add("DevelopmentFiles  " + extra, await StorageFolder.GetFolderFromPathAsync(extra)); }
                catch (UnauthorizedAccessException) { denied = true; }
                catch { }
            }

            if (denied && roots.Count <= 1)
                roots.Insert(0, new BrowseEntry { Name = "Direct drive access was denied. USB and LocalState are still listed.", Path = "", Folder = null });
            else if (denied)
                roots.Insert(0, new BrowseEntry { Name = "Some drives were denied. Listed drives can still be opened.", Path = "", Folder = null });

            return roots;
        }

        public static async Task<List<BrowseEntry>> ListChildrenAsync(StorageFolder folder)
        {
            var list = new List<BrowseEntry>();
            foreach (var child in await folder.GetFoldersAsync())
            {
                list.Add(new BrowseEntry
                {
                    Name = child.Name,
                    Path = string.IsNullOrEmpty(child.Path) ? child.Name : child.Path,
                    Folder = child
                });
            }
            return list.OrderBy(x => x.Name).ToList();
        }

        public static async Task<string> SaveSelectedFoldersAsync(IEnumerable<BrowseEntry> selected)
        {
            int added = 0;
            foreach (var item in selected)
            {
                if (item?.Folder == null || string.IsNullOrEmpty(item.Path)) continue;
                var paths = Store.GetList("folderPaths");
                if (!paths.Any(p => string.Equals(p, item.Path, StringComparison.OrdinalIgnoreCase)))
                {
                    paths.Add(item.Path);
                    Store.SetList("folderPaths", paths);
                    added++;
                }
                try { await RememberFolderAsync(item.Folder); } catch { }
            }
            if (added == 0) return "Those folders are already in the library.";
            return null;
        }

        public static async Task<string> PickFolderAsync()
        {
            try
            {
                var folder = await PickFolderOnUiAsync();
                if (folder == null) return "No folder was selected.";
                var added = await RememberFolderAsync(folder);
                return added ? null : "That folder is already in the library.";
            }
            catch (Exception ex)
            {
                return "Could not add that folder: " + ex.Message;
            }
        }

        static async Task<StorageFolder> PickFolderOnUiAsync()
        {
            var dispatcher = Window.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.HasThreadAccess)
            {
                StorageFolder picked = null;
                Exception error = null;
                var done = new TaskCompletionSource<bool>();
                await dispatcher.RunAsync(CoreDispatcherPriority.Normal, async () =>
                {
                    try { picked = await ShowFolderPickerAsync(); }
                    catch (Exception ex) { error = ex; }
                    done.TrySetResult(true);
                });
                await done.Task;
                if (error != null) throw error;
                return picked;
            }
            return await ShowFolderPickerAsync();
        }

        static async Task<StorageFolder> ShowFolderPickerAsync()
        {
            var picker = new FolderPicker
            {
                SuggestedStartLocation = PickerLocationId.ComputerFolder,
                ViewMode = PickerViewMode.List
            };
            picker.FileTypeFilter.Add("*");
            return await picker.PickSingleFolderAsync();
        }

        public static async Task<string> AddRemovableAsync()
        {
            try
            {
                IReadOnlyList<StorageFolder> devices;
                try
                {
                    devices = await KnownFolders.RemovableDevices.GetFoldersAsync();
                }
                catch (UnauthorizedAccessException)
                {
                    return "USB access was denied. Check that removable storage is allowed for Neo360.";
                }

                var roots = new List<StorageFolder>();
                foreach (var device in devices)
                {
                    roots.Add(device);
                    try
                    {
                        foreach (var child in await device.GetFoldersAsync())
                        {
                            if (LooksLikeDriveRoot(child)) roots.Add(child);
                        }
                    }
                    catch { }
                }

                if (roots.Count == 0)
                    return "No USB drive was found. Plug in a drive, then choose Scan USB again.";

                int added = 0;
                foreach (var folder in roots)
                {
                    if (await RememberFolderAsync(folder)) added++;
                }
                if (added == 0) return "The USB drive is already in the library.";
                return null;
            }
            catch (Exception ex)
            {
                return "Could not scan USB: " + ex.Message;
            }
        }

        static bool LooksLikeDriveRoot(StorageFolder folder)
        {
            var path = folder.Path ?? "";
            var name = folder.Name ?? "";
            if (path.Length >= 2 && path[1] == ':') return true;
            if (name.Length >= 2 && name[1] == ':') return true;
            return name.Equals("D", StringComparison.OrdinalIgnoreCase) || name.Equals("E", StringComparison.OrdinalIgnoreCase);
        }

        static async Task<bool> RememberFolderAsync(StorageFolder folder)
        {
            var tokens = Store.GetList("folders");
            foreach (var t in tokens)
            {
                try
                {
                    var existing = await StorageApplicationPermissions.FutureAccessList.GetFolderAsync(t);
                    if (existing.IsEqual(folder)) return false;
                    if (!string.IsNullOrEmpty(existing.Path) && !string.IsNullOrEmpty(folder.Path) &&
                        string.Equals(existing.Path, folder.Path, StringComparison.OrdinalIgnoreCase))
                        return false;
                }
                catch { }
            }
            tokens.Add(StorageApplicationPermissions.FutureAccessList.Add(folder));
            Store.SetList("folders", tokens);
            return true;
        }

        public static async Task RemoveFolderAsync(string token)
        {
            var paths = Store.GetList("folderPaths");
            paths.RemoveAll(p => string.Equals(p, token, StringComparison.OrdinalIgnoreCase));
            Store.SetList("folderPaths", paths);
            var tokens = Store.GetList("folders");
            if (tokens.Remove(token))
            {
                Store.SetList("folders", tokens);
                try { StorageApplicationPermissions.FutureAccessList.Remove(token); } catch { }
            }
            await Task.CompletedTask;
        }

        public static async Task<List<KeyValuePair<string, string>>> ListFoldersAsync()
        {
            var list = new List<KeyValuePair<string, string>>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in Store.GetList("folderPaths"))
            {
                if (seen.Add(path)) list.Add(new KeyValuePair<string, string>(path, path));
            }
            foreach (var t in Store.GetList("folders"))
            {
                try
                {
                    var f = await StorageApplicationPermissions.FutureAccessList.GetFolderAsync(t);
                    var label = !string.IsNullOrEmpty(f.Path) ? f.Path : (string.IsNullOrEmpty(f.DisplayName) ? f.Name : f.DisplayName);
                    if (seen.Add(label)) list.Add(new KeyValuePair<string, string>(t, label));
                }
                catch
                {
                    list.Add(new KeyValuePair<string, string>(t, "missing folder"));
                }
            }
            return list;
        }

        public static async Task<StorageFolder> OpenSavedFolderAsync(string key)
        {
            try { return await StorageFolder.GetFolderFromPathAsync(key); }
            catch { }
            try { return await StorageApplicationPermissions.FutureAccessList.GetFolderAsync(key); }
            catch { return null; }
        }

        public static async Task<List<Game>> ScanAsync(IProgress<string> progress, CancellationToken cancel)
        {
            var games = new List<Game>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var exts = Systems.SelectMany(s => s.Extensions).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var opts = new QueryOptions(CommonFileQuery.OrderByName, exts) { FolderDepth = FolderDepth.Deep };
                var keys = new List<string>();
                keys.AddRange(Store.GetList("folderPaths"));
                keys.AddRange(Store.GetList("folders"));
                int index = 0;
                foreach (var t in keys)
                {
                    cancel.ThrowIfCancellationRequested();
                    index++;
                    try
                    {
                        var folder = await OpenSavedFolderAsync(t);
                        if (folder == null) throw new InvalidOperationException("Folder is no longer available: " + t);
                        progress?.Report("Scanning " + index + " / " + keys.Count + "  " + (folder.Path ?? folder.Name));
                        var files = await folder.CreateFileQueryWithOptions(opts).GetFilesAsync();
                        foreach (var f in files)
                        {
                            cancel.ThrowIfCancellationRequested();
                            var sys = Detect(f);
                            if (sys == null) continue;
                            var id = sys.Id + "|" + (string.IsNullOrEmpty(f.Path) ? f.Name : f.Path);
                            if (!seen.Add(id)) continue;
                            games.Add(new Game
                            {
                                Id = id,
                                Title = Path.GetFileNameWithoutExtension(f.Name),
                                FileName = f.Name,
                                SystemId = sys.Id,
                                SystemName = sys.Name,
                                ThumbSystem = sys.ThumbSystem,
                                ScreenScraperId = sys.ScreenScraperId,
                                Path = f.Path,
                                File = f,
                                Pinned = Store.IsPinned(id)
                            });
                            if (games.Count % 8 == 0)
                                progress?.Report(games.Count + " games found  ·  " + sys.Name);
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        progress?.Report("Could not scan a folder: " + ex.Message);
                    }
                }
            return games.OrderBy(g => g.SystemName).ThenBy(g => g.Title).ToList();
        }

        static SystemInfo Detect(StorageFile file)
        {
            var id = Catalog.DetectId(file.Name, file.Path ?? file.Name);
            return id == null ? null : FindSystem(id);
        }
    }
}

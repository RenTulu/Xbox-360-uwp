using Windows.Storage;
using Windows.UI.Xaml.Media.Imaging;

namespace Lumen.Models
{
    public sealed class Game
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string FileName { get; set; }
        public string SystemId { get; set; }
        public string SystemName { get; set; }
        public string ThumbSystem { get; set; }
        public int ScreenScraperId { get; set; }
        public string Path { get; set; }
        public StorageFile File { get; set; }
        public BitmapImage Art { get; set; }
        public string Description { get; set; }
        public string Year { get; set; }
        public string Genre { get; set; }
        public string MatchName { get; set; }
        public bool Pinned { get; set; }
    }

    public sealed class SystemInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string ThumbSystem { get; set; }
        public int ScreenScraperId { get; set; }
        public string[] Extensions { get; set; }
        public string[] FolderHints { get; set; }
        public string DefaultCore { get; set; }
        public string DefaultMode { get; set; }
        public string StandaloneName { get; set; }
        public string StandaloneProtocol { get; set; }
        public string StandaloneExe { get; set; }
        public string LaunchNote { get; set; }
    }

    public sealed class AppShortcut
    {
        public string Name { get; set; }
        public string Protocol { get; set; }
        public string PackageFamilyName { get; set; }
    }
}

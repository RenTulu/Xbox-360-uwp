using System;
using System.Threading.Tasks;
using Lumen.Models;
using Windows.System;

namespace Lumen.Services
{
    public static class Launch
    {
        public static async Task<string> LaunchGameAsync(Game g)
        {
            if (g?.File == null) return "That game file is no longer available.";

            var mode = Emulators.Mode(g.SystemId);
            if (mode == "file")
                return await LaunchFileAsync(g);

            var retro = await LaunchRetroArchAsync(g);
            if (retro == null) return null;

            var fileFallback = await LaunchFileAsync(g);
            if (fileFallback == null) return null;
            return retro;
        }

        static async Task<string> LaunchRetroArchAsync(Game g)
        {
            var path = g.File.Path;
            if (string.IsNullOrEmpty(path))
                return "This game has no file path RetroArch can open. Set a package family name and use file launch for this system.";

            var core = Emulators.GetCore(g.SystemId);
            if (string.IsNullOrEmpty(core))
                return "No RetroArch core is set for " + g.SystemName + ". Choose one in settings.";

            if (!core.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                core += ".dll";

            var cmd = "retroarch -L cores\\" + core + " \"" + path + "\"";
            var uri = new Uri("retroarch:?cmd=" + Uri.EscapeDataString(cmd) + "&launchOnExit=" + Uri.EscapeDataString("neo360:"));
            try
            {
                try
                {
                    var status = await Launcher.QueryUriSupportAsync(uri, LaunchQuerySupportType.Uri);
                    if (status == LaunchQuerySupportStatus.NotSupported || status == LaunchQuerySupportStatus.Unknown)
                    {
                        // Still try the launch. Some Xbox builds report support poorly.
                    }
                }
                catch { }

                var ok = await Launcher.LaunchUriAsync(uri);
                if (!ok) return "RetroArch did not start. Install RetroArch UWP, or switch this system to file launch in settings.";
                Store.TouchRecent(g.Id);
                return null;
            }
            catch (Exception ex)
            {
                return "Could not launch RetroArch: " + ex.Message;
            }
        }

        static async Task<string> LaunchFileAsync(Game g)
        {
            var pfn = Emulators.GetPackage(g.SystemId);
            try
            {
                if (string.IsNullOrEmpty(pfn))
                {
                    var handlers = await Launcher.FindFileHandlersAsync(g.File.FileType);
                    if (handlers == null || handlers.Count == 0)
                        return "No installed emulator can open " + g.File.FileType + " files. Install one, or set a package family name in settings.";
                    pfn = handlers[0].PackageFamilyName;
                }

                var ok = await Launcher.LaunchFileAsync(g.File, new LauncherOptions { TargetApplicationPackageFamilyName = pfn });
                if (!ok) return "The emulator refused to open " + g.Title + ". Check the package family name in settings.";
                Store.TouchRecent(g.Id);
                return null;
            }
            catch (Exception ex)
            {
                return "Could not launch the emulator: " + ex.Message;
            }
        }

        public static async Task<string> LaunchAppAsync(AppShortcut app)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(app.Protocol))
                {
                    var uri = new Uri(app.Protocol.Contains(":") ? app.Protocol : app.Protocol + ":");
                    var ok = await Launcher.LaunchUriAsync(uri);
                    return ok ? null : app.Name + " did not start. Is it installed?";
                }
                if (!string.IsNullOrWhiteSpace(app.PackageFamilyName))
                {
                    return "Set a protocol for " + app.Name + ". A package family name alone cannot start an app without a file.";
                }
                return app.Name + " has no protocol or package family name.";
            }
            catch (Exception ex)
            {
                return "Could not launch " + app.Name + ": " + ex.Message;
            }
        }
    }
}

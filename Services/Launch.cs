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
            if (mode != "retroarch")
                return await LaunchStandaloneAsync(g);

            var retro = await LaunchRetroArchAsync(g);
            if (retro == null) return null;
            return retro;
        }

        static async Task<string> LaunchStandaloneAsync(Game g)
        {
            var sys = Library.FindSystem(g.SystemId);
            if (sys == null || string.IsNullOrEmpty(sys.StandaloneProtocol))
                return "No standalone emulator is configured for " + g.SystemName + ".";

            var path = g.File.Path;
            if (string.IsNullOrEmpty(path))
                return "This game has no file path the emulator can open.";

            string uriText;
            if (sys.Id == "switch")
            {
                uriText = "jadyx:?game=" + Uri.EscapeDataString(path) + "&launchOnExit=" + Uri.EscapeDataString("neo360:");
            }
            else
            {
                // RetroPass standalone form: protocol:?cmd=exe "path"&launchOnExit=frontend:
                var cmd = sys.StandaloneExe + " \"" + path + "\"";
                uriText = sys.StandaloneProtocol + ":?cmd=" + Uri.EscapeDataString(cmd) + "&launchOnExit=" + Uri.EscapeDataString("neo360:");
            }

            var launched = await TryUriAsync(uriText);
            if (launched)
            {
                Store.TouchRecent(g.Id);
                return null;
            }

            if (sys.Id == "switch")
            {
                var opened = await TryOpenJadyxAsync();
                if (opened)
                {
                    Store.TouchRecent(g.Id);
                    return "Jadyx opened, but this build did not start the game from the link. Pick the game inside Eden. Switch emulation needs an Xbox Series X|S and your own keys and firmware.";
                }
                return "Jadyx is not installed. Install the Eden Xbox port, or set its package family name in settings.";
            }

            if (sys.Id == "ps2")
                return "XBSX2 is not installed. Install XBSX2, the PS2 emulator for Xbox Dev Mode, then try again.";

            return sys.StandaloneName + " is not installed, or it did not accept the launch link.";
        }

        static async Task<bool> TryUriAsync(string uriText)
        {
            try
            {
                var uri = new Uri(uriText);
                try
                {
                    var status = await Launcher.QueryUriSupportAsync(uri, LaunchQuerySupportType.Uri);
                    if (status == LaunchQuerySupportStatus.NotSupported || status == LaunchQuerySupportStatus.AppUnavailable || status == LaunchQuerySupportStatus.AppNotInstalled)
                        return false;
                }
                catch { }
                return await Launcher.LaunchUriAsync(uri);
            }
            catch { return false; }
        }

        static async Task<bool> TryOpenJadyxAsync()
        {
            if (await TryUriAsync("jadyx:")) return true;
            var pfn = Emulators.GetPackage("switch");
            if (string.IsNullOrWhiteSpace(pfn)) return false;
            try
            {
                return await Launcher.LaunchUriAsync(new Uri("jadyx:"), new LauncherOptions { TargetApplicationPackageFamilyName = pfn });
            }
            catch { return false; }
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
                var ok = await Launcher.LaunchUriAsync(uri);
                if (!ok) return "RetroArch did not start. Install RetroArch UWP, or switch this system to another emulator in settings.";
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
                    return "Set a protocol for " + app.Name + ". A package family name alone cannot start an app without a file.";
                return app.Name + " has no protocol or package family name.";
            }
            catch (Exception ex)
            {
                return "Could not launch " + app.Name + ": " + ex.Message;
            }
        }
    }
}

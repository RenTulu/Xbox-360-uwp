using System;
using System.Collections.Generic;
using System.Linq;
using Lumen.Models;
using Windows.Storage;

namespace Lumen.Services
{
    public static class Emulators
    {
        public static string GetPackage(string systemId) => Store.GetString("emu." + systemId);

        public static void SetPackage(string systemId, string pfn) => Store.SetString("emu." + systemId, pfn);

        public static string GetCore(string systemId)
        {
            var saved = Store.GetString("core." + systemId);
            if (!string.IsNullOrEmpty(saved)) return saved;
            return Library.FindSystem(systemId)?.DefaultCore ?? "";
        }

        public static void SetCore(string systemId, string core) => Store.SetString("core." + systemId, core);

        public static string Mode(string systemId)
        {
            var fallback = Library.FindSystem(systemId)?.DefaultMode ?? "retroarch";
            var mode = Store.GetString("mode." + systemId, fallback);
            return string.IsNullOrEmpty(mode) ? fallback : mode;
        }

        public static void SetMode(string systemId, string mode) => Store.SetString("mode." + systemId, mode);

        public static void Clear()
        {
            foreach (var s in Library.Systems)
            {
                ApplicationData.Current.LocalSettings.Values.Remove("emu." + s.Id);
                ApplicationData.Current.LocalSettings.Values.Remove("core." + s.Id);
                ApplicationData.Current.LocalSettings.Values.Remove("mode." + s.Id);
            }
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Lumen.Models;

namespace Lumen.Services
{
    public static class Apps
    {
        public static List<AppShortcut> Load()
        {
            var list = new List<AppShortcut>();
            foreach (var line in Store.GetList("apps"))
            {
                var p = line.Split('|');
                if (p.Length < 1 || string.IsNullOrWhiteSpace(p[0])) continue;
                list.Add(new AppShortcut
                {
                    Name = p[0],
                    Protocol = p.Length > 1 ? p[1] : "",
                    PackageFamilyName = p.Length > 2 ? p[2] : ""
                });
            }
            if (list.Count == 0)
            {
                list.Add(new AppShortcut { Name = "RetroArch", Protocol = "retroarch:", PackageFamilyName = "" });
                list.Add(new AppShortcut { Name = "XBSX2", Protocol = "xbsx2:", PackageFamilyName = "" });
                list.Add(new AppShortcut { Name = "Jadyx", Protocol = "jadyx:", PackageFamilyName = "" });
                list.Add(new AppShortcut { Name = "Dolphin", Protocol = "dolphin:", PackageFamilyName = "" });
                list.Add(new AppShortcut { Name = "PPSSPP", Protocol = "ppsspp:", PackageFamilyName = "" });
                list.Add(new AppShortcut { Name = "DuckStation", Protocol = "duckstation:", PackageFamilyName = "" });
            }
            return list;
        }

        public static void Save(IEnumerable<AppShortcut> apps)
        {
            Store.SetList("apps", apps.Select(a => (a.Name ?? "") + "|" + (a.Protocol ?? "") + "|" + (a.PackageFamilyName ?? "")));
        }
    }
}

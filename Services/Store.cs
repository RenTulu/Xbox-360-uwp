using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Foundation.Collections;
using Windows.Storage;

namespace Lumen.Services
{
    public static class Store
    {
        static IPropertySet Values => ApplicationData.Current.LocalSettings.Values;

        public static bool GetBool(string key, bool fallback)
        {
            return Values.ContainsKey(key) ? (bool)Values[key] : fallback;
        }

        public static void SetBool(string key, bool value) => Values[key] = value;

        public static string GetString(string key, string fallback = "")
        {
            return Values.ContainsKey(key) ? (Values[key] as string ?? fallback) : fallback;
        }

        public static void SetString(string key, string value) => Values[key] = value ?? "";

        public static List<string> GetList(string key)
        {
            var s = GetString(key);
            return string.IsNullOrEmpty(s) ? new List<string>() : s.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        public static void SetList(string key, IEnumerable<string> items)
        {
            SetString(key, string.Join("\n", items.Where(x => !string.IsNullOrWhiteSpace(x))));
        }

        public static void TouchRecent(string id)
        {
            var list = GetList("recent");
            list.Remove(id);
            list.Insert(0, id);
            if (list.Count > 24) list = list.Take(24).ToList();
            SetList("recent", list);
        }

        public static bool IsPinned(string id) => GetList("pins").Contains(id);

        public static void TogglePin(string id)
        {
            var list = GetList("pins");
            if (list.Contains(id)) list.Remove(id);
            else list.Insert(0, id);
            SetList("pins", list);
        }
    }
}

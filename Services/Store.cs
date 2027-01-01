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
            return Catalog.SplitList(s);
        }

        public static void SetList(string key, IEnumerable<string> items)
        {
            SetString(key, Catalog.JoinList(items));
        }

        public static void TouchRecent(string id)
        {
            SetList("recent", Catalog.TouchRecent(GetList("recent"), id));
        }

        public static bool IsPinned(string id) => GetList("pins").Contains(id);

        public static void TogglePin(string id)
        {
            SetList("pins", Catalog.TogglePin(GetList("pins"), id));
        }
    }
}

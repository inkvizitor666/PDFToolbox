using System;
using System.IO;
using System.Text.Json;

namespace PdfToolbox
{
    public static class SettingsManager
    {
        private static readonly string SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PdfToolbox", "settings.json");

        private class Settings
        {
            public string Theme { get; set; } = "Light";
            public string LastFolder { get; set; } = "";
            public int PageSize { get; set; } = 100;
        }

        private static Settings _cache;
        private static bool _loaded;

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _cache = new Settings();
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var json = File.ReadAllText(SettingsPath);
                    var s = JsonSerializer.Deserialize<Settings>(json);
                    if (s != null) _cache = s;
                }
            }
            catch { }
        }

        private static void Save()
        {
            try
            {
                var dir = Path.GetDirectoryName(SettingsPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                var json = JsonSerializer.Serialize(_cache, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsPath, json);
            }
            catch { }
        }

        public static string LoadTheme()
        {
            EnsureLoaded();
            return _cache.Theme ?? "Light";
        }

        public static void SaveTheme(string theme)
        {
            EnsureLoaded();
            _cache.Theme = theme;
            Save();
        }

        public static string LoadLastFolder()
        {
            EnsureLoaded();
            return _cache.LastFolder ?? "";
        }

        public static void SaveLastFolder(string folder)
        {
            EnsureLoaded();
            _cache.LastFolder = folder;
            Save();
        }

        public static int LoadPageSize()
        {
            EnsureLoaded();
            return _cache.PageSize > 0 ? _cache.PageSize : 100;
        }

        public static void SavePageSize(int size)
        {
            EnsureLoaded();
            _cache.PageSize = size;
            Save();
        }
    }
}

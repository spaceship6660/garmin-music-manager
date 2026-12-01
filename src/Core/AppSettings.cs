using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace GarminMusicManager.Core
{
    public sealed class AppSettings
    {
        public bool PlaylistCompareOrderSensitive { get; set; }
        public List<string> IgnoredDuplicateGroups { get; set; }

        public AppSettings()
        {
            PlaylistCompareOrderSensitive = false;
            IgnoredDuplicateGroups = new List<string>();
        }
    }

    public static class AppSettingsStore
    {
        public static string DefaultPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GarminMusicManager", "settings.json");
        }

        public static AppSettings Load()
        {
            return LoadFrom(DefaultPath());
        }

        public static AppSettings LoadFrom(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return new AppSettings();
                AppSettings settings = new JavaScriptSerializer()
                    .Deserialize<AppSettings>(File.ReadAllText(path, Encoding.UTF8));
                return settings ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }

        public static void Save(AppSettings settings)
        {
            SaveTo(DefaultPath(), settings);
        }

        public static void SaveTo(string path, AppSettings settings)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, new JavaScriptSerializer().Serialize(settings),
                new UTF8Encoding(false));
        }
    }
}

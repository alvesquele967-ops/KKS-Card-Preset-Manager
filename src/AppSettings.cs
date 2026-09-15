using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace YuyeCardImporter
{
    internal sealed class AppSettings
    {
        public string SourceRoot { get; set; }
        public string GameRoot { get; set; }
        public string Category { get; set; }
        public bool IncludeArchives { get; set; }
        public bool ImportModsDisabled { get; set; }
        public bool PreserveCardFolders { get; set; }
        public bool PreserveModFolders { get; set; }
        public bool PreserveSceneFolders { get; set; }

        public AppSettings()
        {
            SourceRoot = string.Empty;
            GameRoot = string.Empty;
            Category = DateTime.Now.ToString("yyyy-MM-dd") + " 导入";
            ImportModsDisabled = true;
            PreserveCardFolders = false;
            PreserveModFolders = true;
            PreserveSceneFolders = false;
        }

        public static AppSettings Load()
        {
            AppSettings settings = new AppSettings();
            try
            {
                if (!File.Exists(SettingsPath)) return settings;
                Dictionary<string, string> values = new Dictionary<string, string>(
                    StringComparer.OrdinalIgnoreCase);
                foreach (string line in File.ReadAllLines(SettingsPath, Encoding.UTF8))
                {
                    int split = line.IndexOf('=');
                    if (split <= 0) continue;
                    values[line.Substring(0, split)] = Decode(line.Substring(split + 1));
                }
                string value;
                if (values.TryGetValue("source", out value)) settings.SourceRoot = value;
                if (values.TryGetValue("game", out value)) settings.GameRoot = value;
                if (values.TryGetValue("category", out value) && !string.IsNullOrWhiteSpace(value))
                    settings.Category = value;
                if (values.TryGetValue("archives", out value))
                    settings.IncludeArchives = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
                if (values.TryGetValue("disabledMods", out value))
                    settings.ImportModsDisabled = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
                if (values.TryGetValue("preserveCardFolders", out value))
                    settings.PreserveCardFolders = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
                if (values.TryGetValue("preserveModFolders", out value))
                    settings.PreserveModFolders = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
                if (values.TryGetValue("preserveSceneFolders", out value))
                    settings.PreserveSceneFolders = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
            }
            catch { }
            return settings;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                string[] lines =
                {
                    "source=" + Encode(SourceRoot),
                    "game=" + Encode(GameRoot),
                    "category=" + Encode(Category),
                    "archives=" + Encode(IncludeArchives ? "true" : "false"),
                    "disabledMods=" + Encode(ImportModsDisabled ? "true" : "false"),
                    "preserveCardFolders=" + Encode(PreserveCardFolders ? "true" : "false"),
                    "preserveModFolders=" + Encode(PreserveModFolders ? "true" : "false"),
                    "preserveSceneFolders=" + Encode(PreserveSceneFolders ? "true" : "false")
                };
                File.WriteAllLines(SettingsPath, lines, new UTF8Encoding(false));
            }
            catch { }
        }

        private static string SettingsPath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "YuyeCardImporter", "settings.ini");
            }
        }

        private static string Encode(string value)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? string.Empty));
        }

        private static string Decode(string value)
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(value));
        }
    }
}

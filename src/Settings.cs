using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace JpgZaehler
{
    internal sealed class AppSettings
    {
        public bool IsDarkTheme { get; set; }
        public bool IsEnglish { get; set; }
        public bool IncludeSubfolders { get; set; }
        public bool SkipReparsePoints { get; set; }
        public string CustomExtensions { get; set; }
        public List<string> RecentPaths { get; set; }

        public AppSettings()
        {
            IsDarkTheme = true;
            IsEnglish = false;
            IncludeSubfolders = true;
            SkipReparsePoints = true;
            CustomExtensions = string.Empty;
            RecentPaths = new List<string>();
        }

        private static string GetSettingsFilePath()
        {
            string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(baseDir, "JPG-Zaehler", "settings.ini");
        }

        public static AppSettings Load()
        {
            AppSettings settings = new AppSettings();
            try
            {
                string file = GetSettingsFilePath();
                if (!File.Exists(file))
                {
                    return settings;
                }

                string[] lines = File.ReadAllLines(file, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();

                    if (string.Equals(key, "Theme", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.IsDarkTheme = !string.Equals(val, "Light", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (string.Equals(key, "Language", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.IsEnglish = string.Equals(val, "en", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (string.Equals(key, "CustomExtensions", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.CustomExtensions = val;
                    }
                    else if (string.Equals(key, "IncludeSubfolders", StringComparison.OrdinalIgnoreCase))
                    {
                        bool b;
                        if (bool.TryParse(val, out b))
                        {
                            settings.IncludeSubfolders = b;
                        }
                    }
                    else if (string.Equals(key, "SkipReparsePoints", StringComparison.OrdinalIgnoreCase))
                    {
                        bool b;
                        if (bool.TryParse(val, out b))
                        {
                            settings.SkipReparsePoints = b;
                        }
                    }
                    else if (string.Equals(key, "Recent", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrEmpty(val) && Directory.Exists(val))
                        {
                            bool exists = false;
                            for (int j = 0; j < settings.RecentPaths.Count; j++)
                            {
                                if (string.Equals(settings.RecentPaths[j], val, StringComparison.OrdinalIgnoreCase))
                                {
                                    exists = true;
                                    break;
                                }
                            }
                            if (!exists && settings.RecentPaths.Count < 8)
                            {
                                settings.RecentPaths.Add(val);
                            }
                        }
                    }
                }
            }
            catch
            {
                // Ignore corrupted or inaccessible settings
            }
            return settings;
        }

        public void AddRecentPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }
            string clean = path.Trim();
            for (int i = RecentPaths.Count - 1; i >= 0; i--)
            {
                if (string.Equals(RecentPaths[i], clean, StringComparison.OrdinalIgnoreCase))
                {
                    RecentPaths.RemoveAt(i);
                }
            }
            RecentPaths.Insert(0, clean);
            while (RecentPaths.Count > 8)
            {
                RecentPaths.RemoveAt(RecentPaths.Count - 1);
            }
        }

        public void Save()
        {
            try
            {
                string file = GetSettingsFilePath();
                string dir = Path.GetDirectoryName(file);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                List<string> lines = new List<string>();
                lines.Add("Theme=" + (IsDarkTheme ? "Dark" : "Light"));
                lines.Add("Language=" + (IsEnglish ? "en" : "de"));
                lines.Add("IncludeSubfolders=" + IncludeSubfolders.ToString());
                lines.Add("SkipReparsePoints=" + SkipReparsePoints.ToString());
                lines.Add("CustomExtensions=" + (CustomExtensions ?? string.Empty));
                for (int i = 0; i < RecentPaths.Count; i++)
                {
                    lines.Add("Recent=" + RecentPaths[i]);
                }
                File.WriteAllLines(file, lines.ToArray(), new UTF8Encoding(true));
            }
            catch
            {
                // Ignore save errors
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Explorf
{
    public class FolderEntry
    {
        public string Name { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public bool IsSelected { get; set; } = true;
    }

    public class WindowStateConfig
    {
        public double Left { get; set; } = double.NaN;
        public double Top { get; set; } = double.NaN;
        public double Width { get; set; } = 680;
        public double Height { get; set; } = 520;
        public bool IsMaximized { get; set; } = false;

        public List<FolderEntry> Folders { get; set; } = new List<FolderEntry>();

        private static string ConfigPath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Explorf");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "window.json");
            }
        }

        public static WindowStateConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    var cfg = JsonSerializer.Deserialize<WindowStateConfig>(json);
                    if (cfg != null)
                    {
                        if (cfg.Folders == null)
                            cfg.Folders = new List<FolderEntry>();
                        return cfg;
                    }
                }
            }
            catch { }
            return new WindowStateConfig();
        }

        public void Save()
        {
            try
            {
                string json = JsonSerializer.Serialize(this,
                    new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigPath, json);
            }
            catch { }
        }
    }
}
using System;
using System.IO;
using Newtonsoft.Json;
using PhotoBoothPro.Models;

namespace PhotoBoothPro.Core
{
    public static class ConfigManager
    {
        private static readonly string ConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");
        private static AppSettings _current;

        public static AppSettings Current
        {
            get
            {
                if (_current == null)
                {
                    Load();
                }
                return _current;
            }
        }

        public static void Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    _current = JsonConvert.DeserializeObject<AppSettings>(json) ?? new AppSettings();
                }
                else
                {
                    _current = new AppSettings();
                    Save();
                }
            }
            catch
            {
                _current = new AppSettings();
            }

            string defaultCaptures = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Captures");
            if (string.IsNullOrWhiteSpace(_current.CaptureFolder))
            {
                _current.CaptureFolder = defaultCaptures;
            }
            else
            {
                try
                {
                    string root = Path.GetPathRoot(_current.CaptureFolder);
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
                    {
                        _current.CaptureFolder = defaultCaptures;
                        Save();
                    }
                    else if (!Directory.Exists(_current.CaptureFolder))
                    {
                        Directory.CreateDirectory(_current.CaptureFolder);
                    }
                }
                catch
                {
                    _current.CaptureFolder = defaultCaptures;
                    Save();
                }
            }

            if (!Directory.Exists(_current.CaptureFolder))
            {
                try { Directory.CreateDirectory(_current.CaptureFolder); } catch { }
            }

            // Remap overlay path if copied from another PC
            if (!string.IsNullOrWhiteSpace(_current.SelectedFrameOverlay) && !File.Exists(_current.SelectedFrameOverlay))
            {
                string localOverlay = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Overlays", Path.GetFileName(_current.SelectedFrameOverlay));
                if (File.Exists(localOverlay))
                {
                    _current.SelectedFrameOverlay = localOverlay;
                    Save();
                }
            }
        }

        public static void Save()
        {
            try
            {
                string json = JsonConvert.SerializeObject(_current, Formatting.Indented);
                File.WriteAllText(ConfigPath, json);
            }
            catch (Exception ex)
            {
                Console.WriteLine("Config save error: " + ex.Message);
            }
        }
    }
}

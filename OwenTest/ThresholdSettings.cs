using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;

namespace SimpleParser
{
    public class ThresholdConfig
    {
        public double Normal { get; set; }
        public double Elevated { get; set; }
    }

    public class Settings
    {
        public Dictionary<string, ThresholdConfig> Thresholds { get; set; } = new Dictionary<string, ThresholdConfig>();
        public MapSettings Map { get; set; } = new MapSettings();
        public ApiSettings Api { get; set; } = new ApiSettings();
    }

    public class MapSettings
    {
        public double DefaultLat { get; set; } = 55.7558;
        public double DefaultLng { get; set; } = 37.6173;
        public int DefaultZoom { get; set; } = 10;
        public int MinZoom { get; set; } = 2;
        public int MaxZoom { get; set; } = 18;
    }

    public class ApiSettings
    {
        public string BaseUrl { get; set; } = "https://api.owencloud.ru/v1/";
        public int TimeoutSeconds { get; set; } = 30;
    }

    public static class SettingsManager
    {
        private static readonly string SettingsFilePath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "settings.json"
        );

        private static Settings _currentSettings;

        public static Settings Current
        {
            get
            {
                if (_currentSettings == null)
                    Load();
                return _currentSettings;
            }
        }

        public static void Load()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath);
                    _currentSettings = JsonConvert.DeserializeObject<Settings>(json);

                    if (_currentSettings == null)
                        _currentSettings = CreateDefaultSettings();
                }
                else
                {
                    _currentSettings = CreateDefaultSettings();
                    Save();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка загрузки настроек: {ex.Message}");
                _currentSettings = CreateDefaultSettings();
            }
        }

        public static void Save()
        {
            try
            {
                string json = JsonConvert.SerializeObject(_currentSettings, Formatting.Indented);
                File.WriteAllText(SettingsFilePath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка сохранения настроек: {ex.Message}");
            }
        }

        private static Settings CreateDefaultSettings()
        {
            return new Settings
            {
                Thresholds = new Dictionary<string, ThresholdConfig>
                {
                    ["CO"] = new ThresholdConfig { Normal = 3, Elevated = 20 },
                    ["SO2"] = new ThresholdConfig { Normal = 0.2f, Elevated = 2 },
                    ["NO2"] = new ThresholdConfig { Normal = 0.2f, Elevated = 2 },
                    ["PM2.5"] = new ThresholdConfig { Normal = 15, Elevated = 35 },
                    ["Температура"] = new ThresholdConfig { Normal = 27, Elevated = 40 },
                    ["Влажность"] = new ThresholdConfig { Normal = 50, Elevated = 100 }
                },
                Map = new MapSettings
                {
                    DefaultLat = 55.7558,
                    DefaultLng = 37.6173,
                    DefaultZoom = 10,
                    MinZoom = 2,
                    MaxZoom = 18
                },
                Api = new ApiSettings
                {
                    BaseUrl = "https://api.owencloud.ru/v1/",
                    TimeoutSeconds = 30
                }
            };
        }

        public static (double Normal, double Elevated) GetThreshold(string substance)
        {
            if (Current.Thresholds.TryGetValue(substance, out var config))
                return (config.Normal, config.Elevated);
            return (double.MaxValue, double.MaxValue);
        }

        public static void SetThreshold(string substance, double normal, double elevated)
        {
            if (!Current.Thresholds.ContainsKey(substance))
                Current.Thresholds[substance] = new ThresholdConfig();

            Current.Thresholds[substance].Normal = normal;
            Current.Thresholds[substance].Elevated = elevated;
        }
    }
}
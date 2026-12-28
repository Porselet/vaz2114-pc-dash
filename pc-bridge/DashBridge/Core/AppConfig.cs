using System.Text.Json;

namespace DashBridge.Core;

public class OutputDeviceConfig
{
    public string Name { get; set; } = "Device";
    public string Port { get; set; } = "COM3";
    public int BaudRate { get; set; } = 115200;
    public bool Enabled { get; set; } = true;
}

public class GaugeMappingRule
{
    public string Metric { get; set; } = "";
    public float InMin { get; set; } = 0;
    public float InMax { get; set; } = 100;
}

public class ModeProfileConfig
{
    public GaugeMappingRule Tachometer { get; set; } = new();
    public GaugeMappingRule Speedometer { get; set; } = new();
    public GaugeMappingRule Temp { get; set; } = new();
    public GaugeMappingRule Fuel { get; set; } = new();
}

public class AppConfig
{
    public int UpdateRateHz { get; set; } = 25;
    public bool BacklightEnabled { get; set; } = true;
    public List<OutputDeviceConfig> Outputs { get; set; } = new();
    public Dictionary<string, ModeProfileConfig> Profiles { get; set; } = new();

    public static AppConfig LoadOrCreate(string path = "config.json")
    {
        if (File.Exists(path))
        {
            string json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize<AppConfig>(json);
            if (loaded != null && loaded.Outputs.Count > 0)
                return loaded;
        }

        var defaultConfig = new AppConfig
        {
            Outputs = new List<OutputDeviceConfig>
            {
                new() { Name = "Test LCD Wemos", Port = "COM3", BaudRate = 115200, Enabled = true },
                new() { Name = "VAZ-2114 STM32", Port = "COM4", BaudRate = 115200, Enabled = true }
            },
            Profiles = new Dictionary<string, ModeProfileConfig>
            {
                ["PC"] = new()
                {
                    Tachometer = new() { Metric = "cpu.load", InMin = 0, InMax = 100 },
                    Speedometer = new() { Metric = "gpu.load", InMin = 0, InMax = 100 },
                    Temp = new() { Metric = "cpu.temp", InMin = 40, InMax = 130 },
                    Fuel = new() { Metric = "gpu.temp", InMin = 35, InMax = 85 }
                },
                ["CS2"] = new()
                {
                    Tachometer = new() { Metric = "ammo.percent", InMin = 0, InMax = 100 },
                    Speedometer = new() { Metric = "health", InMin = 0, InMax = 100 },
                    Temp = new() { Metric = "armor", InMin = 0, InMax = 100 },
                    Fuel = new() { Metric = "bomb.timer", InMin = 0, InMax = 40 }
                },
                ["BEAMNG"] = new()
                {
                    Tachometer = new() { Metric = "rpm", InMin = 0, InMax = 8000 },
                    Speedometer = new() { Metric = "speed", InMin = 0, InMax = 200 },
                    Temp = new() { Metric = "eng.temp", InMin = 40, InMax = 130 },
                    Fuel = new() { Metric = "fuel", InMin = 0, InMax = 100 }
                }
            }
        };

        File.WriteAllText(path, JsonSerializer.Serialize(defaultConfig, new JsonSerializerOptions { WriteIndented = true }));
        return defaultConfig;
    }
}

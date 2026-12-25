using System.Text.Json;

namespace BatteryChargeMode.Services;

public sealed class AppSettings
{
    public bool TrayResidentEnabled { get; set; } = false;
    public bool TopUpActive { get; set; } = false;
    public string? TopUpRestoreMode { get; set; }
    public int? TopUpRestoreThreshold { get; set; }
    public int SoftwareTargetPercent { get; set; } = 80;
}

public sealed class AppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string _settingsPath;
    private readonly object _lock = new();
    private AppSettings _current;

    public AppSettingsService()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HPBatteryChargeMode"
        );
        Directory.CreateDirectory(dir);
        _settingsPath = Path.Combine(dir, "settings.json");
        _current = LoadInternal();
    }

    public AppSettings Current
    {
        get
        {
            lock (_lock)
            {
                return new AppSettings
                {
                    TrayResidentEnabled = _current.TrayResidentEnabled,
                    TopUpActive = _current.TopUpActive,
                    TopUpRestoreMode = _current.TopUpRestoreMode,
                    TopUpRestoreThreshold = _current.TopUpRestoreThreshold,
                    SoftwareTargetPercent = _current.SoftwareTargetPercent,
                };
            }
        }
    }

    public AppSettings Update(Action<AppSettings> mutate)
    {
        lock (_lock)
        {
            mutate(_current);
            SaveInternal(_current);
            return Current;
        }
    }

    private AppSettings LoadInternal()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var json = File.ReadAllText(_settingsPath);
                var parsed = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (parsed is not null) return parsed;
            }
        }
        catch { }

        return new AppSettings();
    }

    private void SaveInternal(AppSettings settings)
    {
        try
        {
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(_settingsPath, json);
        }
        catch { }
    }
}

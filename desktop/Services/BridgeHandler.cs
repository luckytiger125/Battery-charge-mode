using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Serialization;
using BatteryChargeMode.Services.Providers;

namespace BatteryChargeMode.Services;

public sealed class BridgeRequest
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("payload")]
    public JsonElement? Payload { get; set; }
}

public sealed class BridgeResponse
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("data")]
    public object? Data { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

public sealed class BridgeHandler
{
    private readonly BatteryProviderManager _providerManager;
    private readonly BatteryInfoService _batteryService;
    private readonly TaskSchedulerService _taskService;
    private readonly AppSettingsService _settingsService;

    private readonly Action _beginDrag;
    private readonly Action _minimize;
    private readonly Action _close;
    private readonly Action<bool> _onTrayResidentChanged;
    private readonly Action _onStateMutated;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public BridgeHandler(
        BatteryProviderManager providerManager,
        BatteryInfoService batteryService,
        TaskSchedulerService taskService,
        AppSettingsService settingsService,
        Action beginDrag,
        Action minimize,
        Action close,
        Action<bool> onTrayResidentChanged,
        Action onStateMutated)
    {
        _providerManager = providerManager;
        _batteryService = batteryService;
        _taskService = taskService;
        _settingsService = settingsService;
        _beginDrag = beginDrag;
        _minimize = minimize;
        _close = close;
        _onTrayResidentChanged = onTrayResidentChanged;
        _onStateMutated = onStateMutated;
    }

    public static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public async Task<string> HandleMessageAsync(string rawJson)
    {
        BridgeRequest? req;
        try
        {
            req = JsonSerializer.Deserialize<BridgeRequest>(rawJson, JsonOptions);
        }
        catch (Exception ex)
        {
            return Serialize(new BridgeResponse { Ok = false, Error = $"无效请求：{ex.Message}" });
        }

        if (req is null)
        {
            return Serialize(new BridgeResponse { Ok = false, Error = "空请求" });
        }

        try
        {
            object? data = req.Action switch
            {
                "getState" => await Task.Run(() =>
                {
                    var battery = _batteryService.GetBatteryInfo();
                    MaybeAutoRestoreTopUp(battery);
                    return new
                    {
                        policy = _providerManager.GetState(),
                        battery,
                        task = _taskService.GetStatus(),
                        settings = _settingsService.Current,
                        isAdmin = IsAdministrator(),
                        manufacturer = _providerManager.Manufacturer,
                        exePath = Environment.ProcessPath ?? string.Empty,
                    };
                }),

                "getBattery" => await Task.Run(() =>
                {
                    var battery = _batteryService.GetBatteryInfo();
                    MaybeAutoRestoreTopUp(battery);
                    return battery;
                }),

                "setMode" => await Task.Run(() =>
                {
                    var value = req.Payload?.TryGetProperty("value", out var v) == true ? v.GetString() : null;
                    var password = req.Payload?.TryGetProperty("password", out var p) == true ? p.GetString() : null;
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        throw new ArgumentException("缺少目标模式参数 value");
                    }

                    var result = _providerManager.SetMode(value, password);
                    if (result.Success)
                    {
                        _settingsService.Update(s =>
                        {
                            s.TopUpActive = false;
                            s.TopUpRestoreMode = null;
                            s.TopUpRestoreThreshold = null;
                        });
                        _onStateMutated();
                    }

                    return new
                    {
                        result,
                        battery = _batteryService.GetBatteryInfo(),
                        settings = _settingsService.Current,
                    };
                }),

                "setThreshold" => await Task.Run(() =>
                {
                    var percent = req.Payload?.TryGetProperty("percent", out var v) == true ? v.GetInt32() : 80;
                    var password = req.Payload?.TryGetProperty("password", out var p) == true ? p.GetString() : null;
                    var result = _providerManager.SetThreshold(percent, password);
                    if (result.Success)
                    {
                        _settingsService.Update(s =>
                        {
                            s.SoftwareTargetPercent = percent;
                            s.TopUpActive = false;
                            s.TopUpRestoreMode = null;
                            s.TopUpRestoreThreshold = null;
                        });
                        _onStateMutated();
                    }

                    return new
                    {
                        result,
                        battery = _batteryService.GetBatteryInfo(),
                        settings = _settingsService.Current,
                    };
                }),

                "startTopUp" => await Task.Run(() =>
                {
                    var password = req.Payload?.TryGetProperty("password", out var p) == true ? p.GetString() : null;
                    var before = _providerManager.GetState();
                    var result = _providerManager.EnableFullCharge(password);
                    if (result.Success)
                    {
                        _settingsService.Update(s =>
                        {
                            s.TopUpActive = true;
                            s.TopUpRestoreMode = before.CurrentMode;
                            s.TopUpRestoreThreshold = before.ThresholdPercent;
                        });
                        _onStateMutated();
                    }

                    return new
                    {
                        result,
                        battery = _batteryService.GetBatteryInfo(),
                        settings = _settingsService.Current,
                    };
                }),

                "cancelTopUp" => await Task.Run(() =>
                {
                    var password = req.Payload?.TryGetProperty("password", out var p) == true ? p.GetString() : null;
                    var currentSettings = _settingsService.Current;
                    ApplyPolicyResult result;

                    if (!string.IsNullOrWhiteSpace(currentSettings.TopUpRestoreMode) &&
                        _providerManager.ActiveProvider.Capabilities.ControlKind == "modes")
                    {
                        result = _providerManager.SetMode(currentSettings.TopUpRestoreMode, password);
                    }
                    else
                    {
                        result = _providerManager.SetThreshold(currentSettings.TopUpRestoreThreshold ?? 80, password);
                    }

                    if (result.Success)
                    {
                        _settingsService.Update(s =>
                        {
                            s.TopUpActive = false;
                            s.TopUpRestoreMode = null;
                            s.TopUpRestoreThreshold = null;
                        });
                        _onStateMutated();
                    }

                    return new
                    {
                        result,
                        battery = _batteryService.GetBatteryInfo(),
                        settings = _settingsService.Current,
                    };
                }),

                "setTrayResident" => await Task.Run(() =>
                {
                    var enabled = req.Payload?.TryGetProperty("enabled", out var e) == true && e.GetBoolean();
                    var updated = _settingsService.Update(s => s.TrayResidentEnabled = enabled);
                    _onTrayResidentChanged(enabled);
                    return updated;
                }),

                "configureTask" => await Task.Run(() =>
                {
                    var enabled = req.Payload?.TryGetProperty("enabled", out var e) == true && e.GetBoolean();
                    var autoStart = req.Payload?.TryGetProperty("autoStart", out var a) == true && a.GetBoolean();
                    var createShortcut = req.Payload?.TryGetProperty("createShortcut", out var s) != true || s.GetBoolean();
                    return _taskService.Configure(enabled, autoStart, createShortcut);
                }),

                "windowDrag" => InvokeUi(_beginDrag),
                "windowMinimize" => InvokeUi(_minimize),
                "windowClose" => InvokeUi(_close),

                _ => throw new InvalidOperationException($"未知操作：{req.Action}"),
            };

            return Serialize(new BridgeResponse { Id = req.Id, Ok = true, Data = data });
        }
        catch (Exception ex)
        {
            return Serialize(new BridgeResponse { Id = req.Id, Ok = false, Error = ex.Message });
        }
    }

    private void MaybeAutoRestoreTopUp(BatteryInfo battery)
    {
        var settings = _settingsService.Current;
        if (!settings.TopUpActive || !battery.Present || battery.ChargePercent < 99)
        {
            return;
        }

        ApplyPolicyResult result =
            !string.IsNullOrWhiteSpace(settings.TopUpRestoreMode) &&
            _providerManager.ActiveProvider.Capabilities.ControlKind == "modes"
                ? _providerManager.SetMode(settings.TopUpRestoreMode)
                : _providerManager.SetThreshold(settings.TopUpRestoreThreshold ?? 80);

        if (result.Success)
        {
            _settingsService.Update(s =>
            {
                s.TopUpActive = false;
                s.TopUpRestoreMode = null;
                s.TopUpRestoreThreshold = null;
            });
            _onStateMutated();
        }
    }

    private static object InvokeUi(Action action)
    {
        action();
        return new { done = true };
    }

    private static string Serialize(BridgeResponse response) =>
        JsonSerializer.Serialize(response, JsonOptions);
}

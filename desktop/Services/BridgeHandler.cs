using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Serialization;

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
    private readonly HpBiosService _biosService = new();
    private readonly BatteryInfoService _batteryService = new();
    private readonly TaskSchedulerService _taskService = new();

    private readonly Action _beginDrag;
    private readonly Action _minimize;
    private readonly Action _close;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public BridgeHandler(Action beginDrag, Action minimize, Action close)
    {
        _beginDrag = beginDrag;
        _minimize = minimize;
        _close = close;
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
                "getState" => await Task.Run(() => new
                {
                    bios = _biosService.GetState(),
                    battery = _batteryService.GetBatteryInfo(),
                    task = _taskService.GetStatus(),
                    isAdmin = IsAdministrator(),
                    exePath = Environment.ProcessPath ?? string.Empty,
                }),

                "getBattery" => await Task.Run(() => _batteryService.GetBatteryInfo()),

                "setMode" => await Task.Run(() =>
                {
                    var value = req.Payload?.TryGetProperty("value", out var v) == true ? v.GetString() : null;
                    var password = req.Payload?.TryGetProperty("password", out var p) == true ? p.GetString() : null;
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        throw new ArgumentException("缺少目标模式参数 value");
                    }

                    var result = _biosService.SetMode(value, password);
                    var battery = _batteryService.GetBatteryInfo();
                    return new { result, battery };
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

    private static object InvokeUi(Action action)
    {
        action();
        return new { done = true };
    }

    private static string Serialize(BridgeResponse response) =>
        JsonSerializer.Serialize(response, JsonOptions);
}

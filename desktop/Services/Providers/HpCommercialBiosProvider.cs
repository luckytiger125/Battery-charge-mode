using System.Management;

namespace BatteryChargeMode.Services.Providers;

/// <summary>
/// HP Commercial laptops (EliteBook / ProBook / ZBook) via root\HP\InstrumentedBIOS.
/// Hardware/EC persistent across reboots and power-off.
/// </summary>
public sealed class HpCommercialBiosProvider : IBatteryChargeProvider
{
    private const string NamespacePath = @"root\HP\InstrumentedBIOS";
    private const string SettingName = "Battery Health Manager";

    private static readonly string[] PreferredOrder =
    [
        "Maximize Battery Health Management",
        "Let HP Manage My Battery Health",
        "Let HP Manage My Battery Charging",
        "Minimize Battery Health Management",
        "Maximize My Battery Duration",
    ];

    public ProviderCapabilities Capabilities { get; } = new(
        ProviderId: "hp-commercial-bios",
        VendorName: "HP",
        ChannelName: "HP BIOS",
        ControlKind: "modes",
        MinPercent: 80,
        MaxPercent: 100,
        SupportsBiosPassword: true,
        RequiresSoftwareDaemon: false,
        SupportsTopUp: true
    );

    public int Priority => 10;

    public bool CanHandle(string manufacturer)
    {
        try
        {
            var scope = new ManagementScope(NamespacePath);
            scope.Connect();
            var query = new ObjectQuery($"SELECT Name FROM HP_BIOSSetting WHERE Name = '{SettingName}'");
            using var searcher = new ManagementObjectSearcher(scope, query);
            using var results = searcher.Get();
            foreach (ManagementBaseObject obj in results)
            {
                obj.Dispose();
                return true;
            }
        }
        catch (ManagementException ex) when (ex.ErrorCode == ManagementStatus.AccessDenied)
        {
            // Namespace exists on HP commercial laptop, just needs admin
            return manufacturer.Contains("HP", StringComparison.OrdinalIgnoreCase) ||
                   manufacturer.Contains("Hewlett", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            // Not available
        }

        return false;
    }

    public ChargePolicyState GetState()
    {
        try
        {
            var scope = new ManagementScope(NamespacePath);
            scope.Connect();

            var query = new ObjectQuery($"SELECT Name, Value FROM HP_BIOSSetting WHERE Name = '{SettingName}'");
            using var searcher = new ManagementObjectSearcher(scope, query);
            using var results = searcher.Get();

            foreach (ManagementBaseObject obj in results)
            {
                using (obj)
                {
                    var rawValue = obj["Value"]?.ToString() ?? string.Empty;
                    var (current, options) = ParseOptions(rawValue);
                    var threshold = InferThreshold(current);
                    return new ChargePolicyState(
                        Available: true,
                        Capabilities: Capabilities,
                        CurrentMode: current,
                        Options: options,
                        ThresholdPercent: threshold,
                        RawValue: current,
                        Error: null
                    );
                }
            }

            return Unavailable("未在 HP BIOS 中找到 Battery Health Manager 设置项。");
        }
        catch (UnauthorizedAccessException)
        {
            return Unavailable("需要管理员权限才能读取 HP BIOS 设置。");
        }
        catch (ManagementException ex) when (ex.ErrorCode == ManagementStatus.AccessDenied)
        {
            return Unavailable("访问被拒绝：需要管理员权限读取 HP BIOS。");
        }
        catch (ManagementException ex) when (ex.ErrorCode == ManagementStatus.InvalidNamespace)
        {
            return Unavailable("当前设备不支持 HP InstrumentedBIOS 接口。");
        }
        catch (Exception ex)
        {
            return Unavailable($"读取 BIOS 失败：{ex.Message}");
        }
    }

    public ApplyPolicyResult SetMode(string modeValue, string? password = null)
    {
        try
        {
            var scope = new ManagementScope(NamespacePath);
            scope.Connect();

            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM HP_BIOSSettingInterface"));
            using var results = searcher.Get();

            ManagementObject? interfaceObj = null;
            foreach (ManagementBaseObject obj in results)
            {
                interfaceObj = obj as ManagementObject;
                break;
            }

            if (interfaceObj is null)
            {
                return new ApplyPolicyResult(false, false, -1, false, GetState(), "未找到 HP_BIOSSettingInterface 实例。");
            }

            using (interfaceObj)
            {
                using var inParams = interfaceObj.GetMethodParameters("SetBIOSSetting");
                inParams["Name"] = SettingName;
                inParams["Password"] = password ?? string.Empty;
                inParams["Value"] = modeValue;

                using var outParams = interfaceObj.InvokeMethod("SetBIOSSetting", inParams, null);
                var returnCode = Convert.ToInt32(outParams?["Return"] ?? -1);

                if (returnCode != 0)
                {
                    var currentState = GetState();
                    return new ApplyPolicyResult(
                        Success: false,
                        Verified: false,
                        ReturnCode: returnCode,
                        NeedsPassword: returnCode == 6,
                        State: currentState,
                        Error: DescribeReturnCode(returnCode)
                    );
                }

                // Strictly re-read BIOS to confirm the change took effect
                var verifiedState = GetState();
                var verified = verifiedState.Available &&
                               string.Equals(verifiedState.CurrentMode, modeValue, StringComparison.OrdinalIgnoreCase);

                return new ApplyPolicyResult(
                    Success: true,
                    Verified: verified,
                    ReturnCode: 0,
                    NeedsPassword: false,
                    State: verifiedState,
                    Error: verified ? null : "BIOS 返回成功，但回读结果尚未匹配，请稍后刷新确认。"
                );
            }
        }
        catch (ManagementException ex) when (ex.ErrorCode == ManagementStatus.AccessDenied)
        {
            return new ApplyPolicyResult(false, false, -2, false, GetState(), "权限不足：请以管理员身份运行本程序。");
        }
        catch (Exception ex)
        {
            return new ApplyPolicyResult(false, false, -1, false, GetState(), $"写入 BIOS 失败：{ex.Message}");
        }
    }

    public ApplyPolicyResult SetThreshold(int percent, string? password = null)
    {
        var state = GetState();
        if (!state.Available || state.Options.Count == 0)
        {
            return new ApplyPolicyResult(false, false, -1, false, state, state.Error ?? "BIOS 不可用");
        }

        string? target;
        if (percent <= 80)
        {
            target = state.Options.FirstOrDefault(o => o.Contains("Maximize Battery Health", StringComparison.OrdinalIgnoreCase));
        }
        else if (percent < 95)
        {
            target = state.Options.FirstOrDefault(o => o.Contains("Let HP Manage", StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            target = state.Options.FirstOrDefault(o =>
                o.Contains("Minimize Battery Health", StringComparison.OrdinalIgnoreCase) ||
                o.Contains("Maximize My Battery Duration", StringComparison.OrdinalIgnoreCase));
        }

        target ??= state.Options[0];
        return SetMode(target, password);
    }

    public ApplyPolicyResult EnableFullCharge(string? password = null) => SetThreshold(100, password);

    private ChargePolicyState Unavailable(string error) => new(
        Available: false,
        Capabilities: Capabilities,
        CurrentMode: null,
        Options: Array.Empty<string>(),
        ThresholdPercent: null,
        RawValue: null,
        Error: error
    );

    private static int? InferThreshold(string? mode) => mode switch
    {
        "Maximize Battery Health Management" => 80,
        "Minimize Battery Health Management" or "Maximize My Battery Duration" => 100,
        _ => null,
    };

    private static (string? Current, IReadOnlyList<string> Options) ParseOptions(string rawValue)
    {
        var parts = rawValue.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string? current = null;
        var clean = new List<string>(parts.Length);

        foreach (var part in parts)
        {
            if (part.StartsWith('*'))
            {
                var name = part[1..].Trim();
                current = name;
                clean.Add(name);
            }
            else
            {
                clean.Add(part);
            }
        }

        if (current is null && clean.Count > 0)
        {
            current = clean[0];
        }

        var ordered = new List<string>(clean.Count);
        foreach (var pref in PreferredOrder)
        {
            var match = clean.FirstOrDefault(c => c.Equals(pref, StringComparison.OrdinalIgnoreCase));
            if (match is not null && !ordered.Contains(match, StringComparer.OrdinalIgnoreCase))
            {
                ordered.Add(match);
            }
        }

        foreach (var opt in clean)
        {
            if (!ordered.Contains(opt, StringComparer.OrdinalIgnoreCase))
            {
                ordered.Add(opt);
            }
        }

        return (current, ordered);
    }

    private static string DescribeReturnCode(int code) => code switch
    {
        1 => "BIOS 返回码 1：不支持此设置。",
        2 => "BIOS 返回码 2：未知错误。",
        3 => "BIOS 返回码 3：超出范围或无效参数。",
        4 => "BIOS 返回码 4：无效的 BIOS 设置值。",
        5 => "BIOS 返回码 5：设置项被策略锁定或不可修改。",
        6 => "BIOS 返回码 6：需要 BIOS 管理员密码才能修改此设置。",
        _ => $"BIOS 设置失败，返回码 {code}（可能需要 BIOS 密码或管理员权限）。",
    };
}

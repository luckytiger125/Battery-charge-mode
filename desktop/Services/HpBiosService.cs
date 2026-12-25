using System.Management;

namespace BatteryChargeMode.Services;

public sealed record BiosState(
    bool Available,
    string? Current,
    IReadOnlyList<string> Options,
    string? Error
);

public sealed record SetModeResult(
    bool Success,
    bool Verified,
    int ReturnCode,
    string? Current,
    IReadOnlyList<string> Options,
    string? Error
);

public sealed class HpBiosService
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

    public BiosState GetState()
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
                    return new BiosState(true, current, options, null);
                }
            }

            return new BiosState(false, null, Array.Empty<string>(), "未在 HP BIOS 中找到 Battery Health Manager 设置项。");
        }
        catch (UnauthorizedAccessException)
        {
            return new BiosState(false, null, Array.Empty<string>(), "需要管理员权限才能读取 HP BIOS 设置。");
        }
        catch (ManagementException ex) when (ex.ErrorCode == ManagementStatus.AccessDenied)
        {
            return new BiosState(false, null, Array.Empty<string>(), "访问被拒绝：需要管理员权限读取 HP BIOS。");
        }
        catch (ManagementException ex) when (ex.ErrorCode == ManagementStatus.InvalidNamespace)
        {
            return new BiosState(false, null, Array.Empty<string>(), "当前设备不支持 HP InstrumentedBIOS 接口。");
        }
        catch (Exception ex)
        {
            return new BiosState(false, null, Array.Empty<string>(), $"读取 BIOS 失败：{ex.Message}");
        }
    }

    public SetModeResult SetMode(string targetValue, string? password = null)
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
                return new SetModeResult(false, false, -1, null, Array.Empty<string>(), "未找到 HP_BIOSSettingInterface 实例。");
            }

            using (interfaceObj)
            {
                using var inParams = interfaceObj.GetMethodParameters("SetBIOSSetting");
                inParams["Name"] = SettingName;
                inParams["Password"] = password ?? string.Empty;
                inParams["Value"] = targetValue;

                using var outParams = interfaceObj.InvokeMethod("SetBIOSSetting", inParams, null);
                var returnCode = Convert.ToInt32(outParams?["Return"] ?? -1);

                if (returnCode != 0)
                {
                    var currentState = GetState();
                    return new SetModeResult(
                        false,
                        false,
                        returnCode,
                        currentState.Current,
                        currentState.Options,
                        DescribeReturnCode(returnCode)
                    );
                }

                // Re-read BIOS to strictly verify that the change took effect
                var verifiedState = GetState();
                var verified = verifiedState.Available &&
                               string.Equals(verifiedState.Current, targetValue, StringComparison.OrdinalIgnoreCase);

                return new SetModeResult(
                    true,
                    verified,
                    0,
                    verifiedState.Current,
                    verifiedState.Options,
                    verified ? null : "BIOS 返回成功，但回读结果尚未匹配，请稍后刷新确认。"
                );
            }
        }
        catch (ManagementException ex) when (ex.ErrorCode == ManagementStatus.AccessDenied)
        {
            return new SetModeResult(false, false, -2, null, Array.Empty<string>(), "权限不足：请以管理员身份运行本程序。");
        }
        catch (Exception ex)
        {
            return new SetModeResult(false, false, -1, null, Array.Empty<string>(), $"写入 BIOS 失败：{ex.Message}");
        }
    }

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

        // Sort according to preferred logical order (80% -> Smart -> 100%), keeping unknown options after
        var ordered = new List<string>(clean.Count);
        foreach (var pref in PreferredOrder)
        {
            if (clean.Contains(pref, StringComparer.OrdinalIgnoreCase) &&
                !ordered.Contains(pref, StringComparer.OrdinalIgnoreCase))
            {
                ordered.Add(clean.First(c => c.Equals(pref, StringComparison.OrdinalIgnoreCase)));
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
        6 => "BIOS 返回码 6：访问被拒绝（可能设置了 BIOS 管理员密码）。",
        _ => $"BIOS 设置失败，返回码 {code}（可能需要 BIOS 密码或管理员权限）。",
    };
}

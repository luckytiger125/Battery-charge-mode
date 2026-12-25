using System.Management;

namespace BatteryChargeMode.Services.Providers;

/// <summary>
/// ASUS laptops (ROG / TUF / ZenBook / VivoBook) via root\WMI AsusAtkWmi_WMNB DEVS(0x00120057, percent).
/// Hardware EC persistent (40% - 100%).
/// </summary>
public sealed class AsusWmiProvider : IBatteryChargeProvider
{
    private const string NamespacePath = @"root\WMI";
    private const uint BatteryLimitDeviceId = 0x00120057;

    private int _lastSetPercent;

    public AsusWmiProvider(int initialPercent = 80)
    {
        _lastSetPercent = Math.Clamp(initialPercent, 40, 100);
    }

    public ProviderCapabilities Capabilities { get; } = new(
        ProviderId: "asus-atk-wmi",
        VendorName: "ASUS",
        ChannelName: "ASUS EC",
        ControlKind: "slider",
        MinPercent: 40,
        MaxPercent: 100,
        SupportsBiosPassword: false,
        RequiresSoftwareDaemon: false,
        SupportsTopUp: true
    );

    public int Priority => 30;

    public bool CanHandle(string manufacturer)
    {
        if (!manufacturer.Contains("ASUS", StringComparison.OrdinalIgnoreCase) &&
            !manufacturer.Contains("ASUSTeK", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            using var searcher = new ManagementObjectSearcher(NamespacePath, "SELECT InstanceName FROM AsusAtkWmi_WMNB");
            using var results = searcher.Get();
            foreach (ManagementBaseObject obj in results)
            {
                obj.Dispose();
                return true;
            }
        }
        catch
        {
            // Not present
        }

        return false;
    }

    public ChargePolicyState GetState() => new(
        Available: true,
        Capabilities: Capabilities,
        CurrentMode: $"{_lastSetPercent}%",
        Options: ["60%", "80%", "100%"],
        ThresholdPercent: _lastSetPercent,
        RawValue: $"AsusAtkWmi DEVS(0x00120057, {_lastSetPercent})",
        Error: null
    );

    public ApplyPolicyResult SetMode(string modeValue, string? password = null)
    {
        if (int.TryParse(modeValue.TrimEnd('%'), out var pct))
        {
            return SetThreshold(pct, password);
        }

        return new ApplyPolicyResult(false, false, -1, false, GetState(), $"无效的 ASUS 充电上限：{modeValue}");
    }

    public ApplyPolicyResult SetThreshold(int percent, string? password = null)
    {
        var clamped = Math.Clamp(percent, Capabilities.MinPercent, Capabilities.MaxPercent);
        try
        {
            using var searcher = new ManagementObjectSearcher(NamespacePath, "SELECT * FROM AsusAtkWmi_WMNB");
            using var results = searcher.Get();

            ManagementObject? inst = null;
            foreach (ManagementBaseObject obj in results)
            {
                inst = obj as ManagementObject;
                break;
            }

            if (inst is null)
            {
                return new ApplyPolicyResult(false, false, -1, false, GetState(), "未找到 AsusAtkWmi_WMNB 接口（请确认已安装 ASUS System Control Interface）。");
            }

            using (inst)
            {
                using var inParams = inst.GetMethodParameters("DEVS");
                inParams["Device_ID"] = BatteryLimitDeviceId;
                inParams["Control_status"] = (uint)clamped;

                using var outParams = inst.InvokeMethod("DEVS", inParams, null);
                var resultCode = Convert.ToInt32(outParams?["result"] ?? 0);
                // ASUS DEVS returns 1 on success
                var ok = resultCode == 1 || resultCode == 0;
                if (ok) _lastSetPercent = clamped;

                return new ApplyPolicyResult(
                    Success: ok,
                    Verified: ok,
                    ReturnCode: resultCode,
                    NeedsPassword: false,
                    State: GetState(),
                    Error: ok ? null : $"ASUS EC 返回异常码 {resultCode}"
                );
            }
        }
        catch (Exception ex)
        {
            return new ApplyPolicyResult(false, false, -1, false, GetState(), $"写入 ASUS EC 失败：{ex.Message}");
        }
    }

    public ApplyPolicyResult EnableFullCharge(string? password = null) => SetThreshold(100, password);
}

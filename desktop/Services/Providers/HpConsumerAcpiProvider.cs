using System.Management;

namespace BatteryChargeMode.Services.Providers;

/// <summary>
/// HP Consumer laptops (OMEN / Victus / Pavilion / OmniBook) via root\WMI hpqBIntM ACPI WMI.
/// Toggles EC charge inhibit (0x0500) vs normal charge (0x0000) with a software threshold enforcer.
/// </summary>
public sealed class HpConsumerAcpiProvider : IBatteryChargeProvider
{
    private const string NamespacePath = @"root\WMI";
    private const uint CommandBattery = 0x20008;
    private const uint CommandTypeWrite = 0x2B;

    private int _targetPercent;
    private bool _inhibitActive;

    public HpConsumerAcpiProvider(int initialTargetPercent = 80)
    {
        _targetPercent = Math.Clamp(initialTargetPercent, 60, 100);
    }

    public ProviderCapabilities Capabilities { get; } = new(
        ProviderId: "hp-consumer-acpi",
        VendorName: "HP",
        ChannelName: "HP EC",
        ControlKind: "slider",
        MinPercent: 60,
        MaxPercent: 100,
        SupportsBiosPassword: false,
        RequiresSoftwareDaemon: true,
        SupportsTopUp: true
    );

    public int Priority => 20;

    public bool CanHandle(string manufacturer)
    {
        if (!manufacturer.Contains("HP", StringComparison.OrdinalIgnoreCase) &&
            !manufacturer.Contains("Hewlett", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            using var searcher = new ManagementObjectSearcher(NamespacePath, "SELECT InstanceName FROM hpqBIntM");
            using var results = searcher.Get();
            foreach (ManagementBaseObject obj in results)
            {
                obj.Dispose();
                return true;
            }
        }
        catch
        {
            // Not supported on this model
        }

        return false;
    }

    public ChargePolicyState GetState()
    {
        var stateLabel = _targetPercent >= 100
            ? "EC Normal (100%)"
            : $"EC Limit {_targetPercent}% ({(_inhibitActive ? "Inhibit 0x0500" : "Charge 0x0000")})";

        return new ChargePolicyState(
            Available: true,
            Capabilities: Capabilities,
            CurrentMode: $"{_targetPercent}%",
            Options: ["60%", "80%", "100%"],
            ThresholdPercent: _targetPercent,
            RawValue: stateLabel,
            Error: null
        );
    }

    public ApplyPolicyResult SetMode(string modeValue, string? password = null)
    {
        if (int.TryParse(modeValue.TrimEnd('%'), out var pct))
        {
            return SetThreshold(pct, password);
        }

        return new ApplyPolicyResult(false, false, -1, false, GetState(), $"无法解析目标阈值：{modeValue}");
    }

    public ApplyPolicyResult SetThreshold(int percent, string? password = null)
    {
        _targetPercent = Math.Clamp(percent, Capabilities.MinPercent, Capabilities.MaxPercent);

        // If user set 100%, immediately clear charge inhibit
        if (_targetPercent >= 100)
        {
            var ok = SendEcChargeState(inhibit: false, out var err);
            return new ApplyPolicyResult(ok, ok, ok ? 0 : -1, false, GetState(), err);
        }

        // Otherwise evaluate immediately against current battery percentage
        var bat = new BatteryInfoService().GetBatteryInfo();
        var shouldInhibit = bat.Present && bat.ChargePercent >= _targetPercent;
        var applied = SendEcChargeState(shouldInhibit, out var error);
        return new ApplyPolicyResult(applied, applied, applied ? 0 : -1, false, GetState(), error);
    }

    public ApplyPolicyResult EnableFullCharge(string? password = null) => SetThreshold(100, password);

    public void EnforceTick(BatteryInfo battery, int targetPercent)
    {
        _targetPercent = Math.Clamp(targetPercent, Capabilities.MinPercent, Capabilities.MaxPercent);
        if (!battery.Present || _targetPercent >= 100)
        {
            if (_inhibitActive) SendEcChargeState(false, out _);
            return;
        }

        // 3% hysteresis prevents micro-cycling at the boundary
        if (battery.ChargePercent >= _targetPercent && !_inhibitActive)
        {
            SendEcChargeState(true, out _);
        }
        else if (battery.ChargePercent <= Math.Max(20, _targetPercent - 3) && _inhibitActive)
        {
            SendEcChargeState(false, out _);
        }
    }

    private bool SendEcChargeState(bool inhibit, out string? error)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(NamespacePath, "SELECT * FROM hpqBIntM");
            using var results = searcher.Get();
            ManagementObject? inst = null;
            foreach (ManagementBaseObject obj in results)
            {
                inst = obj as ManagementObject;
                break;
            }

            if (inst is null)
            {
                error = "未找到 hpqBIntM WMI 实例。";
                return false;
            }

            using (inst)
            {
                // HP BIOS WMI hpqBDataIn structure: Sign='SECU', Command=0x20008, CommandType=0x2B, Size=4, Data=[0x00,0x05/0x00,0,0]
                using var dataInClass = new ManagementClass(new ManagementScope(NamespacePath), new ManagementPath("hpqBDataIn"), null);
                using var dataIn = dataInClass.CreateInstance();
                dataIn["Sign"] = new byte[] { (byte)'S', (byte)'E', (byte)'C', (byte)'U' };
                dataIn["Command"] = CommandBattery;
                dataIn["CommandType"] = CommandTypeWrite;
                dataIn["Size"] = 4u;
                dataIn["hpqBData"] = inhibit
                    ? new byte[] { 0x00, 0x05, 0x00, 0x00 } // 0x0500 = Inhibit charging
                    : new byte[] { 0x00, 0x00, 0x00, 0x00 }; // 0x0000 = Normal charging

                using var inParams = inst.GetMethodParameters("hpqBIOSInt4");
                inParams["InData"] = dataIn;
                using var outParams = inst.InvokeMethod("hpqBIOSInt4", inParams, null);

                _inhibitActive = inhibit;
                error = null;
                return outParams is not null;
            }
        }
        catch (Exception ex)
        {
            error = $"HP EC 写入失败：{ex.Message}";
            return false;
        }
    }
}

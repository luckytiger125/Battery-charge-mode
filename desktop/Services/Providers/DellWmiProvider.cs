using System.Management;

namespace BatteryChargeMode.Services.Providers;

/// <summary>
/// Dell laptops with Dell Command | Monitor (root\dcim\sysman DCIM_BIOSService).
/// </summary>
public sealed class DellWmiProvider : IBatteryChargeProvider
{
    private const string NamespacePath = @"root\dcim\sysman";
    private const string AttributeName = "PrimaryBattChargeCfg";

    public ProviderCapabilities Capabilities { get; } = new(
        ProviderId: "dell-dcim-bios",
        VendorName: "Dell",
        ChannelName: "Dell BIOS",
        ControlKind: "modes",
        MinPercent: 55,
        MaxPercent: 100,
        SupportsBiosPassword: true,
        RequiresSoftwareDaemon: false,
        SupportsTopUp: true
    );

    public int Priority => 50;

    public bool CanHandle(string manufacturer)
    {
        if (!manufacturer.Contains("Dell", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var scope = new ManagementScope(NamespacePath);
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery($"SELECT AttributeName FROM DCIM_BIOSEnumeration WHERE AttributeName = '{AttributeName}'"));
            using var results = searcher.Get();
            foreach (ManagementBaseObject obj in results)
            {
                obj.Dispose();
                return true;
            }
        }
        catch
        {
            // Dell Command | Monitor not installed
        }

        return false;
    }

    public ChargePolicyState GetState()
    {
        try
        {
            var scope = new ManagementScope(NamespacePath);
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery($"SELECT CurrentValue, PossibleValuesDescription FROM DCIM_BIOSEnumeration WHERE AttributeName = '{AttributeName}'"));
            using var results = searcher.Get();
            foreach (ManagementBaseObject obj in results)
            {
                using (obj)
                {
                    var currentArr = obj["CurrentValue"] as string[];
                    var optionsArr = obj["PossibleValuesDescription"] as string[];
                    var current = currentArr?.FirstOrDefault();
                    var options = optionsArr?.ToList() ?? [];

                    return new ChargePolicyState(
                        Available: true,
                        Capabilities: Capabilities,
                        CurrentMode: current,
                        Options: options,
                        ThresholdPercent: current?.Contains("Primarily AC", StringComparison.OrdinalIgnoreCase) == true ? 80 : 100,
                        RawValue: current,
                        Error: null
                    );
                }
            }

            return Unavailable("未找到 Dell PrimaryBattChargeCfg BIOS 属性。");
        }
        catch (Exception ex)
        {
            return Unavailable($"读取 Dell BIOS 失败：{ex.Message}");
        }
    }

    public ApplyPolicyResult SetMode(string modeValue, string? password = null)
    {
        try
        {
            var scope = new ManagementScope(NamespacePath);
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM DCIM_BIOSService"));
            using var results = searcher.Get();
            ManagementObject? svc = null;
            foreach (ManagementBaseObject obj in results)
            {
                svc = obj as ManagementObject;
                break;
            }

            if (svc is null)
            {
                return new ApplyPolicyResult(false, false, -1, false, GetState(), "未找到 DCIM_BIOSService 实例。");
            }

            using (svc)
            {
                using var inParams = svc.GetMethodParameters("SetBIOSAttributes");
                inParams["AttributeName"] = new[] { AttributeName };
                inParams["AttributeValue"] = new[] { modeValue };
                if (!string.IsNullOrEmpty(password))
                {
                    inParams["AuthorizationToken"] = password;
                }

                using var outParams = svc.InvokeMethod("SetBIOSAttributes", inParams, null);
                var ret = Convert.ToInt32(outParams?["ReturnValue"] ?? -1);
                var state = GetState();
                var ok = ret == 0;
                return new ApplyPolicyResult(ok, ok, ret, ret == 6, state, ok ? null : $"Dell BIOS 返回码 {ret}");
            }
        }
        catch (Exception ex)
        {
            return new ApplyPolicyResult(false, false, -1, false, GetState(), $"写入 Dell BIOS 失败：{ex.Message}");
        }
    }

    public ApplyPolicyResult SetThreshold(int percent, string? password = null)
    {
        var state = GetState();
        var target = percent <= 80
            ? state.Options.FirstOrDefault(o => o.Contains("Primarily AC", StringComparison.OrdinalIgnoreCase))
            : state.Options.FirstOrDefault(o => o.Contains("Standard", StringComparison.OrdinalIgnoreCase));
        return SetMode(target ?? (percent <= 80 ? "Primarily AC Use" : "Standard"), password);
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
}

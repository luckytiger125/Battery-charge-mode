using System.Management;

namespace BatteryChargeMode.Services.Providers;

public sealed class BatteryProviderManager
{
    private readonly List<IBatteryChargeProvider> _providers;
    private readonly string _manufacturer;
    private IBatteryChargeProvider? _active;

    public BatteryProviderManager(int initialSoftwareTargetPercent = 80)
    {
        _manufacturer = ReadManufacturer();
        _providers =
        [
            new HpCommercialBiosProvider(),
            new HpConsumerAcpiProvider(initialSoftwareTargetPercent),
            new AsusWmiProvider(initialSoftwareTargetPercent),
            new LenovoProvider(),
            new DellWmiProvider(),
        ];
        _providers.Sort((a, b) => a.Priority.CompareTo(b.Priority));
    }

    public string Manufacturer => _manufacturer;

    public IBatteryChargeProvider ActiveProvider
    {
        get
        {
            if (_active is not null) return _active;
            foreach (var provider in _providers)
            {
                if (provider.CanHandle(_manufacturer))
                {
                    _active = provider;
                    return _active;
                }
            }

            // Fallback to HP Commercial BIOS so error reporting remains descriptive
            _active = _providers[0];
            return _active;
        }
    }

    public ChargePolicyState GetState() => ActiveProvider.GetState();

    public ApplyPolicyResult SetMode(string modeValue, string? password = null) =>
        ActiveProvider.SetMode(modeValue, password);

    public ApplyPolicyResult SetThreshold(int percent, string? password = null) =>
        ActiveProvider.SetThreshold(percent, password);

    public ApplyPolicyResult EnableFullCharge(string? password = null) =>
        ActiveProvider.EnableFullCharge(password);

    public void EnforceTick(BatteryInfo battery, int targetPercent) =>
        ActiveProvider.EnforceTick(battery, targetPercent);

    private static string ReadManufacturer()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Manufacturer FROM Win32_ComputerSystem");
            foreach (ManagementBaseObject obj in searcher.Get())
            {
                using (obj)
                {
                    return obj["Manufacturer"]?.ToString()?.Trim() ?? string.Empty;
                }
            }
        }
        catch { }

        return string.Empty;
    }
}

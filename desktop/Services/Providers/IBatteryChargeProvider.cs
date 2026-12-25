namespace BatteryChargeMode.Services.Providers;

public sealed record ProviderCapabilities(
    string ProviderId,
    string VendorName,
    string ChannelName,
    string ControlKind, // "modes" | "slider"
    int MinPercent,
    int MaxPercent,
    bool SupportsBiosPassword,
    bool RequiresSoftwareDaemon,
    bool SupportsTopUp
);

public sealed record ChargePolicyState(
    bool Available,
    ProviderCapabilities Capabilities,
    string? CurrentMode,
    IReadOnlyList<string> Options,
    int? ThresholdPercent,
    string? RawValue,
    string? Error
);

public sealed record ApplyPolicyResult(
    bool Success,
    bool Verified,
    int ReturnCode,
    bool NeedsPassword,
    ChargePolicyState State,
    string? Error
);

public interface IBatteryChargeProvider
{
    ProviderCapabilities Capabilities { get; }

    /// <summary>
    /// Priority order when multiple providers could match (lower = higher priority).
    /// </summary>
    int Priority { get; }

    /// <summary>
    /// Fast hardware/WMI availability probe.
    /// </summary>
    bool CanHandle(string manufacturer);

    /// <summary>
    /// Reads current battery charging policy state from hardware/firmware.
    /// </summary>
    ChargePolicyState GetState();

    /// <summary>
    /// Applies a discrete mode value (for "modes" providers).
    /// </summary>
    ApplyPolicyResult SetMode(string modeValue, string? password = null);

    /// <summary>
    /// Applies a continuous charge threshold percentage (for "slider" providers or semantic mapping).
    /// </summary>
    ApplyPolicyResult SetThreshold(int percent, string? password = null);

    /// <summary>
    /// Applies the full 100% charging policy (used for Top-Up mode).
    /// </summary>
    ApplyPolicyResult EnableFullCharge(string? password = null);

    /// <summary>
    /// Optional periodic enforcement hook for software-enforced providers (e.g., HP consumer hpqBIntM).
    /// </summary>
    void EnforceTick(BatteryInfo battery, int targetPercent) { }
}

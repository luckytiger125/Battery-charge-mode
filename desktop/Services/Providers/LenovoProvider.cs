using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BatteryChargeMode.Services.Providers;

/// <summary>
/// Lenovo laptops (Legion / LOQ / IdeaPad) Conservation Mode via \\.\EnergyDrv IOCTL.
/// Hardware EC persistent.
/// </summary>
public sealed class LenovoProvider : IBatteryChargeProvider
{
    private const string DevicePath = @"\\.\EnergyDrv";
    private const uint IoctlEnergyBattery = 0x831020F8;
    private const uint IoctlEnergyQuery = 0x831020FC;

    private const string ModeConservation = "Lenovo Conservation Mode";
    private const string ModeFull = "Lenovo Full Charge";

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile
    );

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(
        SafeFileHandle hDevice,
        uint dwIoControlCode,
        ref uint lpInBuffer,
        int nInBufferSize,
        out uint lpOutBuffer,
        int nOutBufferSize,
        out uint lpBytesReturned,
        IntPtr lpOverlapped
    );

    public ProviderCapabilities Capabilities { get; } = new(
        ProviderId: "lenovo-energydrv",
        VendorName: "Lenovo",
        ChannelName: "Lenovo EC",
        ControlKind: "modes",
        MinPercent: 60,
        MaxPercent: 100,
        SupportsBiosPassword: false,
        RequiresSoftwareDaemon: false,
        SupportsTopUp: true
    );

    public int Priority => 40;

    public bool CanHandle(string manufacturer)
    {
        if (!manufacturer.Contains("LENOVO", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        using var handle = OpenDevice();
        return !handle.IsInvalid;
    }

    public ChargePolicyState GetState()
    {
        try
        {
            using var handle = OpenDevice();
            if (handle.IsInvalid)
            {
                return Unavailable(@"未检测到 Lenovo ACPI Energy Driver（\\.\EnergyDrv）。");
            }

            uint input = 0x02;
            if (!DeviceIoControl(handle, IoctlEnergyQuery, ref input, sizeof(uint), out uint output, sizeof(uint), out _, IntPtr.Zero))
            {
                return Unavailable($"读取 Lenovo EC 状态失败（Win32 错误 {Marshal.GetLastWin32Error()}）。");
            }

            // Bit 5 (0x20) indicates Conservation Mode enabled
            var conservationOn = (output & 0x20) != 0;
            var current = conservationOn ? ModeConservation : ModeFull;

            return new ChargePolicyState(
                Available: true,
                Capabilities: Capabilities,
                CurrentMode: current,
                Options: [ModeConservation, ModeFull],
                ThresholdPercent: conservationOn ? 80 : 100,
                RawValue: $"EnergyDrv Flags=0x{output:X}",
                Error: null
            );
        }
        catch (Exception ex)
        {
            return Unavailable($"读取 Lenovo 状态失败：{ex.Message}");
        }
    }

    public ApplyPolicyResult SetMode(string modeValue, string? password = null)
    {
        var enableConservation = modeValue.Contains("Conservation", StringComparison.OrdinalIgnoreCase) ||
                                 modeValue.Contains("80", StringComparison.OrdinalIgnoreCase);

        try
        {
            using var handle = OpenDevice();
            if (handle.IsInvalid)
            {
                return new ApplyPolicyResult(false, false, -1, false, GetState(), "无法打开 Lenovo EnergyDrv 设备句柄。");
            }

            uint cmd = enableConservation ? 0x03u : 0x05u;
            var ok = DeviceIoControl(handle, IoctlEnergyBattery, ref cmd, sizeof(uint), out _, sizeof(uint), out _, IntPtr.Zero);
            var state = GetState();
            var target = enableConservation ? ModeConservation : ModeFull;
            var verified = ok && string.Equals(state.CurrentMode, target, StringComparison.OrdinalIgnoreCase);

            return new ApplyPolicyResult(
                Success: ok,
                Verified: verified,
                ReturnCode: ok ? 0 : Marshal.GetLastWin32Error(),
                NeedsPassword: false,
                State: state,
                Error: ok ? null : $"Lenovo IOCTL 写入失败（错误码 {Marshal.GetLastWin32Error()}）"
            );
        }
        catch (Exception ex)
        {
            return new ApplyPolicyResult(false, false, -1, false, GetState(), $"切换 Lenovo 养护模式失败：{ex.Message}");
        }
    }

    public ApplyPolicyResult SetThreshold(int percent, string? password = null) =>
        SetMode(percent <= 85 ? ModeConservation : ModeFull, password);

    public ApplyPolicyResult EnableFullCharge(string? password = null) => SetMode(ModeFull, password);

    private static SafeFileHandle OpenDevice() =>
        CreateFile(DevicePath, 0xC0000000u, 3u, IntPtr.Zero, 3u, 0x80u, IntPtr.Zero);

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

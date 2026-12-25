using System.Management;

namespace BatteryChargeMode.Services;

public sealed record BatteryInfo(
    bool Present,
    int ChargePercent,
    bool IsPluggedIn,
    bool IsCharging,
    string StatusText,
    double? VoltageV,
    int? HealthPercent,
    int? FullChargedCapacityMwh,
    int? DesignedCapacityMwh,
    double? PowerWatts,
    int? CycleCount
);

public sealed class BatteryInfoService
{
    public BatteryInfo GetBatteryInfo()
    {
        int percent = 0;
        bool present = false;
        bool isPluggedIn = false;
        bool isCharging = false;
        string statusText = "未检测到电池";
        double? voltageV = null;

        try
        {
            using var searcher = new ManagementObjectSearcher(
                @"root\CIMV2",
                "SELECT EstimatedChargeRemaining, BatteryStatus, DesignVoltage FROM Win32_Battery"
            );
            using var results = searcher.Get();

            foreach (ManagementBaseObject obj in results)
            {
                using (obj)
                {
                    present = true;
                    percent = Convert.ToInt32(obj["EstimatedChargeRemaining"] ?? 0);
                    var status = Convert.ToInt32(obj["BatteryStatus"] ?? 0);

                    // 2 = AC/Unknown/Not charging (plugged), 6/7/8/9 = Charging states
                    isPluggedIn = status is 2 or 6 or 7 or 8 or 9;
                    isCharging = status is 6 or 7 or 8 or 9;

                    statusText = status switch
                    {
                        1 => "使用电池供电",
                        2 => percent >= 99 ? "已充满 · 接通电源" : "已接通电源",
                        3 => "已充满",
                        4 => "电量低",
                        5 => "电量极低",
                        6 or 7 or 8 or 9 => "正在充电",
                        _ => isPluggedIn ? "已接通电源" : "使用电池供电",
                    };

                    if (obj["DesignVoltage"] is not null)
                    {
                        var mv = Convert.ToDouble(obj["DesignVoltage"]);
                        if (mv > 0) voltageV = Math.Round(mv / 1000.0, 2);
                    }

                    break;
                }
            }
        }
        catch
        {
            // Keep safe defaults
        }

        // Try extended root\wmi battery classes (usually available under admin)
        int? designedCap = null;
        int? fullChargedCap = null;
        double? powerWatts = null;
        int? cycleCount = null;

        try
        {
            using var s1 = new ManagementObjectSearcher(@"root\wmi", "SELECT DesignedCapacity FROM BatteryStaticData");
            foreach (ManagementBaseObject obj in s1.Get())
            {
                using (obj)
                {
                    var val = Convert.ToInt32(obj["DesignedCapacity"] ?? 0);
                    if (val > 0) designedCap = val;
                    break;
                }
            }
        }
        catch { }

        try
        {
            using var s2 = new ManagementObjectSearcher(@"root\wmi", "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity");
            foreach (ManagementBaseObject obj in s2.Get())
            {
                using (obj)
                {
                    var val = Convert.ToInt32(obj["FullChargedCapacity"] ?? 0);
                    if (val > 0) fullChargedCap = val;
                    break;
                }
            }
        }
        catch { }

        try
        {
            using var s3 = new ManagementObjectSearcher(@"root\wmi", "SELECT Charging, Discharging, ChargeRate, DischargeRate, Voltage, PowerOnline FROM BatteryStatus");
            foreach (ManagementBaseObject obj in s3.Get())
            {
                using (obj)
                {
                    var charging = Convert.ToBoolean(obj["Charging"] ?? false);
                    var discharging = Convert.ToBoolean(obj["Discharging"] ?? false);
                    var online = Convert.ToBoolean(obj["PowerOnline"] ?? false);
                    var chargeRate = Convert.ToInt32(obj["ChargeRate"] ?? 0);
                    var dischargeRate = Convert.ToInt32(obj["DischargeRate"] ?? 0);
                    var mv = Convert.ToDouble(obj["Voltage"] ?? 0);

                    if (mv > 0) voltageV = Math.Round(mv / 1000.0, 2);
                    if (online) isPluggedIn = true;
                    if (charging)
                    {
                        isCharging = true;
                        statusText = "正在充电";
                        if (chargeRate > 0) powerWatts = Math.Round(chargeRate / 1000.0, 1);
                    }
                    else if (discharging)
                    {
                        isCharging = false;
                        statusText = "使用电池供电";
                        if (dischargeRate > 0) powerWatts = -Math.Round(dischargeRate / 1000.0, 1);
                    }
                    else if (online)
                    {
                        isCharging = false;
                        statusText = percent >= 99 ? "已充满 · 接通电源" : "已接通电源 · 未充电";
                    }

                    break;
                }
            }
        }
        catch { }

        try
        {
            using var s4 = new ManagementObjectSearcher(@"root\wmi", "SELECT CycleCount FROM BatteryCycleCount");
            foreach (ManagementBaseObject obj in s4.Get())
            {
                using (obj)
                {
                    var val = Convert.ToInt32(obj["CycleCount"] ?? 0);
                    if (val > 0) cycleCount = val;
                    break;
                }
            }
        }
        catch { }

        int? healthPercent = (designedCap > 0 && fullChargedCap > 0)
            ? Math.Clamp((int)Math.Round(fullChargedCap.Value * 100.0 / designedCap.Value), 1, 100)
            : null;

        return new BatteryInfo(
            present,
            Math.Clamp(percent, 0, 100),
            isPluggedIn,
            isCharging,
            statusText,
            voltageV,
            healthPercent,
            fullChargedCap,
            designedCap,
            powerWatts,
            cycleCount
        );
    }
}

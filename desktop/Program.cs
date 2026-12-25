using System.Runtime.InteropServices;
using System.Text.Json;
using BatteryChargeMode.Services;
using BatteryChargeMode.Services.Providers;

namespace BatteryChargeMode;

internal static class Program
{
    private const string MutexName = @"Local\HPBatteryChargeMode_SingleInstance";

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    private static readonly JsonSerializerOptions CliJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    [STAThread]
    private static int Main(string[] args)
    {
        var settingsService = new AppSettingsService();
        var providerManager = new BatteryProviderManager(settingsService.Current.SoftwareTargetPercent);
        var batteryService = new BatteryInfoService();

        // Headless CLI mode: --status, --set <value>, --topup, --help
        if (IsCliInvocation(args))
        {
            AttachConsole(-1);
            return RunCli(args, providerManager, batteryService, settingsService);
        }

        using var mutex = new Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            var existing = FindWindow(null, "HP 电池充电模式");
            if (existing != IntPtr.Zero)
            {
                ShowWindow(existing, 9); // SW_RESTORE
                SetForegroundWindow(existing);
            }
            return 0;
        }

        ApplicationConfiguration.Initialize();

        var isDev = args.Any(a => a.Equals("--dev", StringComparison.OrdinalIgnoreCase));
        var startInTray = args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
        var taskService = new TaskSchedulerService();

        var context = new TrayAppContext(
            isDev,
            startInTray,
            providerManager,
            batteryService,
            taskService,
            settingsService
        );

        Application.Run(context);
        return 0;
    }

    private static bool IsCliInvocation(string[] args) =>
        args.Any(a =>
            a.Equals("--status", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--set", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--topup", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--register-task", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--unregister-task", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--help", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("-h", StringComparison.OrdinalIgnoreCase));

    private static int RunCli(
        string[] args,
        BatteryProviderManager providerManager,
        BatteryInfoService batteryService,
        AppSettingsService settingsService)
    {
        if (args.Any(a => a.Equals("--help", StringComparison.OrdinalIgnoreCase) || a.Equals("-h", StringComparison.OrdinalIgnoreCase)))
        {
            Console.WriteLine("""
BatteryChargeMode CLI
  --status                 Print current provider, policy, and battery telemetry as JSON
  --set <80|smart|100|N>   Set charging mode or percentage threshold (verified read-back)
  --password <pwd>         Optional BIOS administrator password for --set / --topup
  --topup                  Enable one-time 100% Top-Up (auto-restores previous limit when full)
  --tray                   Launch silently into system tray (no WebView2 until opened)
  --register-task          Register No-UAC Scheduled Task (+ optional --autostart)
  --unregister-task        Remove No-UAC Scheduled Task
""");
            return 0;
        }

        if (args.Any(a => a.Equals("--register-task", StringComparison.OrdinalIgnoreCase)))
        {
            var autoStart = args.Any(a => a.Equals("--autostart", StringComparison.OrdinalIgnoreCase));
            var createShortcut = !args.Any(a => a.Equals("--no-shortcut", StringComparison.OrdinalIgnoreCase));
            var status = new TaskSchedulerService().Configure(true, autoStart, createShortcut);
            Console.WriteLine(JsonSerializer.Serialize(status, CliJsonOptions));
            return string.IsNullOrEmpty(status.Error) ? 0 : 1;
        }

        if (args.Any(a => a.Equals("--unregister-task", StringComparison.OrdinalIgnoreCase)))
        {
            var status = new TaskSchedulerService().Configure(false, false, false);
            Console.WriteLine(JsonSerializer.Serialize(status, CliJsonOptions));
            return string.IsNullOrEmpty(status.Error) ? 0 : 1;
        }

        string? password = null;
        var pwdIdx = Array.FindIndex(args, a => a.Equals("--password", StringComparison.OrdinalIgnoreCase));
        if (pwdIdx >= 0 && pwdIdx + 1 < args.Length)
        {
            password = args[pwdIdx + 1];
        }

        if (args.Any(a => a.Equals("--status", StringComparison.OrdinalIgnoreCase)))
        {
            var payload = new
            {
                manufacturer = providerManager.Manufacturer,
                isAdmin = BridgeHandler.IsAdministrator(),
                policy = providerManager.GetState(),
                battery = batteryService.GetBatteryInfo(),
                settings = settingsService.Current,
            };
            Console.WriteLine(JsonSerializer.Serialize(payload, CliJsonOptions));
            return 0;
        }

        if (args.Any(a => a.Equals("--topup", StringComparison.OrdinalIgnoreCase)))
        {
            var before = providerManager.GetState();
            var res = providerManager.EnableFullCharge(password);
            if (res.Success)
            {
                settingsService.Update(s =>
                {
                    s.TopUpActive = true;
                    s.TopUpRestoreMode = before.CurrentMode;
                    s.TopUpRestoreThreshold = before.ThresholdPercent;
                });
            }
            Console.WriteLine(JsonSerializer.Serialize(res, CliJsonOptions));
            return res.Success ? 0 : 1;
        }

        var setIdx = Array.FindIndex(args, a => a.Equals("--set", StringComparison.OrdinalIgnoreCase));
        if (setIdx >= 0 && setIdx + 1 < args.Length)
        {
            var arg = args[setIdx + 1].Trim();
            ApplyPolicyResult res;
            if (int.TryParse(arg.TrimEnd('%'), out var pct))
            {
                res = providerManager.SetThreshold(pct, password);
            }
            else if (arg.Equals("smart", StringComparison.OrdinalIgnoreCase) || arg.Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                res = providerManager.SetThreshold(90, password);
            }
            else if (arg.Equals("full", StringComparison.OrdinalIgnoreCase))
            {
                res = providerManager.SetThreshold(100, password);
            }
            else if (arg.Equals("health", StringComparison.OrdinalIgnoreCase) || arg.Equals("maximize", StringComparison.OrdinalIgnoreCase))
            {
                res = providerManager.SetThreshold(80, password);
            }
            else
            {
                res = providerManager.SetMode(arg, password);
            }

            if (res.Success)
            {
                settingsService.Update(s =>
                {
                    s.TopUpActive = false;
                    s.TopUpRestoreMode = null;
                    s.TopUpRestoreThreshold = null;
                });
            }

            Console.WriteLine(JsonSerializer.Serialize(res, CliJsonOptions));
            return res.Success ? 0 : 1;
        }

        Console.Error.WriteLine("Invalid arguments. Use --help for usage.");
        return 2;
    }
}

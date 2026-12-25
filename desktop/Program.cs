using System.Runtime.InteropServices;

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

    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            var existing = FindWindow(null, "HP 电池充电模式");
            if (existing != IntPtr.Zero)
            {
                ShowWindow(existing, 9); // SW_RESTORE
                SetForegroundWindow(existing);
            }
            return;
        }

        ApplicationConfiguration.Initialize();

        var isDev = args.Any(a => a.Equals("--dev", StringComparison.OrdinalIgnoreCase));
        Application.Run(new MainForm(isDev));
    }
}

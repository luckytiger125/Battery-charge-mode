using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace BatteryChargeMode.Services;

public sealed record TaskStatusInfo(
    bool Registered,
    bool AutoStartEnabled,
    bool DesktopShortcutExists,
    string TaskName,
    string? Error
);

public sealed class TaskSchedulerService
{
    public const string TaskName = "HPBatteryChargeMode";
    private const string ShortcutFileName = "HP 电池充电模式.lnk";

    public TaskStatusInfo GetStatus()
    {
        try
        {
            var (exitCode, stdout, _) = RunSchtasks($"/Query /TN \"{TaskName}\" /XML");
            var shortcutExists = File.Exists(GetDesktopShortcutPath());

            if (exitCode != 0 || string.IsNullOrWhiteSpace(stdout))
            {
                return new TaskStatusInfo(false, false, shortcutExists, TaskName, null);
            }

            var hasLogonTrigger = stdout.Contains("<LogonTrigger>", StringComparison.OrdinalIgnoreCase);
            return new TaskStatusInfo(true, hasLogonTrigger, shortcutExists, TaskName, null);
        }
        catch (Exception ex)
        {
            return new TaskStatusInfo(false, false, false, TaskName, ex.Message);
        }
    }

    public TaskStatusInfo Configure(bool enabled, bool autoStartOnLogon, bool createDesktopShortcut)
    {
        try
        {
            if (!enabled)
            {
                var (delCode, _, delErr) = RunSchtasks($"/Delete /TN \"{TaskName}\" /F");
                // Ignore error if task already didn't exist
                if (delCode != 0 && !delErr.Contains("cannot find", StringComparison.OrdinalIgnoreCase) && !delErr.Contains("找不到", StringComparison.OrdinalIgnoreCase))
                {
                    return GetStatus() with { Error = $"移除计划任务失败：{delErr.Trim()}" };
                }

                return GetStatus();
            }

            var exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            {
                return GetStatus() with { Error = "无法获取当前可执行文件路径。" };
            }

            var currentUser = WindowsIdentity.GetCurrent().Name;
            var xml = BuildTaskXml(currentUser, exePath, autoStartOnLogon);
            var tempXml = Path.Combine(Path.GetTempPath(), $"hp_bhm_task_{Guid.NewGuid():N}.xml");

            try
            {
                File.WriteAllText(tempXml, xml, Encoding.Unicode);
                var (exitCode, _, stderr) = RunSchtasks($"/Create /TN \"{TaskName}\" /XML \"{tempXml}\" /F");
                if (exitCode != 0)
                {
                    return GetStatus() with { Error = $"注册计划任务失败：{stderr.Trim()}" };
                }
            }
            finally
            {
                if (File.Exists(tempXml))
                {
                    try { File.Delete(tempXml); } catch { }
                }
            }

            if (createDesktopShortcut)
            {
                CreateNoUacDesktopShortcut(exePath);
            }

            return GetStatus();
        }
        catch (Exception ex)
        {
            return GetStatus() with { Error = $"配置计划任务失败：{ex.Message}" };
        }
    }

    private static string BuildTaskXml(string userId, string exePath, bool includeLogonTrigger)
    {
        var escapedUser = SecurityElement.Escape(userId);
        var escapedExe = SecurityElement.Escape(exePath);
        var workingDir = SecurityElement.Escape(Path.GetDirectoryName(exePath) ?? string.Empty);

        var triggersBlock = includeLogonTrigger
            ? $"""
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
      <UserId>{escapedUser}</UserId>
      <Delay>PT5S</Delay>
    </LogonTrigger>
  </Triggers>
"""
            : "  <Triggers />";

        return $"""
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Description>HP 电池充电模式切换工具（管理员权限免 UAC 启动与可选开机自启）</Description>
  </RegistrationInfo>
{triggersBlock}
  <Principals>
    <Principal id="Author">
      <UserId>{escapedUser}</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>false</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
  </Settings>
  <Actions Context="Author">
    <Exec>
      <Command>{escapedExe}</Command>
      <WorkingDirectory>{workingDir}</WorkingDirectory>
    </Exec>
  </Actions>
</Task>
""";
    }

    private static void CreateNoUacDesktopShortcut(string exePath)
    {
        var shortcutPath = GetDesktopShortcutPath();
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null) return;

        dynamic? shell = Activator.CreateInstance(shellType);
        if (shell is null) return;

        try
        {
            dynamic shortcut = shell.CreateShortcut(shortcutPath);
            shortcut.TargetPath = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
            shortcut.Arguments = $"/Run /TN \"{TaskName}\"";
            shortcut.WorkingDirectory = Path.GetDirectoryName(exePath) ?? string.Empty;
            shortcut.Description = "HP 电池充电模式（免 UAC 快速启动）";
            shortcut.IconLocation = $"{exePath},0";
            shortcut.WindowStyle = 7; // Minimized so schtasks console doesn't flash
            shortcut.Save();
        }
        finally
        {
            if (shell is not null)
            {
                System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
            }
        }
    }

    private static string GetDesktopShortcutPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ShortcutFileName);

    private static (int ExitCode, string StdOut, string StdErr) RunSchtasks(string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "schtasks.exe"),
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("无法启动 schtasks.exe");
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(10_000);
        return (proc.ExitCode, stdout, stderr);
    }
}

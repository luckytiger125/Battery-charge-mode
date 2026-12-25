using BatteryChargeMode.Services;
using BatteryChargeMode.Services.Providers;

namespace BatteryChargeMode;

/// <summary>
/// Manages application lifecycle:
/// - Default (TrayResidentEnabled = false): popup-only, closes process when window closes.
/// - TrayResidentEnabled = true: disposes MainForm & WebView2 on window close (~6-8MB idle),
///   keeps a native NotifyIcon with quick-switch menu and lightweight background Top-Up/EC daemon.
/// </summary>
public sealed class TrayAppContext : ApplicationContext
{
    private readonly bool _isDev;
    private readonly BatteryProviderManager _providerManager;
    private readonly BatteryInfoService _batteryService;
    private readonly TaskSchedulerService _taskService;
    private readonly AppSettingsService _settingsService;
    private readonly Icon _appIcon;

    private MainForm? _mainForm;
    private NotifyIcon? _trayIcon;
    private System.Threading.Timer? _daemonTimer;
    private bool _exiting;

    public TrayAppContext(
        bool isDev,
        bool startMinimizedToTray,
        BatteryProviderManager providerManager,
        BatteryInfoService batteryService,
        TaskSchedulerService taskService,
        AppSettingsService settingsService)
    {
        _isDev = isDev;
        _providerManager = providerManager;
        _batteryService = batteryService;
        _taskService = taskService;
        _settingsService = settingsService;
        _appIcon = LoadAppIcon();

        var settings = _settingsService.Current;
        if (settings.TrayResidentEnabled || startMinimizedToTray)
        {
            EnsureTrayIcon();
        }

        // Start lightweight 30s background timer for Top-Up auto-restore & HP consumer EC enforcement
        _daemonTimer = new System.Threading.Timer(
            _ => RunBackgroundTick(),
            null,
            TimeSpan.FromSeconds(15),
            TimeSpan.FromSeconds(30)
        );

        if (!startMinimizedToTray)
        {
            ShowOrFocusWindow();
        }
    }

    public void ShowOrFocusWindow()
    {
        if (_mainForm is { IsDisposed: false })
        {
            if (_mainForm.WindowState == FormWindowState.Minimized)
            {
                _mainForm.WindowState = FormWindowState.Normal;
            }
            _mainForm.Show();
            _mainForm.Activate();
            return;
        }

        _mainForm = new MainForm(
            _isDev,
            _appIcon,
            _providerManager,
            _batteryService,
            _taskService,
            _settingsService,
            onTrayResidentChanged: HandleTrayResidentChanged,
            onStateMutated: RefreshTrayTooltipAndMenu
        );

        _mainForm.FormClosed += (_, _) =>
        {
            _mainForm = null;
            if (_exiting) return;

            var keepAlive = _settingsService.Current.TrayResidentEnabled ||
                            _providerManager.ActiveProvider.Capabilities.RequiresSoftwareDaemon;
            if (!keepAlive)
            {
                ExitApplication();
            }
            else
            {
                // Ensure tray icon is visible and force GC to reclaim WebView2 wrapper memory
                EnsureTrayIcon();
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, false);
            }
        };

        _mainForm.Show();
        _mainForm.Activate();
    }

    private void HandleTrayResidentChanged(bool enabled)
    {
        void Apply()
        {
            if (enabled)
            {
                EnsureTrayIcon();
            }
            else if (!_providerManager.ActiveProvider.Capabilities.RequiresSoftwareDaemon)
            {
                DisposeTrayIcon();
            }
        }

        if (_mainForm is { IsDisposed: false, InvokeRequired: true })
        {
            _mainForm.BeginInvoke(Apply);
        }
        else
        {
            Apply();
        }
    }

    private void EnsureTrayIcon()
    {
        if (_trayIcon is not null)
        {
            RefreshTrayTooltipAndMenu();
            return;
        }

        _trayIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = "HP 电池充电模式",
            Visible = true,
            ContextMenuStrip = BuildTrayMenu(),
        };

        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                ShowOrFocusWindow();
            }
        };

        RefreshTrayTooltipAndMenu();
    }

    private void DisposeTrayIcon()
    {
        if (_trayIcon is null) return;
        _trayIcon.Visible = false;
        _trayIcon.ContextMenuStrip?.Dispose();
        _trayIcon.Dispose();
        _trayIcon = null;
    }

    private ContextMenuStrip BuildTrayMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("打开控制面板", null, (_, _) => ShowOrFocusWindow());
        menu.Items.Add(new ToolStripSeparator());

        var caps = _providerManager.ActiveProvider.Capabilities;
        if (caps.ControlKind == "modes")
        {
            var state = _providerManager.GetState();
            foreach (var opt in state.Options)
            {
                var label = ShortLabel(opt);
                var item = new ToolStripMenuItem(label)
                {
                    Checked = string.Equals(state.CurrentMode, opt, StringComparison.OrdinalIgnoreCase),
                };
                item.Click += (_, _) => QuickSwitchMode(opt);
                menu.Items.Add(item);
            }
        }
        else
        {
            foreach (var pct in new[] { 60, 80, 100 })
            {
                var item = new ToolStripMenuItem($"限制 {pct}%");
                item.Click += (_, _) => QuickSwitchThreshold(pct);
                menu.Items.Add(item);
            }
        }

        menu.Items.Add(new ToolStripSeparator());
        var topUpItem = new ToolStripMenuItem("单次充满 100%（充满自动恢复）")
        {
            Checked = _settingsService.Current.TopUpActive,
        };
        topUpItem.Click += (_, _) => ToggleTopUpFromTray();
        menu.Items.Add(topUpItem);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出程序", null, (_, _) => ExitApplication());
        return menu;
    }

    private void RefreshTrayTooltipAndMenu()
    {
        if (_trayIcon is null) return;

        void UpdateUi()
        {
            if (_trayIcon is null) return;
            try
            {
                var bat = _batteryService.GetBatteryInfo();
                var state = _providerManager.GetState();
                var modeLabel = state.CurrentMode is not null ? ShortLabel(state.CurrentMode) : "未读取";
                var text = $"电池 {bat.ChargePercent}% · {modeLabel}";
                _trayIcon.Text = text.Length > 63 ? text[..63] : text;
                var oldMenu = _trayIcon.ContextMenuStrip;
                _trayIcon.ContextMenuStrip = BuildTrayMenu();
                oldMenu?.Dispose();
            }
            catch { }
        }

        if (_mainForm is { IsDisposed: false, InvokeRequired: true })
        {
            _mainForm.BeginInvoke(UpdateUi);
        }
        else
        {
            UpdateUi();
        }
    }

    private void QuickSwitchMode(string modeValue)
    {
        Task.Run(() =>
        {
            var res = _providerManager.SetMode(modeValue);
            if (res.Success)
            {
                _settingsService.Update(s =>
                {
                    s.TopUpActive = false;
                    s.TopUpRestoreMode = null;
                    s.TopUpRestoreThreshold = null;
                });
                ShowBalloon("充电模式已切换", $"已切换为：{ShortLabel(modeValue)}");
                RefreshTrayTooltipAndMenu();
            }
        });
    }

    private void QuickSwitchThreshold(int percent)
    {
        Task.Run(() =>
        {
            var res = _providerManager.SetThreshold(percent);
            if (res.Success)
            {
                _settingsService.Update(s =>
                {
                    s.SoftwareTargetPercent = percent;
                    s.TopUpActive = false;
                });
                ShowBalloon("充电上限已更新", $"已设置充电上限为 {percent}%");
                RefreshTrayTooltipAndMenu();
            }
        });
    }

    private void ToggleTopUpFromTray()
    {
        Task.Run(() =>
        {
            var settings = _settingsService.Current;
            if (settings.TopUpActive)
            {
                var res = !string.IsNullOrWhiteSpace(settings.TopUpRestoreMode) &&
                          _providerManager.ActiveProvider.Capabilities.ControlKind == "modes"
                    ? _providerManager.SetMode(settings.TopUpRestoreMode)
                    : _providerManager.SetThreshold(settings.TopUpRestoreThreshold ?? 80);

                if (res.Success)
                {
                    _settingsService.Update(s =>
                    {
                        s.TopUpActive = false;
                        s.TopUpRestoreMode = null;
                        s.TopUpRestoreThreshold = null;
                    });
                    ShowBalloon("已取消单次充满", "已恢复原护电池充电策略。");
                    RefreshTrayTooltipAndMenu();
                }
            }
            else
            {
                var before = _providerManager.GetState();
                var res = _providerManager.EnableFullCharge();
                if (res.Success)
                {
                    _settingsService.Update(s =>
                    {
                        s.TopUpActive = true;
                        s.TopUpRestoreMode = before.CurrentMode;
                        s.TopUpRestoreThreshold = before.ThresholdPercent;
                    });
                    ShowBalloon("已开启单次充满 100%", "电量充满后将自动切回原保护策略。");
                    RefreshTrayTooltipAndMenu();
                }
            }
        });
    }

    private void RunBackgroundTick()
    {
        if (_exiting) return;
        try
        {
            var battery = _batteryService.GetBatteryInfo();
            var settings = _settingsService.Current;

            if (settings.TopUpActive && battery.Present && battery.ChargePercent >= 99)
            {
                var res = !string.IsNullOrWhiteSpace(settings.TopUpRestoreMode) &&
                          _providerManager.ActiveProvider.Capabilities.ControlKind == "modes"
                    ? _providerManager.SetMode(settings.TopUpRestoreMode)
                    : _providerManager.SetThreshold(settings.TopUpRestoreThreshold ?? 80);

                if (res.Success)
                {
                    _settingsService.Update(s =>
                    {
                        s.TopUpActive = false;
                        s.TopUpRestoreMode = null;
                        s.TopUpRestoreThreshold = null;
                    });
                    ShowBalloon("单次充满已完成", "电量已满，已自动恢复原护电池上限。");
                    RefreshTrayTooltipAndMenu();
                }
            }
            else if (_providerManager.ActiveProvider.Capabilities.RequiresSoftwareDaemon && !settings.TopUpActive)
            {
                _providerManager.EnforceTick(battery, settings.SoftwareTargetPercent);
            }
        }
        catch { }
    }

    private void ShowBalloon(string title, string body)
    {
        if (_trayIcon is null) return;
        try
        {
            _trayIcon.ShowBalloonTip(3000, title, body, ToolTipIcon.Info);
        }
        catch { }
    }

    private void ExitApplication()
    {
        if (_exiting) return;
        _exiting = true;
        _daemonTimer?.Dispose();
        _daemonTimer = null;
        DisposeTrayIcon();
        if (_mainForm is { IsDisposed: false })
        {
            _mainForm.Close();
        }
        ExitThread();
    }

    private static Icon LoadAppIcon()
    {
        try
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(exePath))
            {
                var extracted = Icon.ExtractAssociatedIcon(exePath);
                if (extracted is not null) return extracted;
            }
        }
        catch { }

        return SystemIcons.Shield;
    }

    private static string ShortLabel(string raw) => raw switch
    {
        "Maximize Battery Health Management" => "限制 80%（保护电池）",
        "Let HP Manage My Battery Health" or "Let HP Manage My Battery Charging" => "HP 智能管理",
        "Minimize Battery Health Management" or "Maximize My Battery Duration" => "充满 100%（外出续航）",
        "Lenovo Conservation Mode" => "Lenovo 养护模式（~80%）",
        "Lenovo Full Charge" => "Lenovo 充满 100%",
        _ => raw,
    };
}

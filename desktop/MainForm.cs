using System.Runtime.InteropServices;
using BatteryChargeMode.Services;
using BatteryChargeMode.Services.Providers;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace BatteryChargeMode;

public sealed class MainForm : Form
{
    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HT_CAPTION = 0x2;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS
    {
        public int Left, Right, Top, Bottom;
    }

    private const int LogicalWidth = 440;
    private const int LogicalHeight = 696;
    private const int MinLogicalWidth = 400;
    private const int MinLogicalHeight = 560;

    private readonly bool _isDev;
    private readonly WebView2 _webView;
    private readonly BridgeHandler _bridge;

    public MainForm(
        bool isDev,
        Icon appIcon,
        BatteryProviderManager providerManager,
        BatteryInfoService batteryService,
        TaskSchedulerService taskService,
        AppSettingsService settingsService,
        Action<bool> onTrayResidentChanged,
        Action onStateMutated)
    {
        _isDev = isDev;

        Text = "HP 电池充电模式";
        Icon = appIcon;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(11, 12, 15);
        AutoScaleMode = AutoScaleMode.None;
        ApplyDpiScaledSize(DeviceDpi);
        MaximizeBox = false;
        ShowInTaskbar = true;
        DoubleBuffered = true;

        DpiChanged += (_, e) => ApplyDpiScaledSize(e.DeviceDpiNew);

        _bridge = new BridgeHandler(
            providerManager,
            batteryService,
            taskService,
            settingsService,
            beginDrag: () => BeginInvoke(BeginNativeDrag),
            minimize: () => BeginInvoke(() => WindowState = FormWindowState.Minimized),
            close: () => BeginInvoke(Close),
            onTrayResidentChanged: onTrayResidentChanged,
            onStateMutated: onStateMutated
        );

        _webView = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = Color.FromArgb(11, 12, 15),
        };

        Controls.Add(_webView);

        Load += async (_, _) => await InitializeWebViewAsync();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyDpiScaledSize(DeviceDpi);
        CenterToScreen();

        try
        {
            int dark = 1;
            DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

            int round = DWMWCP_ROUND;
            DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));

            var margins = new MARGINS { Left = 1, Right = 1, Top = 1, Bottom = 1 };
            DwmExtendFrameIntoClientArea(Handle, ref margins);
        }
        catch
        {
            // Ignore on older Windows builds
        }
    }

    private void ApplyDpiScaledSize(int dpi)
    {
        var scale = Math.Max(1.0, dpi / 96.0);
        MinimumSize = new Size(
            (int)Math.Round(MinLogicalWidth * scale),
            (int)Math.Round(MinLogicalHeight * scale)
        );
        ClientSize = new Size(
            (int)Math.Round(LogicalWidth * scale),
            (int)Math.Round(LogicalHeight * scale)
        );
    }

    private void BeginNativeDrag()
    {
        ReleaseCapture();
        SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HT_CAPTION, IntPtr.Zero);
    }

    private async Task InitializeWebViewAsync()
    {
        try
        {
            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HPBatteryChargeMode",
                "WebView2"
            );

            var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
            await _webView.EnsureCoreWebView2Async(env);

            var settings = _webView.CoreWebView2.Settings;
            settings.AreDefaultContextMenusEnabled = _isDev;
            settings.AreDevToolsEnabled = _isDev;
            settings.IsZoomControlEnabled = false;
            settings.IsStatusBarEnabled = false;
            settings.AreBrowserAcceleratorKeysEnabled = _isDev;

            _webView.CoreWebView2.WebMessageReceived += async (_, args) =>
            {
                var raw = args.WebMessageAsJson;
                var responseJson = await _bridge.HandleMessageAsync(raw);
                if (!_webView.IsDisposed && _webView.CoreWebView2 is not null)
                {
                    _webView.CoreWebView2.PostWebMessageAsJson(responseJson);
                }
            };

            if (_isDev)
            {
                _webView.CoreWebView2.Navigate("http://localhost:5173");
                return;
            }

            var wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
            if (!Directory.Exists(wwwroot))
            {
                MessageBox.Show(
                    $"未找到前端静态资源目录：\n{wwwroot}",
                    "电池充电模式",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                Close();
                return;
            }

            _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "app.local",
                wwwroot,
                CoreWebView2HostResourceAccessKind.Allow
            );
            _webView.CoreWebView2.Navigate("https://app.local/index.html");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"初始化界面失败，请确认已安装 Microsoft Edge WebView2 Runtime。\n\n{ex.Message}",
                "电池充电模式",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            );
            Close();
        }
    }
}

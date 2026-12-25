# Battery Charge Mode

一款轻量、丝滑的 **Windows 笔记本电池充电模式切换工具**，采用深色极简悬浮卡片设计与弹簧物理微交互（灵感参考 Hex / OpenCode），原生直连多品牌固件接口。

## 功能特性

- **多品牌固件 Provider 抽象层（自动探测）**：
  - **HP 商用本**（EliteBook / ProBook / ZBook）：`root\HP\InstrumentedBIOS` 读写 `Battery Health Manager`（限制 80% / HP 智能管理 / 充满 100%），写入后**自动回读 BIOS 校验**，支持 BIOS 管理员密码弹窗透传。
  - **HP 消费本**（OMEN / Victus / Pavilion / OmniBook）：`root\WMI\hpqBIntM`（Query `0x2B`）EC 禁充/复充控制 + 60%–100% 自定义上限滑块。
  - **ASUS**（ROG / TUF / ZenBook）：`root\WMI\AsusAtkWmi_WMNB` `DEVS(0x00120057, %)` 写入 40%–100% EC 持久上限。
  - **Lenovo**（Legion / LOQ / IdeaPad）：`\\.\EnergyDrv` IOCTL 切换电池养护模式（Conservation Mode）。
  - **Dell**（配合 Dell Command | Monitor）：`root\dcim\sysman` 读写 `PrimaryBattChargeCfg`。
- **单次充满 100%（Top-Up Mode）**：外出前一键临时充满 100%，电量充满后自动恢复原护电池上限，不再担心忘记切回。
- **可选轻量托盘常驻（按需释放 WebView2）**：默认即开即用弹窗（关闭即退出）；开启「轻量托盘常驻」后关闭窗口自动 `Dispose` 释放 WebView2 内存，仅留极轻原生托盘右键快切与后台自动恢复守护。
- **计划任务免 UAC 与开机自启**：一键注册 Windows 高权限计划任务并生成桌面免 UAC 快捷方式，可选登录 5 秒后免 UAC 自动拉起。
- **CLI 无头模式**：支持命令行零界面毫秒切换，方便接入快捷键工具或自动化脚本。

## 下载与安装

前往 [GitHub Releases](https://github.com/luckytiger125/hp-battery-charge-mode/releases) 下载对应版本（均已内置 .NET 运行时，**无需额外安装依赖**）：

- **安装包（推荐）**：`BatteryChargeMode-v*-Setup-win-x64.exe` — 安装至固定目录，向导内置「免 UAC 桌面快捷方式」「开机免 UAC 自启」勾选，支持 Windows「应用和功能」一键干净卸载（自动清理计划任务）。
- **便携绿色版**：`BatteryChargeMode-v*-Portable-win-x64.zip` — 解压即用，无需安装。

## CLI 命令行用法

```powershell
BatteryChargeMode.exe --status          # 输出当前品牌、通道、电量与策略 JSON
BatteryChargeMode.exe --set 80          # 切换至 80% / 保护模式
BatteryChargeMode.exe --set smart       # 切换至智能管理（若支持）
BatteryChargeMode.exe --set 100         # 切换至充满 100%
BatteryChargeMode.exe --topup           # 开启单次充满 100%（充满后自动恢复）
BatteryChargeMode.exe --tray            # 静默启动至系统托盘（不创建 WebView2）
```

## 技术栈

- **桌面外壳与后端**：.NET 10 (C#) + Microsoft Edge WebView2 + `System.Management` (WMI) + Win32 IOCTL
- **前端界面与动效**：React 19 + TypeScript + Vite + Tailwind CSS v4 + Motion (`motion/react`) + Lucide Icons
- **CI/CD**：GitHub Actions（推送 `v*` 标签自动构建发布 Windows `win-x64` Release）

## 本地开发与打包

```powershell
# 一键构建前端 + 发布桌面端可执行文件至 dist\BatteryChargeMode.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 前端独立预览（内置 Mock 数据，支持顶部一键切换「离散卡片 / 自由滑块」形态预览）
cd frontend; npm install; npm run dev
```

## License

[MIT](./LICENSE)

# HP Battery Charge Mode

一款轻量、丝滑的 **HP 笔记本电池充电模式切换工具**（Windows），直连 HP BIOS `Battery Health Manager` 接口，采用深色极简悬浮卡片设计与弹簧微交互。

## 功能特性

- **直连 HP BIOS WMI（`root\HP\InstrumentedBIOS`）**：一键切换三种充电策略，并在每次写入后**自动回读 BIOS 校验**是否真正生效：
  - **长期插电 · 限制 80%**（`Maximize Battery Health Management`）
  - **HP 智能管理**（`Let HP Manage My Battery Health` / `Let HP Manage My Battery Charging`）
  - **外出使用 · 充满 100%**（`Minimize Battery Health Management` / `Maximize My Battery Duration`）
- **实时硬件遥测**：展示当前电量、充放电状态与功率（W）、电压（V）、电池健康度（满充/设计容量）、循环次数以及当前 BIOS 原始键值。
- **Hex 风格丝滑动效**：
  - `80% 保护上限` 动态刻度线与充电流光；
  - 共享元素弹簧滑块（`layoutId`）与底部变形状态胶囊；
  - 尊重系统 `prefers-reduced-motion` 设置。
- **计划任务免 UAC 与开机自启**：
  - 一键注册 Windows 高权限计划任务，自动在桌面生成免 UAC 快捷方式；
  - 支持开启「开机登录免 UAC 自动启动」。
- **即开即用**：无边框 Windows 11 原生圆角窗口，关闭或按 `Esc` 立即退出进程，不常驻后台占用内存。

## 技术栈

- **桌面外壳与后端**：.NET 10 (C#) + Microsoft Edge WebView2 + `System.Management` (WMI)
- **前端界面与动效**：React 19 + TypeScript + Vite + Tailwind CSS v4 + Motion (`motion/react`) + Lucide Icons

## 环境要求

- Windows 10 / 11（支持 `Battery Health Manager` 的 HP 笔记本，如 EliteBook / ProBook / ZBook 等）
- Microsoft Edge WebView2 Runtime（Windows 11 默认自带）
- 构建源码需要：Node.js 20+、.NET 10 SDK

## 本地开发与打包

### 1. 一键构建发布

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

构建完成后，可执行文件位于 `dist\BatteryChargeMode.exe`。

### 2. 前端独立预览（内置 Mock 数据）

```powershell
cd frontend
npm install
npm run dev
```

浏览器访问 `http://localhost:5173` 即可在非管理员环境下预览全部交互与动效。

## 常见问题

- **为什么首次运行需要管理员权限？**  
  读写 HP BIOS 的 `root\HP\InstrumentedBIOS` WMI 命名空间需要管理员权限。首次打开后可在底部「免 UAC 启动与电池详情」中开启计划任务免 UAC 启动。
- **切换 80% 模式后电量还是 100%？**  
  BIOS 切换会立即生效，但硬件不会主动放电；拔掉电源使用至低于 80% 后再插电，就会稳定保持在约 80% 上限。
- **返回错误码 6？**  
  通常表示 BIOS 设置了管理员密码或公司 IT 策略锁定了该选项。

## License

[MIT](./LICENSE)

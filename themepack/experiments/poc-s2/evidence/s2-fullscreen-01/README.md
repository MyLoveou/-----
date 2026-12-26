# S2 fullscreen-01 · Host 全屏暂停/恢复策略（`wallpaper.pause.fullscreen` 首切片）

> 2026-12-27 · VM 26300.9457 / 1920×1080 / 100% DPI；Host 新 build（含全屏检测）**73,561,851 B sha256 `77b8785bfb62c1d4940ae9f3b5575529d6e145980b521e37e5a3d4ef1463bb3f`**。**不是 S2 go。**

## 新能力（Host `--watch`）

- 在 `RunWatch` 循环中每 150ms 检测前景窗口：若**非 shell 类窗口覆盖其整个显示器**（`GetForegroundWindow` + `MonitorFromWindow` + `GetMonitorInfo.rcMonitor`，容差 1px；排除 Progman/WorkerW/Shell_TrayWnd/Windows.UI.Core.CoreWindow 等）→ 通过 IPC `set_property pause true`，日志 `fullscreen.pause fg=<class>|<title>`，状态 `phase=fullscreen-paused`；前景离开全屏 → `pause false`、日志 `fullscreen.resume fg=...`、状态回 `playing/recovered`。
- 代码：`../../host/ThemePack.S2Host/Program.cs`（`IsFullscreenForeground` + `RunWatch`）。

## 结果（`fullscreen-log.txt` + `host-state/host-log.txt`）

- playing：`mpv CPU 3.890625→10.640625`（2s，delta **6.75**）；`01-playing.png`。
- 显示 WinForms TopMost 无边框最大化窗口 `S2 Fullscreen Pause Test`：
  - host log：`fullscreen.pause fg=WindowsForms10.Window.8.app...|S2 Fullscreen Pause Test`；
  - `state phase=fullscreen-paused time_pos=4.700`（`02-fullscreen-paused.png`，窗口覆盖）；
  - **mpv CPU 15.265625→15.265625（2s，delta 0）** → 已暂停解码/渲染。
- 关闭全屏窗口：host log `fullscreen.resume fg=Shell_TrayWnd|`；`state phase=playing time_pos=4.733`；`03-after-fullscreen-closed.png` 视频重新可见；**mpv CPU 20.296875→28.234375（2s，delta 7.938）** → 恢复播放；`04-resumed-later.png`。
- Host 28s 正常退出，exit 0，mpv=0；`05-after-stop.png` 默认桌面；VM restore clean + probe。

## 限制

- 全屏窗口是 **WinForms 模拟**（TopMost 无边框最大化），不是真实全屏游戏/独占 DirectX/全屏视频；未测真实游戏、HDR、多屏（检测只按窗口所在显示器的 `rcMonitor`）、DPI 变化。
- 排除了 `Windows.UI.Core.CoreWindow` 等 shell 类（Start/搜索/UWP 全屏不触发暂停）；未测 UWP 全屏应用。
- 仅单次 2s CPU 粗测；`Get-Process.CPU` 不是性能结论；无音频（mpv `--mute=yes`）。
- 未测锁屏/解锁、睡眠、Win+Tab 任务视图；未接 Supervisor 事件/电源事件；WorkerW 残留等限制仍在。
- **不是产品 worker，不是 S2 go；H3/SPI 仍待 ADR-001/002。**

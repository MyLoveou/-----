# S2 desktop-01 · Win+D 显示桌面 + 顶层全屏窗口行为（无暂停策略）

> 2026-12-27 · VM 26300.9457 / 1920×1080 / 100% DPI；Host `--watch-seconds 32` + 真实 mpv `--wid=0`。**不是 S2 go。**

## 结果

- playing：`fg=Shell_TrayWnd`，可见顶层 `Shell_TrayWnd / Progman`，`mpv=1`；`01-playing.png` 视频在图标下。
- **Win+D**：`fg=Progman`；`mpv=1`；`02-after-wind.png` **视频仍在桌面图标之下可见**（时间码继续走）；再按 Win+D 恢复（`fg=Shell_TrayWnd`，`03-after-wind-again.png` 视频继续）。→ Win+D 不终止 mpv/不丢桌面层。
- **顶层全屏窗口**（WinForms 无边框最大化 TopMost，标题 `S2 Fullscreen Test`）：窗口覆盖桌面/视频（`04-fullscreen-window.png`、`05-fullscreen-later.png`）；`mpv` 仍存活；`mpv CPU 32.375→40.156`（2s 内继续增长）→ **视频仍在后台解码，Host 当前没有 `wallpaper.pause.fullscreen` 策略**（设计 04 的 pause/fullscreen 能力未实现）。
- 关闭全屏窗口后：`fg=Shell_TrayWnd`，`06-after-fullscreen.png` 视频重新可见。
- Host 到 32s 正常退出（exit 0，mpv=0）；`07-after-stop.png` 默认桌面；final tops `Shell_TrayWnd / Progman`。
- VM 后已 restore clean + probe（`restore-clean-log.txt`、`vm-after-restore-probe.txt`）。

## 限制

- 用 WinForms 顶层全屏窗口**模拟**全屏应用，不是真实全屏游戏/视频/独占 DirectX；未测锁屏/解锁、睡眠、Win+Tab 任务视图、多屏/DPI。
- `mpv CPU` 仅 2 个时间点粗测（`Get-Process.CPU`），非性能结论；只说明“仍在解码”。
- **没有实现全屏暂停/恢复**（`wallpaper.pause.fullscreen`）；未验证 `--wid=0` 在 Win+D 后与恢复的长时间稳定性；仅一次。
- 不是产品 worker；不是 S2 go；H3/SPI 仍待 ADR-001/002。

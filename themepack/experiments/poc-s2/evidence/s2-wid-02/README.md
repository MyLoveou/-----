# S2 wid-02 · `--wid=0` 下桌面图标可操作 + 不抢焦点 + 退出清理

> 2026-12-27 · VM 26300.9457 / 1920×1080 / 100% DPI。验证 H3（mpv native desktop mode）动态壁纸时桌面图标仍可用。

## 结果

- 启动 `mpv --wid=0 ... test-pattern.mp4`（Aurora 无关；纯 mpv 探针）：
  - 启动后 `foreground=Shell_TrayWnd`（任务栏；mpv 未抢焦点）；可见顶层仅 `Progman`（无 mpv 顶层窗/无任务栏按钮）。
  - `01-video-under-icons.png`：视频在图标之下；回收站/Edge 图标可见（与 `s2-wid-01/01-wid0.png` 一致）。
- **双击回收站图标 (36,36)** → `foreground=CabinetWClass | 回收站 - 文件资源管理器`；`02-after-icon-doubleclick.png`：文件资源管理器窗口正常打开在视频之上，图标双可点；视频继续在壁纸层（未被破坏）。
- Alt+F4 关闭回收站窗口 → 前景 `Windows.UI.Core.CoreWindow | 新通知`（OneDrive/通知），无异常。
- 停止 mpv → 可见顶层只剩 `Progman`；`03-after-stop.png` 桌面恢复默认壁纸、图标正常；无 mpv 顶层/任务栏残留。
- 日志：`icons-log.txt`（前台、可见顶层、shot 记录）。

## 限制

- 只测了双击回收站；未系统测右键桌面菜单、拖选、Watcher/拖拽、所有图标、Explorer 重启后图标/视频恢复、锁屏/全屏/多屏、任务视图/Win+D。
- 未测 Host 自己的暂停/恢复/监控；只是 mpv --wid=0 探针。不是 S2 go。

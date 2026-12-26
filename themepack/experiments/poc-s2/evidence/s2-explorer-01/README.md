# S2 explorer-01 · Explorer 重启时 mpv（`--wid=0`）的行为与重启后重新挂载

> 2026-12-27 · VM 26300.9457 / 1920×1080 / 100%。**探针（非 Host 自恢复）；证明 Explorer 重启后 `--wid=0` 能重新挂载，但旧 mpv 会退出。**

## 结果

- 重启前：`Progman=0x10100 pid=3420` → `DefView`/`FolderView`/`WorkerW(pid 3420)`/`mpv(pid 7888)`；`mpv procs=1`；前景 `Shell_TrayWnd`；`01-before.png` 视频在图标下。
- **杀 Explorer**（`Stop-Process explorer -Force`，pid 3420）：新 Explorer **pid 6332** 自动拉起；新 `Progman=0x600CE pid=6332`；树：`DefView`/`FolderView`/`WorkerW(pid 6332)`，**旧 mpv 7888 已退出**（`mpv procs=0`；无 mpv 子窗）；`02-after-explorer-restart.png` / `03-...later.png` 为默认壁纸（4.75 MB）。
- **重新启动 mpv `--wid=0`（pid 8436）**：新树出现 `WorkerW(pid 6332)` + `mpv(pid 8436, title=ThemePackS2Mpv, vis=True)`；`05-after-relaunch.png` / `06-relaunch-later.png` 视频再次在图标之下（0.92/0.88 MB）；`07-after-final-stop.png` 恢复默认壁纸。
- `explorer-log.txt` 完整记录 pid/hwnd/树/截图；`restore-clean-log.txt`、`vm-after-restore-probe.txt`：VM 最终恢复 clean 并 probe。
- 结论：**Explorer 重启会带走旧 mpv（exit 退出），需要 Host 检测并重新拉起 mpv；重新拉起 `--wid=0` 在新 Explorer/新 Progman 下可用**。Host 自动恢复验证见 `../s2-recover-01/`。

## 限制

- 只杀了一次 Explorer（单屏/100%）；未测反复重启、Explorer 卡死、Win+D/任务视图、锁屏、全屏、长跑。
- 屏幕在 Explorer 重启到重新挂载之间有约数秒没有视频（`02/03` 默认壁纸）——这是恢复窗口；Host 不能做到零中断（本轮未评估双代/预挂载）。
- 非 Host；仅探针。

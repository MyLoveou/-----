# S2 host-01 · 自研薄 Host PoC：启动 mpv `--wid=0` + 私有 IPC + 播放/暂停/恢复/停止

> 2026-12-27 · VM `THEMEPACKLAB` / 26300.9457 / 1920×1080 / 100% DPI / clean 起点。**PoC 薄 Host（H3 路线），还不是产品 worker；不是 S2 go。**

## Host

- 代码：`../../host/ThemePack.S2Host/`（C# / .NET 10 / win-x64，WinExe 无面板、无 WPF、无控制台；`--wid=0` 启动真实 mpv + 私有 named-pipe `\\.\pipe\themepack-wallpaper-<pid>` JSON IPC + `time-pos`/`pause`/`quit` + 状态文件 + 日志）。
- 本轮 `s2-host-01` 使用初版动态 Host：单文件自包含 `ThemePack.S2Host.exe` 73,553,659 B，sha256 `f151aea856e99b9e3156e32c0dc7f055eeda411cfa740fc1b80e599a07b8305b`（之后加静态模式/CLI 分支的最终 exe 见 `../s2-static-07/README.md`；动态路径未改）。
- 构建（主机 `.tools/dotnet`，SDK 10.0.405）：`dotnet publish ... -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o artifacts/s2-host`。VM 未装 .NET（自包含）。
- 场景：`--mpv C:\ThemePack\s2\mpv.exe --video C:\ThemePack\s2\test-pattern.mp4 --state-dir <out> --playing-ms 6500 --paused-ms 6500 --resumed-ms 4000`；控制器 `../../controller-host.ps1` 以 hidden 计划任务（`/IT`，中等完整性）启动，轮询 `state.txt` 在 phase 切点截图。

## 结果

- `controller-log.txt`：`host started` → `phase=playing`（`mpv=1`、`fg=Shell_TrayWnd`、可见顶层仅 `Progman`）→ `paused` → `resumed` → `stopping` → `stopped`（`mpv=0`）→ `host exited=True exitCode=0` → `mpv procs after=0`、`tops after=Progman | Program Manager`。全程**前景 Shell_TrayWnd、无 mpv 顶层窗/任务栏按钮**（H3 与 `s2-wid-01` 一致）。
- `host-log.txt`：
  - `phase=playing start time-pos=0.300` → 6.5s 后 `end time-pos=0.600 delta=0.300`（**注意**：6s 视频 loop，6.5s 后时间回绕；所以这里的 delta 不代表没播放，见截图差分）。
  - `ipc set_property pause=True -> {"request_id":6,"error":"success"}`；`phase=paused start time-pos=0.600` → `end time-pos=0.600 delta=0.000`（**暂停保持**）。
  - `ipc set_property pause=False ...success`；`phase=resumed start time-pos=0.967` → `end time-pos=5.033 delta=4.067`（恢复播放、时间前进）。
  - `phase=stopped mpv exit=0 alive=False`（IPC `quit` 后正常退出，无强杀）。
- 截图像素差分（crop 400,200–1400,800，避开 toast/时钟）：
  - `01-playing-a` vs `02-playing-b`：meanDiff **6.665**（播放中画面在动）
  - `03-paused-a` vs `04-paused-b`：meanDiff **0.000**、max **0**（暂停帧完全冻结）
  - `03-paused-a` vs `05-resumed`：meanDiff **4.414**（恢复后画面重新变化）
  - `06-stopped.png`：默认桌面壁纸回归（4.75 MB，无视频）。
- `01-playing-a.png`：真实 test-pattern 视频在桌面图标之下，回收站/Edge/了解此图片可见；`06-stopped.png` 恢复默认。
- 冷启动：`host start` 06:00:52.72 → `mpv started` 06:01:07.16（约 **14.4s**），为单文件自包含首次解压/启动开销；未做热启动/优化/性能结论。
- VM 后已 `Restore-VMCheckpoint clean` 并 probe（`vm-after-restore-probe.txt`、`restore-clean-log.txt`）。

## 限制

- **PoC**，在 `experiments/`，未接入 `ThemePack.Supervisor`/Job/协议/状态机/Baseline；不是产品 worker；无正式 hidden message window/事件循环（WinExe 直接运行）。
- 只跑一个固定 scenario；未测 **Explorer 重启**、锁屏/解锁、全屏游戏/视频、睡眠、Win+D/任务视图、多屏/DPR、长跑/泄漏；未测 `WorkerW` 残留与 Explorer 交互；未做 pause/resume 对系统全屏策略的接入。
- 单 VM/单屏/100%；VM 的 `mpv-out` 显示 `[vo/gpu-next/d3d11] Using a software adapter`，不是 GPU 性能结论；`--wid=0` 属 H3（mpv 自带 desktop mode），**偏离设计 H1/H2，需 ADR/评审**。
- 退出清理：日志/probe 显示 mpv 进程 0、可见顶层仅 Progman；未 dump Progman 子窗树确认 WorkerW 是否隐藏残留。
- 不是 S2 go。

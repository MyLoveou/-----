# S2 recover-01 · Host `--watch` 自动检测 mpv 退出并在 Explorer 重启后重新挂载

> 2026-12-27 · VM 26300.9457 / 1920×1080 / 100%；Host PoC 自恢复验证。**不是产品 worker/不是 S2 go。**

## 新能力

- `ThemePack.S2Host.exe --watch-seconds 28 --recovered-hold-seconds 5 ...`：
  - 启动 mpv `--wid=0` + IPC；若播放中 mpv 意外退出（Explorer 重启会令旧 mpv 退出），写 `phase=recovering`，约 700ms 后重新启动 mpv `--wid=0`、重新连接新私有 pipe、等首帧，写 `phase=recovered`；恢复后保持 5s 再 `quit` 正常收尾。
  - 最新 host 构建：73,561,851 B，sha256 `dfb35b9fd8e2eb321322d116b9ad207d12b6ba2f135391b5d25945aa5dcc9ed9`；源码 `../../host/ThemePack.S2Host/Program.cs`（`RunWatch`）。
- 控制器 `../../controller-recover.ps1`（hidden 计划任务）：在 `playing` 截图后 `Stop-Process explorer -Force`；等新 Explorer；在 `recovering/recovered/stopped` 截图与记录。

## 结果（`controller-recover-log.txt`、`host-log.txt`）

- 06:16:50.418 host 启动；06:16:50.948 `phase=playing launch=1 pid=10912`；`fg=Shell_TrayWnd`，tops=`Shell_TrayWnd; Progman`。
- 06:16:52.11 杀 Explorer（pids=6332）；06:16:53.40 新 Explorer **pids=8892**；旧 mpv `Exiting...`（host 日志 52.163；host 53.72 检测 `mpv exited unexpectedly launch=1 exit=0; scheduling relaunch`）。
- 06:16:54.44 新 mpv `pid=9156`；06:16:55.06 `phase=recovered launch=2 pid=9156 time-pos=0.433`；06:17:00.29 quit；`phase=stopped mpv exit=0 alive=False`；`host exited=True exitCode=0`；`mpv procs after=0`；`tops=Shell_TrayWnd; Progman`。
- 截图：
  - `01-playing-before.png`（0.86 MB，视频在图标下）；
  - `02-after-explorer-restart.png`（4.75 MB，**默认壁纸——恢复窗口**）；
  - `04-recovered.png`（0.87 MB，**视频重新在图标之下**）；`05-recovered-later.png`（0.97 MB，播放中）；
  - `06-stopped.png`（4.75 MB，恢复默认壁纸）。
- 像素差分（crop 400,200–1400,800）：before vs recovered **3.87**（都是视频，不同帧）；after-restart vs recovered **117.185**；recovered vs later **6.064**（恢复后在播放）；recovered vs stopped **117.185**。
- 本轮 host 启动几乎即时（50.42→50.47s），对比 `s2-host-01` 首次冷启动 ~14.4s（自包含单文件首次解压/缓存）；**不作性能结论**。

## 限制

- 只验证“**mpv 退出 → 重新拉起**”这一条恢复路径；若 mpv 挂住不退出、Explorer 重建但 mpv 仍存活等情形未处理；无指数退避（固定 700ms、最多 5 次）、无健康状态机、无 Supervisor/Job/Baseline 接线。
- 恢复窗口约 2–3s 无视频（02 默认壁纸）；无预挂载/双代/无感切换。
- 只杀一次 Explorer（单屏/100%）；未测锁屏/全屏/Win+D/任务视图/睡眠/多屏/长跑；未做 WorkerW 残留、Explorer 不同版本行为。
- 不是产品 worker；不是 S2 go；H3/SPI 偏差仍需 ADR。

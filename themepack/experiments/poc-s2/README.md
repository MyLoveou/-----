# M0 S2 · 壁纸：目标 build 26300.9457 桌面树 + 真实 mpv 表面判别（第 1 轮，未成立）

> 状态：**S2 进行中（H3 `mpv --wid=0` 成立；薄 Host PoC 启动/私有 IPC/播放/暂停/恢复/停止已验证；Explorer 重启后旧 mpv 退出、Host watch 自动重启 mpv 并恢复视频；静态兜底 registry+SPI set/restore 验证；IDesktopWallpaper 在 Desktop Spotlight 下失败；锁屏/全屏/长稳、Supervisor/Job/Baseline 接线、H3/SPI ADR 仍未做）**。**不是 S2 go；D04 暂不触发（存在可行动态路线）；H3 偏离设计 H1/H2 需 ADR/评审。**

## 本轮做了什么

- 隔离 VM `THEMEPACKLAB` / Windows 11 专业版 26H2 **26300.9457** / 1920×1080 / 100% DPI / clean 起点。
- **真实 mpv**：`mpv v0.42.0-269-gafd386480`（shinchiro winbuild `20261210`：`mpv-x86_64-20261210-git-afd386480c.7z`，34,578,079 B，sha256 `f91b579ecbbf620c7dcd4de100e5a79589fb5ea224e9d2e95c78c792d5eea63a`；解压 `mpv.exe` 123,271,680 B）；测试媒体 `test-pattern.mp4`（FFmpeg testsrc2 1280×720/30fps/6s，1,063,716 B，自生成，无版权素材）。仅 D3D 真实视频表面（非 GDI 色块）。
- **桌面树探测**（`evidence/s2-desktop-probe-01/`；脚本 `desktop-probe.ps1`）：见下。
- **路线 A（经典 0x052C+WorkerW）**：向 Progman 发 `0x052C(0xD,0x1)` → `SendMessageTimeout` 返回 0、树不变；无“DefView 后顶层 WorkerW”可用；**不成立（本 build）**。
- **路线 A′ raised 挂载**（`evidence/s2-attach-03/`、`s2-attach-04/`；脚本 `mpv-raise-probe.ps1`、`mpv-raise-probe2.ps1`）：
  - 用真实 mpv 顶层窗（H1：`--no-config --loop-file=inf --no-osc --no-border --force-window=yes --volume=0 --mute=yes --title=ThemePackS2Mpv --geometry=1920x1080+0+0 test-pattern.mp4`），Host/脚本在 `SetParent` 前设 `WS_EX_LAYERED`+alpha255 与 `WS_CHILD`，`SetParent(mpv, Progman)`，`SetWindowPos(mpv, DefView, 0,0,1920,1080, NOACTIVATE|FRAMECHANGED|SHOWWINDOW)` → 树/样式/矩形均正确（parent=Progman、完整 1920×1080、z 序在 DefView 之下），**截图仍是默认桌面壁纸、无视频像素**（2.5s/5s 两次）。
  - 去掉 `WS_EX_LAYERED`（plain `WS_CHILD` of Progman，DefView 之下）→ 同样无视频像素。
  - plain `WS_CHILD` of DefView、置于 FolderView/SysListView32 之下 → 同样无视频像素。
  - 对照：mpv 顶层窗在图标**之上**时视频可见但盖住桌面（`s2-attach-02/02-raised-attached.png`；`WS_EX_LAYERED` + 错位/NOZORDER 的对照），**不可接受**（不是图标之下）。
- **E 反向控管实验（naive）**（`evidence/s2-reverse-01/`；脚本 `mpv-reverse-probe.ps1`）：`SetParent(DefView → mpv 顶层窗)`，图标可见但视频区域**全黑**（mpv rect 变 1834×1032；两次截图相同），随后 `SetParent(DefView → Progman)` 恢复（树恢复）。**此 naive 方式不成立**；未做更复杂的 E/DComp。
- 所有测试后 `Restore-VMCheckpoint -Name clean` 并 probe（`vm-after-restore-probe.txt`：Dotnet 未装、102.06 GB、IP 172.31.174.196、仅 clean）；主机真实壁纸/输入法/注册表未动，`小狼皮肤` 未动。

## 关键事实（目标 build 26300.9457）

- `Progman`（0x10100）`style=0x96000000 ex=0x00200080`（**WS_EX_NOREDIRECTIONBITMAP** + 0x80）；唯一子窗 `SHELLDLL_DefView`（ex=0x00080000 **WS_EX_LAYERED**，1920×1080）+ `SysListView32/FolderView` 图标；**Progman 下没有 WorkerW 子窗**。
- 顶层有 10 个 `WorkerW`，pid 3420（+1 个 pid 7124），全部 **不可见、无子窗**、`rect=(0,0)-(136,39)` 或 (0,0,0,0)；没有承载 DefView 的 WorkerW。→ raised desktop 形态，经典 A 路径不适用。
- `0x052C` 发送后无变化（SendMessageTimeout false）。
- raised A′ 下真实 mpv 画面不合成（与调研中 26H2 的 BagIdea .10075/.10251 报告一致）；本 build **9457** 被验证：不是“状态对就可见”，必须看像素（`desktop-baseline` 与 attach 截图）。
- 桌面树探测细节见 `evidence/s2-desktop-probe-01/desktop-tree.txt`；`s2-attach-03/attach-log.txt`、`s2-attach-04/attach-log.txt`、`s2-reverse-01/reverse-log.txt`。

## 2026-12-27 round 2 · 关键发现：`mpv --wid=0`（H3，mpv 自带 desktop mode）成立

- 在 clean 26300.9457 VM 上直接给真实 mpv 传 **`--wid=0`**（`--no-config --loop-file=inf --no-osc --no-input-default-bindings --no-border --force-window=yes --volume=0 --mute=yes --title=ThemePackS2Mpv --geometry=1920x1080+0+0 test-pattern.mp4`）：
  - mpv **自己创建 `WorkerW` 子窗（0x40340，Progman 子窗）并把 mpv 子窗（0x40346）挂在其中**；`SHELLDLL_DefView` 在其上。
  - **`evidence/s2-wid-01/01-wid0.png`：真实 test-pattern 视频在桌面图标之下可见**（回收站/Edge/“了解此图片”在视频上可见、任务栏正常）；无 mpv 顶层可见窗/任务栏按钮；前景 Shell_TrayWnd（不抢焦点）。
  - `evidence/s2-wid-02/`：**双击回收站图标 → 资源管理器正常打开**（`CabinetWClass | 回收站 - 文件资源管理器`），视频继续在壁纸层；Alt+F4 关闭；停止 mpv 后可见顶层仅 `Progman`、桌面恢复默认壁纸/图标正常（`03-after-stop.png`）。
  - 对照（`s2-wid-01`）：WorkerW 已存在后 `--wid=Progman` + 手动 z 序也能显示在图标下（`02-wid-progman.png`）；`--wid=DefView` 视频可见但**图标消失**（`04-wid-defview.png`，拒绝）。
  - 与首轮 `s2-attach-03/04`（宿主自己 SetParent 且无 WorkerW → 无像素）相比：`--wid=0` 让 mpv 创建 WorkerW 并自建 D3D 子窗后合成成功。**所以 26300.9457 上真实 mpv 动态壁画存在可行路线，不是“动态不可行”。**
- **路线偏离**：设计首选 H1（mpv 顶层 + Host SetParent）/H2（Host 容器 + `--wid`）；本轮成立的是 **H3 = mpv 自带 `--wid=0` desktop mode**，Host 只做启动/私有 IPC/暂停恢复/清理/检测。需记 ADR/评审；后续薄 Host 将围绕 H3 实现并再评估 H1/H2（或 DComp）是否有必要。
- **还没做（不是 S2 go）**：自研薄 Host（.NET 10 + Win32：隐藏消息窗、mpv 子进程/IPC、Start/Stop/pause/resume、事件、cleanup、Explorer 重启恢复）；静态 `IDesktopWallpaper` 设置/读取/恢复兜底；Explorer 重启/锁屏/全屏/睡眠/多屏/DPR/长跑；与 Supervisor/Job/Baseline 接线；真实“桌面图标点击/右键/框选”矩阵（本轮只测双击回收站）；性能/GPU 记录。`WorkerW` 残留（mpv 退出后 Explorer 拥有的空 WorkerW）是否长期无害待 Host 测试。
- 证据：`evidence/s2-wid-01/README.md`、`evidence/s2-wid-02/README.md`；脚本 `mpv-wid-probe.ps1`、`mpv-wid-icons.ps1`。

## 2026-12-27 round 3 · 薄 Host PoC（H3）+ 静态兜底

- **薄 Host PoC**：`host/ThemePack.S2Host/`（C#/.NET 10 win-x64，WinExe；无 WPF/无面板；真实 mpv `--wid=0` + 私有 named pipe JSON IPC + `time-pos`/`pause`/`quit` + 状态文件/日志；单文件自包含 73.5 MB，VM 未装 .NET）。`controller-host.ps1` 启动并轮询 `state.txt` 截图。
  - `evidence/s2-host-01/`：`phase=playing → paused → resumed → stopped`；`pause=True` 后 time-pos delta **0.000**，恢复后 delta **4.067**；截图差分 playing-a/b **6.665**、paused-a/b **0.000**、paused→resumed **4.414**；全程前景 `Shell_TrayWnd`、可见顶层仅 `Progman`、无 mpv 顶层/任务栏按钮；`quit` 后 mpv 正常退出 exit=0；`mpv procs after=0`；停止后默认壁纸恢复。**H3 动态路线通过薄 Host 复验。**
  - 冷启动约 14.4s（单文件自包含首次启动/解压）；未优化/未测热启动；`time-pos` 6s 循环会回绕（playing delta 0.3 不代表暂停/静止，用截图差分与 paused delta 0 判定）。
  - 限制：PoC 在 experiments；未接 Supervisor/Job/协议/Baseline；未测 Explorer 重启/锁屏/全屏/Win+D/多屏/长跑；未 dump WorkerW 子窗树。**不是产品 worker，不是 S2 go。**
- **静态兜底**：`evidence/s2-static-07/`（`controller-static.ps1` + host `--static-set`/`--static-restore`）：
  - **registry baseline + `SystemParametersInfo(SPI_SETDESKWALLPAPER)`** 设置/恢复成功：baseline/default Spotlight → test-pattern（`02-static-set.png` 图标之下可见；baseline vs set diff **116.7**）→ restore 原 Spotlight 壁纸（diff **3.845**）；registry after-set/restore 正确；`static-baseline.json` 首写不覆盖。
  - **IDesktopWallpaper 在 Desktop Spotlight 下失败**：修正 CLSID（`C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD`）后 COM 可创建；`GetWallpaper` 空串；`SetWallpaper` 返回 S_OK 但屏幕变黑（static-02..06 失败尝试已删除，记录见 README）；最后用 SPI 保证静态路径。**IDesktopWallpaper 未成立**，需后续或 ADR 接受 SPI。
  - 最终 host exe 73,557,755 B sha256 `46cac0e4…`（含静态模式）；host-01 使用的初版 exe 73,553,659 B sha256 `f151aea8…`（动态路径后未改）。
  - 限制：静态只 1 个 PNG、未接 theme pack/Supervisor/Baseline、未测多屏/HDR/幻灯片/Explorer 重启/与动态切换。
- VM 最终恢复 clean 并 probe（`s2-host-01/vm-after-restore-probe.txt`）；主机真实壁纸/输入法/注册表未动，`小狼毫皮肤/` 未动。

## 2026-12-27 round 4 · Explorer 重启行为 + Host 自动恢复（watch）

- **探针** `evidence/s2-explorer-01/`（`explorer-restart-probe.ps1`）：杀 Explorer（pid 3420）→ 新 Explorer pid 6332、新 Progman 0x600CE；**旧 mpv 自动退出**（`mpv procs=0`）；期间 `02/03` 截图默认壁纸。重新启动 mpv `--wid=0` → 新树 `WorkerW(pid 6332)+mpv(pid 8436)`，`05-after-relaunch.png` 视频重新在图标下；停止后默认壁纸。→ Explorer 重启会带走旧 mpv，**必须由 Host 检测并重新拉起**；重挂 `--wid=0` 在新 Explorer 下成立。
- **Host watch 自动恢复** `evidence/s2-recover-01/`（`controller-recover.ps1`；host `--watch-seconds 28 --recovered-hold-seconds 5`；最新 build 73,561,851 B sha256 `dfb35b9f…`）：playing（launch=1 pid 10912）→ 杀 Explorer → 旧 mpv exit=0、host 检测 `mpv exited unexpectedly` → `phase=recovering` → 新 mpv（pid 9156，launch=2）→ `phase=recovered` → 保持 5s → quit → stopped、host exit 0、`mpv procs after=0`、tops 仅 Shell_TrayWnd/Progman。
  - 截图：`01-playing-before`（视频）→ `02-after-explorer-restart`（**默认壁纸，恢复窗口**）→ `04-recovered`（**视频在图标下**）→ `06-stopped`（默认壁纸）；差分：before↔recovered 3.87、after-restart↔recovered 117.185、recovered↔later 6.064、recovered↔stopped 117.185。
  - 恢复窗口约 2–3s（02 默认壁纸），无预挂载/双代/无感切换；只处理“mpv 退出→重拉”，未处理挂住/Explorer 重建但 mpv 存活；固定 700ms、最多 5 次重拉；无 Supervisor/Job/Baseline 状态机；只杀一次 Explorer（单屏/100%）。
- VM 最终恢复 clean 并 probe（`s2-recover-01/vm-after-restore-probe.txt`）；主机真实壁纸/输入法/注册表未动，`小狼毫皮肤/` 未动。

## 2026-12-27 round 5 · Win+D / 顶层全屏窗口行为（`evidence/s2-desktop-01/`）

- Host+mpv playing → **Win+D**：`fg=Progman`、`mpv=1`，`02-after-wind.png` 视频仍在图标下可见；再 Win+D 恢复（`03-after-wind-again.png`）。→ Win+D 不终止 mpv、不丢桌面层。
- **顶层全屏窗口**（WinForms topmost 无边框，模拟全屏应用）：覆盖画面；`mpv` 存活，`mpv CPU 32.375→40.156`（2s）→ **仍在后台解码**；**未实现 `wallpaper.pause.fullscreen` 策略**。关闭后 `06-after-fullscreen.png` 视频重新可见。
- Host 32s 正常退出 exit 0、mpv=0、`07-after-stop.png` 默认桌面；VM restore clean + probe。
- 限制：全屏窗口是模拟，不是真实独占游戏/视频；未测锁屏/解锁/睡眠/Win+Tab/多屏；无暂停策略；仅一次；不是 S2 go。

## 2026-12-27 round 6 · Host 全屏暂停/恢复策略（`evidence/s2-fullscreen-01/`）

- 新 Host build `77b8785b…`（73,561,851 B）在 `--watch` 循环每 150ms 检测前景窗口：非 shell 类窗口覆盖其显示器 `rcMonitor` → IPC `pause true`、日志 `fullscreen.pause fg=...`、状态 `fullscreen-paused`；离开全屏 → `pause false`、`fullscreen.resume`、状态回 `playing/recovered`。
- 实测：playing mpv CPU delta over 2s **6.75**；WinForms TopMost 无边框全屏窗口出现 → `fullscreen.pause fg=WindowsForms10...|S2 Fullscreen Pause Test`，state `fullscreen-paused time_pos=4.700`，**mpv CPU delta 0**（15.265625→15.265625）；关闭 → `fullscreen.resume fg=Shell_TrayWnd`，state `playing time_pos=4.733`，视频恢复，**CPU delta 7.938**（20.296875→28.234375）；Host 28s exit 0、mpv=0。
- 限制：WinForms 模拟全屏（非真实独占游戏/全屏视频）；排除 `Windows.UI.Core.CoreWindow`（Start/UWP 全屏不触发）；未测多屏/DPI 变化/锁屏/睡眠/Win+Tab；CPU 2 点粗测非性能结论；无音频；未接 Supervisor 事件。**S2 未 go；H3/SPI 待 ADR。**
- 证据 `evidence/s2-fullscreen-01/README.md`。

## 结论（当前）

- **A（经典 WorkerW）/ A′（raised 子窗，真实 mpv/H1 直接挂载）在本 build 首次探针不成立**；E 的 naive 反向也不成立。尚未评估：**DComp 宿主**（按 06 在只 GDI/layered 不合成时先评估）、H2 `--wid` 容器、其它 z-order/样式组合、不同视频/硬解设置。不能凭当前证据断言 26300.9457 上动态壁纸“绝无可能”，但**离 S2 go 很远**。
- 按设计：若动态整体不成立 → **D04 范围门**（由用户批准 v1 static-only 或动态后置/实验）；**不自行删能力/不静默降级**。下一轮先做：静态 `IDesktopWallpaper` 设置/恢复兜底、DComp/H2 宿主评估、Explorer 重启/清理；然后给 D04 结论建议。本轮**没有**构建正式壁纸薄宿主；只做了判别探针。
- **不是 S2 go；不是 D04 最终结论；G1 未评审。** S2 继续 active。

## 文件

- `desktop-probe.ps1`、`mpv-raise-probe.ps1`、`mpv-raise-probe2.ps1`、`mpv-reverse-probe.ps1` + `run-*.ps1`（计划任务；`powershell.exe -WindowStyle Hidden` 避免脚本控制台遮挡；`/IT`，本轮 S2 任务未用 `/RL HIGHEST`，以接近中等完整性）。
- `evidence/s2-desktop-probe-01/`：树 dump、baseline 截图、restore/probe。
- `evidence/s2-attach-02/`：顶层/图标之上可见对照（不可接受）。
- `evidence/s2-attach-03/`：layered raised 子窗（DefView 之下）→ 无视频像素。
- `evidence/s2-attach-04/`：plain Progman 子窗 / DefView 子窗 → 无视频像素。
- `evidence/s2-reverse-01/`：naive 反向（DefView→mpv）→ 图标在、视频黑；恢复验证。
- `restore-clean-log.txt`、`run-*.txt`：恢复与运行日志。

## 复现要点 / 坑

- 本 VM 的 `FindWindow("Progman", $null)` 在 PowerShell 里 `$null` 可能变空串导致找不到（Progman 标题非空）；用 C# helper `FindWindow("Progman", null)`。`SetWindowPos` 要 `SWP_NOACTIVATE(0x10)|SWP_FRAMECHANGED(0x20)|SWP_SHOWWINDOW(0x40)`，不要误带 `SWP_NOMOVE(0x2)`/`SWP_NOZORDER(0x4)`（否则位置不改、insert-after 失效；会变成“视频盖图标”的假象）。
- scheduled task 的 PowerShell 控制台会出现在前台；用 `-WindowStyle Hidden` 并把 OneDrive/SystemSettings 杀掉再截图。
- `Try/Catch/Finally` 中必须把 `DefView` 还回 `Progman`；本轮恢复后树与退出前一致（`05-after-stop.png`）。
- 必须在**干净 VM**做；所有 SetParent/0x052C 只在隔离 VM。

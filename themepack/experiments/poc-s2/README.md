# M0 S2 · 壁纸：目标 build 26300.9457 桌面树 + 真实 mpv 表面判别（第 1 轮，未成立）

> 状态：**S2 进行中（仅完成桌面树/第一种挂载路线的真表面判别；A 路线在本 build 的首次探针未成立，尚未做 DComp/E 完整评估、静态 IDesktopWallpaper 兜底与宿主）**。**不是 S2 go，不是 D04 结论，不静默降级为 static-only。**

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

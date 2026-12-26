# S2 wid-01 · mpv 自带桌面模式 `--wid=0`：目标 build 26300.9457 上真实视频在图标之下

> 2026-12-27 · VM `THEMEPACKLAB` / 26300.9457 / 1920×1080 / 100% DPI，clean 起点。**这是本轮关键突破：找到一条可行的真实 mpv 视频挂载路线（mpv native desktop mode，记为 H3），但还不是薄宿主/S2 go。**

## 结论

- 给 **真实 mpv** `v0.42.0-269-gafd386480` 传 **`--wid=0`**（mpv 自带 desktop mode）：
  - mpv 自己向 Progman 发 spawn/找/建 **WorkerW 子窗**：`Progman → WorkerW (0x40340, style=0x58000000) → mpv (0x40346, style=0x58000000, ex=0x4)`；`SHELLDLL_DefView` 仍在它上面。
  - **截图 `01-wid0.png`：真实 test-pattern 视频铺满屏幕、回收站/Edge/“了解此图片”图标在视频之上可见、任务栏正常**；mpv 顶层无可见窗口（仅隐藏 `mpv-smtc`，无任务栏按钮）；前景是 Shell_TrayWnd（mpv 不抢焦点）。
  - 停止 mpv 后（`06-after-stop.png`）：桌面回到默认壁纸、图标可见、无 mpv；WorkerW 子窗仍留在 Progman 下（Explorer 拥有，空/无害；下次 `--wid=0` 可复用）。
- 对照：
  - **`--wid=Progman`**（在前一步 WorkerW 已存在后）：mpv 顶层无 WorkerW 也可作为 Progman 子窗、`SetWindowPos(after=DefView)` 后视频在图标之下可见（`02-wid-progman.png`）；**是否在无 WorkerW 的干净树上也成立未测**，不作为独立路线结论。
  - **`--wid=DefView`**：`04-wid-defview.png` 视频可见但**桌面图标不显示**（DefView 子窗内 z 序导致图标不可见），**拒绝**。
- 与之前 `s2-attach-03/04` 的差异：之前 H1/H2 由宿主自己 `SetParent(mpv, Progman)` 未创建 WorkerW → raised 下无像素；`--wid=0` 让 mpv 创建 WorkerW 后，真实 mpv D3D 表面被合成。因此 **不是“9457 不能动态壁纸”**；是“我们手写 H1/H2 attach 未成立，mpv 原生 desktop mode 成立”。
- 设计此前首选 H1/H2；本轮实际有效的是 **H3 = mpv 自带 `--wid=0` 桌面挂载**（host 只负责启动/私有 IPC/暂停/恢复/清理/检测）。这是路线偏离，需记录 ADR/评审；本轮先以证据为准。

## 证据

- `01-wid0.png`：`--wid=0` 视频在图标之下（回收站/Edge/了解此图片可见）。
- `02-wid-progman.png` / `03-wid-progman-later.png`：WorkerW 存在后 `--wid=Progman` + 手动 z 序 → 视频在图标之下。
- `04-wid-defview.png` / `05-wid-defview-later.png`：`--wid=DefView` → 图标不可见（拒绝）。
- `06-after-stop.png`：停止后恢复桌面。
- `wid-log.txt`：完整树/样式/矩形/pid/前台；`restore-clean-log.txt`、`vm-after-restore-probe.txt`。

## 限制（还不是 S2 go）

- 只是 **mpv 原生 desktop mode 路线判别**；尚未构建自研薄 Host（.NET 10 + Win32 隐藏消息窗/事件），未验证 pause/resume 与全屏、Explorer 重启、锁屏/解锁、睡眠、DPR/多屏、长跑/清理；未做静态 `IDesktopWallpaper` 兜底；未验证与 Supervisor/Job/状态/Baseline 的接线。
- `--wid=0` 是否在所有启动顺序/Explorer 重启后稳定、WorkerW 残留是否影响其他壁纸/Explorer，需要 Host 级测试。
- 单 VM/单屏/100% DPI；VM 无 GPU 虚拟化性能结论；不做 Lively 对照。
- 不是 S2 go；D04 暂不触发（发现可行动态路线），但 H3 偏离设计 H1/H2 需 ADR/评审。

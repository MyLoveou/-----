# ADR-001 · S2 动态壁纸挂载路线：H3（mpv 原生 desktop mode `--wid=0`）

> 状态：**Proposed（待 G1/用户批准；未定为基线）** · 2026-12-27 · 关联 S2。

## 背景

- 设计 04 首选 **H1**（mpv 顶层窗 + Host `SetParent`），**H2**（Host 容器 + mpv `--wid`）对照。
- 目标 build **26300.9457** 为 raised desktop：`Progman ex=0x00200080`（含 `WS_EX_NOREDIRECTIONBITMAP`），`SHELLDLL_DefView` 为其 `WS_EX_LAYERED` 子窗，Progman 下无 WorkerW 子窗，顶层 WorkerW 全隐藏无子窗；`0x052C` 超时/树不变（`themepack/experiments/poc-s2/evidence/s2-desktop-probe-01/`）。
- 本轮实测：H1/H2 由宿主手写 `SetParent`（未创建 WorkerW）→ 真实 mpv D3D 视频无像素；顶层/盖图标不可接受；naive E 反向（DefView→mpv）视频黑（`s2-attach-03/04/`, `s2-reverse-01/`）。
- 随后发现：给真实 mpv 传 **`--wid=0`**（mpv 自带 desktop mode），mpv 自己创建 `Progman → WorkerW → mpv` 子窗，真实视频在图标之下可见；图标可操作；不抢焦点；退出恢复；Explorer 重启后旧 mpv 退出、Host watch 自动重拉恢复（`s2-wid-01/`, `s2-wid-02/`, `s2-explorer-01/`, `s2-host-01/`, `s2-recover-01/`）。

## 提议决定

1. **S2 动态视频 route 采用 H3**：`wallpaper.native` 的薄 Host 以 `mpv --wid=0` 启动真实 mpv，由 mpv 自身处理桌面挂载；Host 负责启动/私有命名管道 IPC/暂停恢复/停止/日志/Explorer 重启检测重拉/清理。不再由 Host 手写 `SetParent`。
2. **不采用** H1/H2 作为 v1 实现；不采用 E 反向；**DComp 宿主未评估**（在 H3 成立后暂不需要；若 H3 被否决，再按 04 先评 DComp 或走 D04 static-only 范围门）。
3. 静态兜底见 **ADR-002**；当动态失败/不可用时用静态 route。
4. mpv 版本、参数、许可、`--wid=0` 依赖 `WorkerW` 的行为写入构建/许可元数据与风险清单（当前 PoC 用 shinchiro winbuild `mpv-x86_64-20261210-git-afd386480c.7z`，sha256 `f91b579e…`；mpv 为独立进程、不改其源码）。

## 证据与已知限制

- 成立：真实 mpv `--wid=0` 视频在图标之下（`s2-wid-01/01-wid0.png`）；双击回收站打开资源管理器（`s2-wid-02/02-after-icon-doubleclick.png`）；Host `--watch` 自动重拉（`s2-recover-01/`，约 2–3s 恢复窗口）。
- 限制/未验证：锁屏/解锁、全屏游戏/视频、Win+D/任务视图、睡眠、多屏/混合 DPI、长跑/内存泄漏；mpv 挂住不退出时的恢复；WorkerW 残留（Explorer 拥有空 WorkerW）长期影响；与 Supervisor/Job/Baseline 接线；产品化 Host/隐藏消息窗/事件循环；VM 无 GPU（软件解码，**不作性能结论**）。
- **H3 依赖 mpv 自身对 26H2 桌面树的处理（未公开/易变）与 `--wid=0` 语义**；mpv 升级可能改变行为；是设计 04 H1/H2 之外的偏差，必须评审。

## 后果

- 若批准：S2 动态路线继续产品化（Explorer/显示/锁屏/暂停策略、Supervisor 接线、回归），D04 不触发。
- 若否决：S2 只能走 **D04 范围门**（用户批准 v1 static-only 或动态后置/实验）；不得静默降级或切回 Lively。
- 当前 **S2 未 go**；本 ADR 未批准前，`experiments/poc-s2` 只是 PoC 证据。

## 关联

- `themepack/experiments/poc-s2/README.md`、`evidence/s2-wid-01/README.md`、`s2-wid-02/README.md`、`s2-host-01/README.md`、`s2-explorer-01/README.md`、`s2-recover-01/README.md`。

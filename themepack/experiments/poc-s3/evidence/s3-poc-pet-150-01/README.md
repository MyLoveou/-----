# S3 poc-pet-150-01 · pet per-pixel alpha + 完整 layout-edit 流程 @ 150% DPI（144 DPI）

> 2026-12-27 · VM `THEMEPACKLAB` / 26300.9457 / 1920×1080 / **150% DPI（AppliedDPI=144）** / S3 PoC build `ThemePack.S3PoC.exe` 131,576,649 B sha256 `4b9f8611…`。**pet 150% 已补；仍不是 S3 go。**

## 设置

- clean VM → `DpiValue=2`（`setdpi-150-reboot.ps1`）→ reboot → `query-dpi`：`AppliedDPI=144`、`DpiValue=2`、explorer 重启（`dpi-before.txt`）。
- 传输 **全部 S3 运行文件**（exe + `D3DCompiler_47_cor3.dll`、`PenImc_cor3.dll`、`PresentationNative_cor3.dll`、`vcruntime140_cor3.dll`、`wpfgfx_cor3.dll`、pdb；共 6 个运行依赖）。首次仅传 exe 时 app 未能启动（controller 超时）；补齐后重复运行成功（首轮 `99-error.png` 已删）。
- `controller-s3-pet150.ps1` = `controller-s3.ps1` 改 outDir；坐标全部来自 `state.json` 的物理 px 字段（`petOpaquePx/petTransparentPx/widgetRectPx/handleRectPx`），自动适配 DPI。

## 结果（`controller-s3-log.txt`）

- ready：`dip=968,500,280,140`，**`rectPx=1452,750,1872,960`**（280×140 DIP ×1.5 = 420×210 px），`workAreaPx=0,0,1920,1008`。
- **pet**：`rect=210,210,510,510`（200 DIP ×1.5=300 px）；`opaquePx=360,360` 点击 → `petClicks=1 targetClicks=0`，前景仍 Target；`transparentPx=225,225` 点击 → `petClicks=1 targetClicks=1`（`target-log: count=1 x=150.0 y=150.0`）→ **150% 下 per-pixel alpha 命中/透明穿透成立**。
- 普通态点击穿透：widget 中心 `(1662,855)` → `targetClicks 1→2`，前景 Target。
- `begin`：`phase=editing`，`handlePx=1845,933,1899,987`；拖拽 (-180,+90) → `previewed`，`dip=848,532,280,140`、`rectPx=1272,798,1692,1008`；**preview 期间 rev=1 epoch=1、profile offset 仍 -48,-48（仅内存）**。
- `commit`：`committed`，`profile.revision=2 offset=-228,0`、`active.epoch=2 geometryOffset=-228,0`；提交后点击穿透恢复：新中心 `(1482,903)` → `targetClicks 2→3`。
- `cancel`：拖拽 (+120,-60) 后 `cancel` → `rectAfter=1272,798,1692,1008` 与 commit 后一致，`rev=2 epoch=2` 不变。
- clamp：拖拽 (+1200,+900) → `rect=1499,798,1919,1008`、`workArea=0,0,1920,1008`、**within=True**；cancel 恢复。
- quit：`app exited=True exitCode=0`；`10-after-quit.png`。
- VM 最终 `Restore-VMCheckpoint clean` + probe（Dotnet 未装、102.06 GB、仅 clean；`restore-clean-log.txt`、`vm-after-restore-probe.txt`）。

## 限制

- 单次运行；150% 下文字仍有首轮记录的截断（未改布局）；200% 不可达（VM 单模式 1920×1080）；未测运行期 DPI 切换/多屏/混合 DPI。
- **owner 仍是 harness Target**；hidden owner/`WM_DPICHANGED` 对照未做；真实 Supervisor/Job/Baseline/回滚/崩溃恢复/TTL 未接；仅单 widget/单覆盖层；未测 Win+D/开始菜单/任务栏遮挡。
- pet 仅点击命中，无拖动/动画/多 pet；**不是 S3 go**。

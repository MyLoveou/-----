# S3 PoC 100% DPI · WPF 透明窗点击穿透 + Manager 覆盖层 + layout-edit 最小链路

> 2026-12-27 · VM 26300.9457 / 1920×1080 / 96 DPI / clean。**S3 首轮 PoC，不是产品 worker，不是 S3 go。**

- 代码/方法/限制见 `../../README.md`；controller log/截图/s3-log/state/profile/active/target-log 在本目录。
- 关键结果：
  - ready：widget rectPx=(1592,844)-(1872,984)，workArea=(0,0,1920,1032)，dip=96/scale=1.0；fg=`ThemePack S3 Target`。
  - 普通态在 widget 中心 (1732,914) 真实点击 → `target-log`: `target click count=1 x=1732.0 y=914.0`；targetClicks 0→1；前景仍 Target；`01-normal.png`、`02-after-clickthrough.png`。
  - `begin`：editMode=True；handle=(1854,966)-(1890,1002)；`03-edit.png`（虚线参考框 + 橙色手柄）；fg 仍 Target。
  - 拖手柄 (-180,+90)px → `previewed` dip=(1412,892)，rectPx=(1412,892)-(1692,1032)；rev=1/epoch=1 未变；profile offset 仍 -48,-48；targetClicks 仍 1；`04-dragging.png`、`05-previewed.png`。
  - `commit`：rev 1→2、epoch 1→2、offset -228,0；editMode=False；`06-committed.png`。
  - 提交后新中心 (1552,962) 点击 → targetClicks 1→2；前景仍 Target；`07-after-commit-clickthrough.png`。
  - 再 begin、拖 (+120,-60) → preview (1532,832)-(1812,972)；`cancel` → 回 (1412,892)-(1692,1032)，rev=2/epoch=2 不变；`08-cancelled.png`。
  - 再 begin、拖 (+1200,+900) → preview (1639,892)-(1919,1032) 在 workArea (0,0,1920,1032) 内；`09-clamped-preview.png`；cancel 恢复。
  - `quit` exit 0；`10-after-quit.png`；VM 恢复 clean（`restore-clean-log.txt`、`vm-after-restore-probe.txt`）。
- 未做：pet per-pixel alpha、toolwindow/DPICHANGED 对照、200%、多屏、Win+D/开始菜单/任务栏遮挡、真实 Supervisor/Job/Baseline、性能长稳；测试 harness 用 Target 作为 owner；生产 hidden owner 方案未验证。

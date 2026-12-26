# S3 PoC 150% DPI · WPF 透明窗点击穿透 + Manager 覆盖层 + layout-edit 最小链路

> 2026-12-27 · VM 26300.9457 / 1920×1008 工作区 / **144 DPI（150%）** / `PerMonitorV2`。**S3 首轮 PoC；不是 S3 go。** 设置方法：`PerMonitorSettings\...\DpiValue=2` + 重启；`AppliedDPI=144`。

- 代码/方法/限制见 `../../README.md`；`controller-s3-150.ps1` 用 `s3-poc-150-01` 输出；截图/log/state/profile/active/target-log 在本目录。
- 关键结果：
  - ready：dpi=144 scale=1.500；initial dip=(968,500) 280×140 → rectPx=(1452,750)-(1872,960)；workArea=(0,0,1920,1008)；右/下余 48 px。
  - 普通态点击中心 (1662,855) → target-log `x=1108.0 y=570.0`（WPF DIP = 物理/1.5）；targetClicks 0→1；前景仍 Target；`01-normal.png`、`02-after-clickthrough.png`。
  - 编辑 handle=(1845,933)-(1899,987)；拖 (-180,+90)px → preview dip=(848,532) rect=(1272,798)-(1692,1008)；rev/epoch=1；profile offset -48,-48；`03-edit.png`、`04-dragging.png`、`05-previewed.png`。
  - commit → rev 1→2、epoch 1→2、offset **-228,0**（与 100% 一致）；`06-committed.png`；提交后点击 (1482,903) → targetClicks 1→2。
  - 再 begin、拖 (+120,-60) → preview (1392,738)-(1812,948)；cancel → 回 (1272,798)-(1692,1008)，rev/epoch 不变；`08-cancelled.png`。
  - 再 begin、拖 (+1200,+900) → preview (1499,798)-(1919,1008) 在 workArea (0,0,1920,1008) 内；`09-clamped-preview.png`；cancel 恢复；`quit` exit 0；`10-after-quit.png`。
  - 150% 下 280 DIP 宽的小窗文案有截断（`click-thr…`），未调宽/字体；200% 本 VM 不可达，未测。
- VM 测试后恢复 clean（`restore-clean-log.txt`、`vm-after-restore-probe.txt`）。
- 未做：pet per-pixel alpha、toolwindow/DPICHANGED 对照、运行期 DPI 切换、多屏/混合 DPI、真实 Supervisor/Job/Baseline、性能长稳；不是 S3 go。

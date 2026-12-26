# S3 PoC 04 · 100% DPI（含 pet per-pixel alpha 命中 + 干净点击穿透全流程）

> 2026-12-27 · VM 26300.9457 / 1920×1080 / 96 DPI / clean。**S3 首轮 PoC 含 pet；不是 S3 go。** 构建：`artifacts/s3-poc/ThemePack.S3PoC.exe` 131,576,649 B sha256 `4b9f8611…`（pet 版）；详见 `../../README.md`。

## 结果（`controller-s3-log.txt`）

- ready：widget rect=(1592,844)-(1872,984)，pet rect=(140,140)-(340,340)，pet opaquePx=(240,240)，pet transparentPx=(150,150)；targetClicks=0、petClicks=0；fg=`ThemePack S3 Target`。
- **pet opaque 点击 (240,240)**：`petClicks 0→1`、`targetClicks` 仍 0；前景仍 Target（未抢焦点）；`pet-log.txt`: `pet click count=1`；`01b-pet-opaque.png`（橙色 PET 椭圆在 Target 上方）。
- **pet transparent 点击 (150,150，pet 窗矩形内但 alpha=0 区域)**：`petClicks` 仍 1、`targetClicks 0→1`；`target-log`: `count=1 x=150.0 y=150.0`；前景仍 Target；`01c-pet-transparent.png` → **per-pixel alpha 命中：不透明像素归 pet，透明区域穿透到下层**（WPF layered window 的 alpha hit-test）。
- **widget normal 点击中心 (1732,914)**：`targetClicks 1→2`；前景仍 Target；`target-log`: `count=2 x=1732.0 y=914.0`；`02-after-clickthrough.png`。
- `begin` → editing：handle=(1854,966)-(1890,1002)，`03-edit.png`；拖 (-180,+90) → preview rect=(1412,892)-(1692,1032)，rev/epoch=1 不变、profile offset -48,-48、targetClicks=2 不变；`05-previewed.png`。
- `commit` → rev=2、epoch=2、offset -228,0；`06-committed.png`；提交后点击 (1552,962) → targetClicks 2→3；`07-after-commit-clickthrough.png`。
- cancel / clamp 与 100% 之前一致：cancel 回 (1412,892)-(1692,1032)，rev/epoch 不变；clamp rect=(1639,892)-(1919,1032) within (0,0,1920,1032)；exit 0；`10-after-quit.png`。
- 说明：为了让点击不受 OneDrive 首启弹窗遮挡，本轮在 VM 的用户 Run 键移除 OneDrive 自启动并杀 OneDrive（仅 VM，checkpoint 会恢复）；否则弹窗会在右下角盖住 widget 导致点击落到 OneDrive 而非 Target（失败尝试 `s3-poc-03` 已删）。
- VM 后已恢复 clean（`restore-clean-log.txt`、`vm-after-restore-probe.txt`）。

## 未做

- pet 的 150% DPI 未重跑（widget 150% 已过）；pet 拖动/动画/多 pet 未测；toolwindow/DPICHANGED 对照、多屏、Win+D/开始菜单/任务栏遮挡、真实 Supervisor/Job/Baseline 未做；不是 S3 go。

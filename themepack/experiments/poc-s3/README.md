# M0 S3 · WPF 透明窗 / 命中 / DPI / Manager 覆盖层 / layout-edit 首轮 PoC

> 状态：**S3 进行中（首轮 PoC：WPF 透明小窗普通态点击穿透 + 不抢焦点；Manager 覆盖层分窗（穿透参考线 + 独立手柄）；drag 预览仅内存；`layout-edit → profile.apply` 最小提交/取消/钳制链路；pet per-pixel alpha 命中通过（不透明像素命中 pet、透明区穿透）；100% 与 150% DPI 通过）。** 尚未做 toolwindow owner/DPICHANGED 对照、运行期 DPI 切换、200% DPI、真实 Supervisor/协议/Job、Windows 任务栏/开始菜单遮挡与多屏；**不是 S3 go，不是产品 widgets worker。**

## 代码与构建

- 源码：`host/ThemePack.S3PoC/`（C# / .NET 10 / WPF，`net10.0-windows`；`app.manifest` PerMonitorV2；code-only WPF，无 XAML；自包含 win-x64 单文件）。
- 构建：`dotnet publish ... -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o artifacts/s3-poc`；产物 6 文件（`ThemePack.S3PoC.exe` 131,572,553 B + `D3DCompiler_47_cor3.dll`、`PenImc_cor3.dll`、`PresentationNative_cor3.dll`、`vcruntime140_cor3.dll`、`wpfgfx_cor3.dll`）；最终 exe sha256 `97d59162…`（owner 修正后；跨 100/150 测试同一 build）。
- 控制脚本 `controller-s3.ps1`（100% → `s3-poc-02`）/`controller-s3-150.ps1`（150% → `s3-poc-150-01`）：hidden 计划任务 `/IT`、中等完整性；`mouse_event` 真实点击/拖拽；读 `state.json`、`profile.json`、`active.json`、`target-log.txt`；截图。

## PoC 行为

- **TargetWindow**：最大化的普通 WPF 窗口（深色背景 + "target clicks" 计数）；`MouseLeftButtonDown` 计数写 `target-log.txt`。在本 PoC 里它同时作为 widget / 覆盖层窗口的 `Owner`，保证 harness 的 target 始终在 widget 之后（**这是测试装置设定；不是生产 owner 方案**）。
- **WidgetWindow**：280×140 DIP、圆角、半透明深色；`WindowStyle=None`、`AllowsTransparency=true`、`ShowInTaskbar=false`、`ShowActivated=false`、`WindowStyle` 无边框；Win32 扩展样式加 **`WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED | WS_EX_TRANSPARENT`**；`WM_MOUSEACTIVATE → MA_NOACTIVATE`；Show 后用 `SW_SHOWNOACTIVATE` / `SetWindowPos(NOACTIVATE)`。普通态整窗点击穿透，不抢焦点。
- **Manager 覆盖层分窗**（编辑模式 `layout.begin` 后才创建/显示，**非全屏、无常驻透明盾**）：
  - `ReferenceWindow`：仅覆盖 widget+10 DIP，dashed 黄边 + 极淡填充；`WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE|WS_EX_LAYERED|WS_EX_TRANSPARENT`、`IsHitTestVisible=false`——视觉层穿透。
  - `HandleWindow`：36×36 DIP 橙色手柄，位于 widget 右下角；`WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE`（**不加** `WS_EX_TRANSPARENT`），`WM_MOUSEACTIVATE→MA_NOACTIVATE`；接收拖拽；独立小窗。
- **Layout-edit 最小链路**（在 PoC 内模拟，非真实 Supervisor/协议）：
  - `begin` → `layout.begin`，显示参考线/手柄；初始 geometry 从 profile/active 读（PoC 首次写 rev=1/epoch=1）。
  - 拖拽 → `layout.preview`：只改内存 `Left/Top`，按工作区（`GetMonitorInfo.rcWork` 物理像素 / `GetDpiForSystem` 比例）clamp；写 `state.json`；**不写 profile/active**。
  - `commit` → `layout.commit`：`profile.apply` 最小实现：profile revision+1、active epoch+1、写 geometry（bottom-right anchor + 物理 px offset）；隐藏覆盖层、恢复点击穿透；`layout.end commit`。
  - `cancel` → 恢复上次提交几何；profile/active 不变；隐藏覆盖层；`layout.end cancelled`。
- **DPI**：manifest `PerMonitorV2`；`GetDpiForSystem` 取 96/144；工作区用 `MonitorFromPoint + GetMonitorInfo.rcWork` 物理像素；WPF Left/Top/Size 用 DIP → 物理 rect 由 `GetWindowRect` 记录；geometry offset 用物理 px（100% 与 150% 同一 geometry offset 对应同一视觉锚点）。

## 结果（100% DPI，`evidence/s3-poc-02/`）

- ready：dpi=96 scale=1.000；initial dip=(1592,844) 280×140；rectPx=(1592,844)-(1872,984)；workArea=(0,0,1920,1032)；fg=`ThemePack S3 Target`。
- **普通态点击穿透**：在 widget 中心 (1732,914) 真实点击 → `target-log`: `target click count=1 x=1732.0 y=914.0`；`targetClicks 0→1`；前景仍为 `ThemePack S3 Target`（widget 未抢焦点）；`01-normal.png` 显示 widget 在 target 之上、半透明圆角；`02-after-clickthrough.png` target 计数=1。
- **进入编辑**：`begin` → editMode=True；handlePx=(1854,966)-(1890,1002)；`03-edit.png` 显示黄色虚线参考框 + 橙色手柄；前景仍 Target。
- **拖拽预览**：手柄拖 (-180,+90) px → `previewed` dip=(1412,892) rectPx=(1412,892)-(1692,1032)（bottom 被 clamps 到工作区 1032）；`04-dragging.png`/`05-previewed.png`；`profileRevision=1`, `activeEpoch=1` 不变；profile offset 仍 `-48,-48`；`targetClicks` 不变=1 → **预览只在内存**。
- **提交**：`commit` → rev **1→2**、epoch **1→2**；profile geometry offset **`-228,0`**；active geometry offset 相同；editMode=False；`06-committed.png`；前景 Target。
- **提交后恢复穿透**：新中心 (1552,962) 点击 → `targetClicks 1→2`；前景仍 Target；`07-after-commit-clickthrough.png`。
- **取消**：再 begin、拖 (+120,-60) → preview dip=(1532,832) rect=(1532,832)-(1812,972)；`cancel` → rect 回到 (1412,892)-(1692,1032)；rev=2/epoch=2 不变；`08-cancelled.png`。
- **钳制**：再 begin、拖 (+1200,+900) → preview rect=(1639,892)-(1919,1032)，workArea=(0,0,1920,1032)，`within=True`；cancel 恢复；`09-clamped-preview.png`。
- `quit` → app exit 0；`10-after-quit.png` 桌面恢复；VM 后恢复 clean + probe。

## 结果（150% DPI，144 DPI，`evidence/s3-poc-150-01/`）

- ready：dpi=144 scale=1.500；initial dip=(968,500) 280×140 → rectPx=(1452,750)-(1872,960)；workArea=(0,0,1920,1008)；右边/下边各余 48 px（物理）。
- 点击穿透：中心 (1662,855) 点击 → target 收到 `x=1108.0 y=570.0`（DIP=物理/1.5）；targetClicks 0→1；前景仍 Target。
- 编辑：handlePx=(1845,933)-(1899,987)；拖 (-180,+90) px → dip=(848,532) rect=(1272,798)-(1692,1008)（bottom=工作区底 1008）；profile offset **`-228,0`**——与 100% 同一 offset；commit rev 1→2/epoch 1→2；提交后点击 (1482,903) → targetClicks 1→2。
- 取消：拖 (+120,-60) px → rect=(1392,738)-(1812,948)，cancel 回 (1272,798)-(1692,1008)，rev/epoch 不变。
- 钳制：拖 (+1200,+900) → rect=(1499,798)-(1919,1008)，workArea=(0,0,1920,1008)，within=True；cancel 恢复；app exit 0。
- 说明：150% 下文字仍按 DIP 布局，小窗 280 DIP 宽度下文案有截断（`click-thr…`），非布局错误；未调宽/字体。
- **200% 未测**：本 VM 之前已证 `DpiValue` 最多到 168（175%），200% 不可达（见 S1 DPI 证据）；S3 只验证 100/150。

## 2026-12-27 round 2 · pet per-pixel alpha + 干净全流程（`evidence/s3-poc-04/`）

- 新 build：`ThemePack.S3PoC.exe` 131,576,649 B sha256 `4b9f8611…`（加 pet；100%/150% 的 `s3-poc-02`/`s3-poc-150-01` 为之前 build `97d59162…`，widget 行为相同）。
- **PetWindow**：200×200 DIP 透明 WPF 小窗（Owner=Target，Topmost=false），`AllowsTransparency=true`；内容只有 160×160 DIP 橙色椭圆 + "PET" 文字（其余 alpha=0）；`WS_EX_TOOLWINDOW|NOACTIVATE|LAYERED`（**不加** `WS_EX_TRANSPARENT`）、`WM_MOUSEACTIVATE→MA_NOACTIVATE`；`MouseLeftButtonDown` 计数写 `pet-log.txt`。
- 结果（`s3-poc-04/controller-s3-log.txt`）：
  - pet 不透明中心 (240,240) 点击 → `petClicks 0→1`、`targetClicks` 仍 0；前景仍 Target；`pet-log`: `pet click count=1`。
  - pet 矩形内透明角落 (150,150) 点击 → `petClicks` 仍 1、`targetClicks 0→1`；`target-log`: `count=1 x=150 y=150`；**alpha=0 像素穿透到 Target**。
  - 随后 widget 中心 (1732,914) 点击 → targetClicks 1→2；`target-log` 增加 `count=2 x=1732 y=914`。
  - 后续 begin/drag/preview/commit（rev 1→2/epoch 1→2/offset -228,0）/提交后点击 targetClicks 2→3/cancel/clamp/exit 0 全部通过（与 `s3-poc-02` 数字一致，只是起始 targetClicks=1）。
- **OneDrive 自启弹窗**会再次在右下角遮挡 widget 并吞掉点击（`s3-poc-03` 失败，已删）；`s3-poc-04` 在 VM 的 `HKCU\...\Run` 移除 OneDrive 自启动并杀进程后干净通过（仅 VM，checkpoint 恢复）。测试环境需固定禁 OneDrive/通知。
- 限制：pet 150% 已补（`s3-poc-pet-150-01`）；pet 拖动/动画/多 pet/点击动作未做；owner 仍是 harness 的 Target；hidden owner/DPICHANGED 未验证；不是 S3 go。

## 关键坑 / 结论

- **窗口 z-order**：最初把 widget 的 Owner 设为隐藏窗口时，正常态 widget 在 active Target 之后（`s3-poc-01` 失败，已删）；改由 Target 作为 Owner 后稳定在 Target 之上。生产方案（隐藏 toolwindow owner / Topmost 取舍 / owner 对 DPICHANGED 的影响）仍待做与 ADR。
- **OneDrive 首启弹窗**会在右下角遮挡 widget 与点击（s3-poc-01 首次点击未命中 target）；本轮在关键点击前反复杀 OneDrive 后干净命中。测试环境需固定（禁 OneDrive/通知）。
- 测试 harness 的 Target 是最大化普通窗；不是“真实应用/桌面图标”；未测开始菜单、任务栏、系统对话框、安全提示覆盖（widget 非 Topmost；未验证不遮挡）。
- 未测：**pet per-pixel alpha 命中**；Win11 toolwindow `WM_DPICHANGED` 收不到的问题与 owner 方案对照；运行期 DPI 切换（需重启/模拟）、多屏/混合 DPI；Win+D/任务视图；多 widget/多覆盖层；真实 Supervisor/协议/Job/Profile 写模型、回滚、崩溃恢复、TTL；性能/长稳；200%。
- **不是 S3 go；G1 未评审。** 下一步：pet per-pixel alpha + owner/DPICHANGED 对照 + 真实管理器链路或 S4/M1 收尾。

## 文件

- `host/ThemePack.S3PoC/`：`ThemePack.S3PoC.csproj`、`app.manifest`、`Program.cs`。
- `controller-s3.ps1`、`controller-s3-150.ps1`、`run-s3-poc*.ps1`、`setdpi-150-reboot.ps1`、`query-dpi.ps1`。
- `evidence/s3-poc-02/`（100% widget）、`s3-poc-150-01/`（150%）、`s3-poc-04/`（100% 含 pet + 干净全流程；当前 canonical）：截图、controller log、s3-log/state/profile/active/target-log/pet-log、restore/probe。
- 失败尝试 `s3-poc-01`、`s3-poc-03` 已删；坑记录于本 README。

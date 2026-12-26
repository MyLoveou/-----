# S1 host-matrix-startsearch-01 · Windows 搜索/开始（UWP）尝试：未加载自研 TSF UI

> 2026-12-27 · VM / 26300.9457 / 100% DPI；**诚实负结果：Windows 搜索（UWP）中显示的是 Microsoft Pinyin 系统候选条，不是自研 UI；不能算 UWP 宿主成功。** 仍不是 S1 go。

## 结果

- 前置：Weasel + 自研 UI 已选中（`select-weasel9` 成功；Edge 成功测试同 VM 前序）；`prep-ui-test` 杀 OneDrive/SystemSettings；`THEMEPACK_S1_THEME=aurora-dark`、`THEMEPACK_S1_UI_LOG=...`。
- 按 Win 键 → 前景 `Windows.UI.Core.CoreWindow | 搜索`；输入 `nihao` → `02-candidate-crop.png` 显示 **Microsoft Pinyin 系统候选条**（`ni'hao`；1 你好 2 你号 3 拟好…）+ “启用来自必应的建议”首启提示；**不是** Aurora 深色圆角候选窗。
- `modules=` 空：枚举 `SearchHost`、`StartMenuExperienceHost`、`TextInputHost` 进程中均无 `weasel|rime|custom-ui` 模块；`panel.log MISSING`（无自研面板日志）。
- 空格/ Esc 后：`03-after-space.png`、`04-after-esc.png`；搜索框仍走系统输入。
- 结论：**Windows Search / 开始菜单（UWP/XAML 宿主）没有加载 Weasel 的自研 TSF 候选 UI**，回落到 Microsoft Pinyin；Weasel TSF 在该 UWP 宿主不可用/未被调用（原因未深究：可能 packaged/UWP 输入隔离、TSF 注册范围、或 Weasel 本身不支持 UWP）。
- 对照：**打包版 Notepad（MSIX WinUI 桌面应用）** 成功加载自研 UI（`../s1-host-matrix-notepad-01/`）；纯 UWP/AppContainer 仍未支持。因此 S1 矩阵里“打包宿主”以 Notepad 为证据；**Windows Search/Start 不是自研 UI 宿主**，需用户/G1 决定是否把 UWP 列为 S1 范围限制（若必须 UWP，则需 ADR/范围门或改用支持 UWP 的 TSF 方案）。

## 证据

- `typing-log.txt`、`01-start.png`、`02-candidate-crop.png`、`03-after-space.png`、`04-after-esc.png`、`restore-clean-log.txt`、`vm-after-restore-probe.txt`。
- 脚本：`../../hosts/startsearch/startsearch-typing.ps1`；VM 最终 restore clean + probe。
- 限制：仅一次尝试/一个输入词；未深究 UWP 不加载原因；未测其它 UWP 应用（设置/商店/开始菜单搜索外的 UWP）。

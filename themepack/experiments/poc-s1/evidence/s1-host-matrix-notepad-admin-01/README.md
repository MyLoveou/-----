# S1 host-matrix-notepad-admin-01 · 管理员（elevated）打包版 Notepad 宿主内自研候选窗

> 2026-12-27 · VM 26300.9457 / 100% DPI / clean；**elevated Notepad 成功**；仍不是 S1 go。

## 结果

- 官方 Weasel 0.18.0 + 自研 UI DLL（`point-tsf`）；`select-weasel9`（拼 1715,1051；菜单 1600,940）选中；`prep-ui-test` 杀 OneDrive/SystemSettings。
- 任务 `TP-S1-R23-NotepadAdmin` 以 `RL HIGHEST` 运行 `host-notepad-typing-admin.ps1`：
  - 控制器 `session=1 user=THEMEPACKLAB\labadmin admin=True highIntegrity=True`；
  - `Start-Process notepad.exe -Verb RunAs` → 进程 `Notepad` pid 8744/10220，路径 `C:\Program Files\WindowsApps\Microsoft.WindowsNotepad_11.2605.34.0_x64__8wekyb3d8bbwe\Notepad\Notepad.exe`；**token elevation 探针：`elevation=elevated`（两个进程均 elevated）**；
  - 选择窗口 `hwnd=262914|pid=10220|class=Notepad|title=无标题 - Notepad`；点击文本框聚焦后前景 `无标题 - Notepad`。
  - `nihao` → `modules=Notepad[10220]:C:\ThemePack\build-weaselx64-custom-ui-01.dll (1036288)`；`panel.log` 有 `render ok=1 dpi=96 px=463x149 cands=5`，`02-candidate-crop.png` 显示 **自研 Aurora 候选窗**（非系统拼音）。
  - 空格 → `clipboard=[你好] foreground=*你好 - Notepad`；`03-after-space.png` 文本已提交。
- 对照：打包版 Notepad（非 elevated）`s1-host-matrix-notepad-01`；elevated Win32 EDIT `s1-host-matrix-admin-01`。
- 证据：`typing-log.txt`、`panel.log`、`02-candidate-crop.png`、`03-after-space.png`、`restore-clean-log.txt`、`vm-after-restore-probe.txt`。
- VM 最终 restore clean + probe；主机/`小狼毫皮肤/` 未动。

## 限制

- 仅 `-Verb RunAs` 从 elevated 任务启动；未测 UAC 提示交互（已高完整性，无提示）；未测 elevated 的 Edge/UWP/其它打包应用。
- 一次运行、单宿主、100% DPI、无输入法切换/翻页/点击候选；自研 UI 仍首切片。
- **不是 S1 go**；D17 未触发。

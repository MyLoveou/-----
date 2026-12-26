# S1 host-matrix-notepad-01 · 打包版 Notepad（Microsoft.WindowsNotepad）内自研候选窗

> 2026-12-27 · 隔离 VM `THEMEPACKLAB` / 26300.9457 / 1920×1080 / 100% DPI（`DpiValue=0`）· Windows 11 26H2。**不是 S1 go；不是纯 UWP/AppContainer 宿主。**

## 结果

- 宿主：**Microsoft WindowsNotepad 打包应用**（`Microsoft.WindowsNotepad_11.2605.34.0_x64__8wekyb3d8bbwe`；`notepad.exe` 启动后窗口 class=`Notepad`、title=`无标题 - Notepad`、PID 9180；`probe-notepad-packaging.txt`）。此前"新 Notepad MainWindowHandle=0"的坑：`Get-Process.MainWindowHandle` 不可靠，改用 `EnumWindows` 找到 class=`Notepad` 的顶层窗口并 `SetForegroundWindow` 后可用。
- 控制器（计划任务 `/IT`，`/RL HIGHEST`）：`user=THEMEPACKLAB\labadmin admin=True highIntegrity=True`；窗口标题 `无标题 - Notepad` 为前景。
- 输入 `nihao` → Notepad 内出现**自研 Aurora 深色圆角候选窗**（`ni hao`；1 你好…5 你）→ 空格 → Ctrl+A/C 读剪贴板 **`你好`**；前景 `*你好 - Notepad`。
  - `typing-log.txt`：`after typing foreground=无标题 - Notepad` → `shot 02-candidate.png` → `modules=Notepad[9180]:C:\ThemePack\build-weaselx64-custom-ui-01.dll (1036288)` → `clipboard=[你好] foreground=*你好 - Notepad`。
  - `panel.log`：`render ok=1 dpi=96 px=463x149 cands=5 preedit_len=5 page=1/1`、`panel.move x=74 y=163`（候选窗在 Notepad 文本区左上角附近）。
- 截图：`02-candidate.png` / `-crop.png`（Notepad 窗口 + 自研候选窗）；`03-after-space.png` / `-crop.png`。
- 说明：该 Notepad 是 **MSIX 打包的 WinUI 桌面应用**（PackageFullName 见 probe），不是 AppContainer 隔离的纯 UWP 应用；因此只能算 **packaged host** 证据，UWP/Start 搜索/Edge 等仍待测。
- **管理员宿主**：本次控制器以 elevated token 运行（`admin=True highIntegrity=True`）；但打包 Notepad 由 `notepad.exe` 启动，是否独立继承 elevated token 未单独测。另有独立 elevated Win32 host 证据见 `../s1-host-matrix-admin-01/`。
- VM 测试后已 `Restore-VMCheckpoint -Name clean` 并 probe（`vm-after-restore-probe-final.txt`、`restore-clean-log.txt`）。

## 证据文件

- `02-candidate.png`、`02-candidate-crop.png`、`03-after-space.png`、`03-after-space-crop.png`
- `typing-log.txt`、`panel.log`、`probe-notepad-packaging.txt`、`vm-after-restore-probe-final.txt`、`restore-clean-log.txt`

## 复现要点 / 坑

- 控制器脚本：`../../hosts/notepad/host-notepad-typing.ps1`（**UTF-8 with BOM**：含中文字符串，Windows PowerShell 5.1 需 BOM；否则解析异常；另注意静态方法要写 `[NotepadNative]::Windows()`）。
- 通过 `EnumWindows` 找窗口：class `Notepad`、title `无标题 - Notepad`（不是 `ApplicationFrameWindow`）；`SetForegroundWindow` 后点击文本区 (600,420) 聚焦。
- 读文本用 `SendKeys('^a')` + `SendKeys('^c')` + `Get-Clipboard -Raw`（本机中文剪贴板返回 `你好`）。
- 运行前杀 OneDrive/SystemSettings；`notepad.exe` 新实例可能恢复上次标签/首次提示，先杀掉已有 Notepad 进程；`Start-Process notepad.exe` 后等 ~3.5s 再枚举窗口。
- 非 DPI 证据：本轮在 100% DPI 下；Notepad 在 150/175% DPI 未重测。

## 限制

- 仅 1 个 packaged WinUI 桌面应用；**未测**纯 UWP/AppContainer、Edge/浏览器、Start 搜索、设置等；管理员宿主独立证据看 `s1-host-matrix-admin-01`，不是 Notepad elevated 证明。
- 未测 Notepad 中多行/长候选/翻页/右键菜单/焦点切换；不是 S1 完整矩阵，不是 D17/S1 go。

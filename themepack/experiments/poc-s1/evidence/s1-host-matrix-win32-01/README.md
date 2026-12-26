# S1 host-matrix-01 · 第二个宿主：经典 Win32 EDIT 进程（非 WinForms）

> 2026-12-27 · 隔离 VM `THEMEPACKLAB` / 26300.9457 / 1920×1080 / 100% DPI · 单一用户、单一 console session。**不是完整宿主矩阵，不是 S1 go。**

## 结果

- 新增一个**独立进程的经典 Win32 EDIT 宿主**（C++，`CreateWindowEx` + 多行 EDIT；无 .NET/WinForms），源码/构建脚本在 [hosts/win32-edit-host/](../../hosts/win32-edit-host/)，exe `ThemePack.S1.Win32Host.exe` 164,352 B，sha256 `d05f402608671aca1466b5cd7ec1a3dc68f5b3562b83538d474ac8ce23d35820`。
- VM 中（官方 server/data + **自研 UI `weaselx64.dll`**；`InprocServer32` 指向 custom UI DLL）：
  - 控制器（计划任务 `/IT`）启动 host exe；host 发布 HWND（`host-hwnd.txt`：main=196648 edit=197350）；控制器 `SetForegroundWindow` → 点击 EDIT → `SendKeys('nihao')`。
  - 文本框仍为空（composition）；屏幕出现**自研 Aurora 深色圆角候选窗**（`ni hao`，1 你好…5 你）——见 `02-candidate-crop.png`；宿主进程 modules 记录 `C:\ThemePack\build-weaselx64-custom-ui-01.dll (1036288)`。
  - 空格提交：host 的 EDIT 文本读回 **`你好`**（通过 host 的 `WM_APP+1` 快照到 `host-text.txt`，再由控制器读取）；见 `typing-log.txt`：`after typing edit=[] foreground=ThemePack S1 Win32 Host` → `after space edit=[你好] foreground=ThemePack S1 Win32 Host`。
  - 面板日志（`panel.log`）：`render ok=1 dpi=96 px=463x149 cands=5 preedit_len=5`、`panel.move x=131 y=150`；候选窗在 host 内随输入刷新（3→5→6→7 字符 preedit 宽度变化）。
- 这是继 WinForms 宿主后的**第二个独立宿主**，说明自研面板不依赖 WinForms/.NET；`WM_MOUSEACTIVATE`/前景日志显示输入与提交过程前景保持 `ThemePack S1 Win32 Host`。
- VM 测试后已 `Restore-VMCheckpoint -Name clean` 并 probe（`vm-after-restore-probe.txt`；Dotnet 未装、102.06 GB、IP 172.31.174.196、仅 clean）。
- 说明：本目录证据由 **round 5 的非 DPI-aware host（sha `d05f4026…`）** 产生；round 6 为 DPI 矩阵把 `win32_edit_host.cpp` 改为 per-monitor-v2（`SetProcessDpiAwarenessContext`），重编后 hash 为 `699977ed…`，用于 `s1-dpi-150-win32-01` 与 `s1-dpi-175-win32-01`；源码/构建脚本同步更新，旧证据与 hash 保留。

## 证据文件

- `02-candidate.png` / `02-candidate-crop.png`：Win32 host 窗口 + 自研候选窗。
- `03-after-space.png` / `03-after-space-crop.png`：空格提交后 EDIT 文本 `你好`。
- `typing-log.txt`、`panel.log`、`host-hwnd.txt`、`host-text.txt`、`build-win32-host.log`、`run-win32-host-task.txt`、`restore-clean-log.txt`、`vm-after-restore-probe.txt`。

## 复现

1. 构建 host：`powershell -File experiments/poc-s1/hosts/win32-edit-host/build-host.ps1` → `artifacts/s1-hosts/ThemePack.S1.Win32Host.exe`。
2. VM 部署：`C:\ThemePack\hosts\ThemePack.S1.Win32Host.exe`、`host-win32-typing.ps1`；安装官方 Weasel 0.18.0；TSF `InprocServer32` → `C:\ThemePack\build-weaselx64-custom-ui-01.dll`；主题到 `C:\ThemePack\themes\`；选中小狼毫。
3. 计划任务 `/IT` 运行 `host-win32-typing.ps1`；脚本启动 host、聚焦、输入 `nihao`、截图、空格、读回 EDIT 文本、关闭 host。注意：任务栏 IME 指示器位置会因托盘图标数量变化而偏移；本轮实测 `拼` 在约 `(1712,1051)`（不是上一轮的 1747），菜单“小狼毫”行在 `(1600,940)`；`select-weasel5.ps1` 使用该坐标。 
4. 证据收集后恢复 clean。

## 限制

- 仍是同一 VM、同一用户、同一 console session、100% DPI；**未测** Notepad、Edge/浏览器、UWP/打包应用、管理员宿主、锁屏/UAC secure desktop、其他输入法/默认 IME、多屏/150–200% DPI。
- 本轮只验证**键盘输入→候选→空格提交**的 host 矩阵扩展；鼠标点击已在 WinForms 宿主验证（`s1-custom-ui-02`），未在此 Win32 host 重测。
- 未测焦点切换、owned 正式检查、无障碍、剪贴板、长文本、性能/稳定性；不是 S1 go/D17 结论。

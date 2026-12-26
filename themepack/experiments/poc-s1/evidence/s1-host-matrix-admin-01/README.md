# S1 host-matrix-admin-01 · 管理员（elevated）Win32 宿主内自研候选窗

> 2026-12-27 · 隔离 VM `THEMEPACKLAB` / 26300.9457 / 1920×1080 / 100% DPI。**只覆盖 elevated Win32 host；不是 elevated Notepad/浏览器验证，不是 S1 go。**

## 结果

- 计划任务以 `THEMEPACKLAB\labadmin`、`/RL HIGHEST`、`/IT` 在 console session 1 运行控制器：
  - `typing-log.txt` 第 1 行：`controller user=THEMEPACKLAB\labadmin admin=True highIntegrity=True hostPidToBe=...`（`whoami /groups` 含 `S-1-16-12288` High Mandatory Level；WindowsPrincipal `IsInRole(Administrator)=True`）。
  - 控制器启动 `ThemePack.S1.Win32Host.exe`（PID 6160），host 为 elevated 控制器的直接子进程（继承 elevated token；host 自身未单独打印 token）。
- `nihao` → 自研 Aurora 候选窗（`render ok=1 dpi=96 px=463x149 cands=5 preedit_len=5`，见 `panel.log`）→ 空格 → host EDIT 文本 **`你好`**；前景保持 `ThemePack S1 Win32 Host`。
- `modules=C:\ThemePack\build-weaselx64-custom-ui-01.dll (1036288)`；`foreground=ThemePack S1 Win32 Host`。
- 截图：`02-candidate.png` / `-crop.png`、`03-after-space.png` / `-crop.png`。
- VM 测试后已 `Restore-VMCheckpoint -Name clean` 并 probe（`vm-after-restore-probe.txt`、`restore-clean-log.txt`）。

## 限制

- 只验证 **elevated 直接子进程 Win32 host**；未验证 elevated Notepad / elevated 浏览器 / elevated 控制台；未测 UAC secure desktop/提权提示期间行为。
- 未测 UWP/AppContainer、Edge、Start 搜索；Notepad packaged 另见 `../s1-host-matrix-notepad-01/`。
- 未做输入法自动提权/不替换系统输入法的完整安装器门；本轮只证明 elevated 宿主内自研候选窗可用。
- 不是 S1 go/D17 结论。

## 复现

- 脚本：`../../hosts/win32-edit-host/host-win32-typing-elevated.ps1`（在普通 `host-win32-typing.ps1` 基础上只改 outDir/类名并加 admin/highIntegrity 日志）；计划任务 `/RL HIGHEST /IT`。
- 与 round 5 的 `s1-host-matrix-win32-01` 同一路径；那次未记录 controller elevation，本目录为显式管理员宿主证据。

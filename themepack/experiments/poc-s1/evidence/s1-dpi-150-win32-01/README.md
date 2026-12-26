# S1 DPI matrix · 150%（144 DPI）与 175%（168 DPI）宿主内自研候选窗

> 2026-12-27 · 隔离 VM `THEMEPACKLAB` / 26300.9457 / 1920×1080 物理像素。**不是 S1 go；200% 未达成，WinForms 宿主未在此 DPI 重测。**

## 结果汇总

| 缩放 | 有效 DPI | 宿主 | 面板日志（自研面板） | 提交 | 证据 |
| --- | ---: | --- | --- | --- | --- |
| 100% | 96 | Win32 EDIT host | `render ok=1 dpi=96 px=463x149 cands=5` | `你好` | `s1-host-matrix-win32-01`（round 5） |
| **150%** | **144** | **DPI-aware Win32 EDIT host** | `render ok=1 dpi=144 px=694x223 cands=5`（preedit 5 字符） | `你好` | 本目录 `02-candidate*.png`、`typing-log.txt`、`panel.log` |
| **175%** | **168** | **DPI-aware Win32 EDIT host** | `render ok=1 dpi=168 px=809x260 cands=5`（preedit 5 字符） | `你好` | `../s1-dpi-175-win32-01/` |
| 200% | — | — | **未达成**：本 VM 的 `DpiValue` 调整到 4/5/6/8 都停在 168 DPI（175%）；未找到可用的 200% 路径 | — | — |

- 三个缩放下的**同一个自研 `weaselx64.dll`**（`2b003892…`）、同一 Aurora 主题 JSON；自研 `ThemePackPanel.Refresh` 用 `GetDpiForWindow(hwnd)` 取到 144/168，重新布局并以 1.5×/1.75× 像素渲染：候选窗文字/圆角/阴影清晰（非系统拉伸的位图），窗口物理尺寸按比例增大（≈463×149 → 694×223 → 809×260，受整像素取整影响）。
- 输入 `nihao` → 自研 Aurora 候选窗 → 空格 → host EDIT 读回 **`你好`**；`foreground` 始终保持 `ThemePack S1 Win32 Host`；host modules 记录 `C:\ThemePack\build-weaselx64-custom-ui-01.dll`。
- 截图（1920×1080 物理像素，DPI-aware 控制器/宿主捕获）：
  - `02-candidate.png` / `02-candidate-crop.png`（150%，144 DPI）
  - `../s1-dpi-175-win32-01/02-candidate.png` / `-crop.png`（175%，168 DPI）
  - `s1-dpi-150-desktop.png`、`01-menu.png`、`03-after-esc.png`（托盘/菜单/选择）

## 方法（只在隔离 VM）

1. **DPI-aware host**：上一轮 Win32 host 无 manifest、DPI-unaware；本轮在 `win32_edit_host.cpp` 的 `wWinMain` 开头调用 `SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2)`，控制器也在截图/点击前调用（`SetProcessDpiAwarenessContext(-4)`）。重编后 host exe 仍 164,352 B，sha256 **`699977ed85ca61d8d9797f8e5ada9c165447a3296ebb2d84ddd4045e61afd80a`**（round 5 的旧非 DPI-aware 版本是 `d05f4026…`，旧证据保留在 `s1-host-matrix-win32-01`）。
2. **改 VM 缩放**：
   - 先试 GitHub 的 SetDPI 1.1.0（`C:\ThemePackBuild\setdpi\SetDPI.exe`，sha256 `c8217399…`；源/zip 留 build cache）在会话 1 运行 `150 /e`；本 VM 下无效果（AppliedDPI 仍 96，explorer 未重启）→ 记录为失效尝试，未作为结论。
   - 改用注册表 + 重启自动登录：`HKCU\Control Panel\Desktop\PerMonitorSettings\<monitor-id>` 写 `DpiValue`（`MSH062E0_00_07DB_C6^182FDC0875F0A76803E4A9848A8C1EA7`）：`0`（初始）→96 DPI；`2`→**144 DPI**；`4`→**168 DPI**；`5`→仍 168。通过计划任务 `/IT` 运行 `shutdown /r`（VM `AutoAdminLogon=1` 自动回登录），重启后以 DPI probe 任务确认 `GetDpiForWindow(foreground)`、`AppliedDPI`、`Screen`。
3. **选择输入法**：150% 时托盘“拼”指示器约 `(1657,1040)`，键盘布局菜单“小狼毫”行约 `(1600,860)`；175% 时约 `(1620,1031)` 与 `(1600,833)`。分别用 `select-weasel6.ps1`/`select-weasel7.ps1`（DPI-aware；先杀 OneDrive/SystemSettings）。选择成功的托盘截图：`03-after-esc.png`（150%）与 `../s1-dpi-175-win32-01/03-after-esc.png`。
4. 运行 `host-win32-typing-dpi150.ps1` / `host-win32-typing-dpi175.ps1`（DPI-aware 控制器）：启动 DPI-aware host、聚焦 EDIT、`SendKeys('nihao')`、截图、`WM_APP+1` 快照 EDIT 文本、空格、再快照；日志在 `typing-log.txt` / `panel.log`。
5. 测试后 `Restore-VMCheckpoint -Name clean` 并 probe（`restore-clean-log.txt`、`vm-after-restore-probe.txt`；Dotnet 未装、102.06 GB、IP 172.31.174.196、仅 clean）。

## 证据文件（本目录）

- `02-candidate.png` / `02-candidate-crop.png`、`03-after-space.png` / `-crop.png`（150%）
- `typing-log.txt`、`panel.log`、`select-log.txt`、`restore-clean-log.txt`、`vm-after-restore-probe.txt`
- `s1-dpi-150-desktop.png` / `.txt`、`01-menu.png`、`01-menu-br2x.png`、`02-after-select.png`、`03-after-esc.png`、`tray-150-3x.png`
- 运行日志：`run-dpi-probe*.txt`、`run-setdpi150-task2.txt`、`run-setdpi-reg150.txt`、`run-dpi150-shot.txt`、`run-select150.txt`、`run-dpi150-host.txt`、`run-dpi175-shot.txt`、`run-select175.txt`、`run-dpi175-host.txt`、`setdpi-200-reboot.txt`、`query-after-reboot*.txt` 等。
- 175% 证据：`../s1-dpi-175-win32-01/`（`02-candidate*.png`、`typing-log.txt`、`panel.log`、`03-after-esc.png`、`desktop.png`、`restore-clean-log.txt`、`vm-after-restore-probe.txt`）。

## 限制（不要当成 S1 完成）

- **200% 未达成**；仅验证 100/150/175% 三种离散缩放，且 150%/175% 只在 **DPI-aware Win32 EDIT host** 下验证；WinForms 宿主、Notepad/Edge/UWP/管理员宿主未在非 100% DPI 重测。
- 未测多屏/混合 DPI、窗口跨屏拖动后的 `WM_DPICHANGED` 实时重排、外接显示器/不同缩放；`WM_DPICHANGED` 目前只有代码路径，无实测证据。
- 未测焦点/owned/无障碍/性能长稳；未测完整 22 色/图标/tips/inline preedit/翻页滚轮；未测自研 Deployer；仍是部分 S1，**不是 S1 go / D17 结论**。
- DpiValue=4/5/6/8 均 168（round 7 追加；`setdpi-6-reboot.txt`、`setdpi-8-reboot.txt`、`setdpi-200-reboot.txt`、`query-dpi-simple.txt`）。
- SetDPI.exe 在本 VM 失效的原因未深究（可能 Hyper-V 显示栈/未公开 API 行为）；最终以注册表 + 重启生效，并在 probe 中确认实际 DPI，不是只看注册表值。

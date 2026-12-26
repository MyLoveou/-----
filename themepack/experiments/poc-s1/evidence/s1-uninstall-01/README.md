# S1 uninstall-01 · 官方卸载 Weasel 后：TSF 移除、进程清理、系统输入可用（含自研 UI 前置验证）

> 2026-12-27 · 隔离 VM `THEMEPACKLAB` / 26300.9457 / 1920×1080 / 100% DPI / clean 起点；**官方 `uninstall.exe /S`**，不是仅 restore checkpoint。**仍不是 S1 go。**

## 流程与结果

1. **安装 + 自研候选 UI 前置**（`s1-preuninstall-01/`）：
   - 官方 Weasel 0.18.0 安装（`C:\Program Files\Rime\weasel-0.18.0`，`uninstall.exe` 96,886 B）；`point-tsf-to-custom-ui-01.ps1` 把 64-bit TSF CLSID InprocServer32 指向 `C:\ThemePack\build-weaselx64-custom-ui-01.dll`；`select-weasel8` 选中 Weasel（托盘 `拼`→小狼毫）。
   - WinForms 宿主 `nihao` → 自研 Aurora 候选窗（`render ok=1 dpi=96 px=463x149 cands=5`）→ 空格 → **`你好`**；modules 含 `build-weaselx64-custom-ui-01.dll (1036288)`；`02-custom-candidate-crop.png`、`03-after-space-crop.png`、`panel.log`、`typing-log.txt`。
2. **官方卸载**（`uninstall-log.txt`；`uninstall-weasel.ps1` 以 hidden 计划任务运行）：
   - before：`installed=True tsf=C:\ThemePack\build-weaselx64-custom-ui-01.dll serverProcs=1`。
   - `uninstall.exe /S`（pid 4596）**exit 0**；约 5s 后：
     - `C:\Program Files\Rime\weasel-0.18.0` **不存在**（`installed=False`）；
     - **`TSF=` 空**（`HKLM\...\CLSID\{A3F4CDED-...}\InprocServer32` 无值；WOW6432Node 也无值）；
     - 卸载注册表项无 Weasel/小狼毫；
     - `WeaselServer`/`WeaselDeployer` 进程数 **0**；
     - `C:\Program Files\Rime` 父目录仍在（`rimeDir=True`），其下无可枚举文件/子目录 → **空 leftover 父目录**；`probe-post-uninstall.txt`。
3. **卸载后系统输入**：
   - `s1-after-uninstall-01/`（`typing17-after-uninstall.ps1`）：`modules=`（无 weasel/rime），`nihao` → 文本框纯文本 **`nihao`** → 空格 `nihao `；前景保持宿主 → 普通文本输入可用（Microsoft Pinyin 英文模式；`rimeInstalled=True` 因 `C:\Program Files\Rime` 空父目录存在，实际 Weasel 程序目录/TSF 已无）。
   - `s1-after-uninstall-cn-01/`（`typing18-after-uninstall-cn.ps1`，Shift 切中文）：截图出现 **Microsoft Pinyin 系统候选条**（`ni'hao`；1 你好 2 你号 3 拟好 …，`02-custom-candidate-crop.png`），同时微软拼音首启“启用来自必应的建议”提示抢焦点 → 文本框空、空格未提交（与 round 7 相同的系统首启提示，不是自研 UI）。`modules=`、无 Weasel。
   - 说明：卸载后回到 Microsoft Pinyin 英文模式；中文候选条可见证明系统 IME 未被破坏；未完成中文提交（首启提示），不夸大。
4. **VM 最终恢复 clean**：`Restore-VMCheckpoint clean` + probe（`vm-after-restore-probe.txt`、各目录 `restore-clean-log.txt`）：Dotnet 未装、102.06 GB、仅 clean。

## 限制

- 只测官方 `uninstall.exe /S` 一次；未测卸载后 Weasel 用户词库/配置目录（`%APPDATA%\Rime`）清理/保留策略（本证据未列该目录）；`C:\Program Files\Rime` 空父目录未删（uninstaller 行为）。
- 系统中文提交被微软拼音首启 Bing 提示打断（未重试）；系统输入只证明普通文本 + 系统候选条，未证明卸载后长稳。
- 自研 UI 仍是 S1 首切片（16 色/单 JSON、无翻页按钮/完整 22 色/四态图标等）；UI 前置证据仅 WinForms 100% DPI（历史多宿主/DPI 证据仍在）。
- **不是 S1 go；不是 D17；G1 未评审。**

## 证据文件

- `s1-preuninstall-01/`：自研 UI 在卸载前工作（截图/panel.log/typing-log）。
- `s1-uninstall-01/`：`uninstall-log.txt`、`probe-post-uninstall.txt`、本 README、restore/probe。
- `s1-after-uninstall-01/`：卸载后普通文本输入（截图/typing-log）。
- `s1-after-uninstall-cn-01/`：卸载后 Microsoft Pinyin 系统候选条（截图/typing-log）。
- 脚本：`../../vm/uninstall-weasel.ps1`、`../../vm/typing/typing16-preuninstall.ps1`、`typing17-after-uninstall.ps1`、`typing18-after-uninstall-cn.ps1`、`../../vm/run-r16-*.ps1`。

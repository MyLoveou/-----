# S1 server-our-build-01 · 我们的 WeaselServer 构建 + 官方 data + 自研 UI

> 2026-12-27 · 隔离 VM `THEMEPACKLAB` / 26300.9457 / 1920×1080 / 100% DPI。**只验证 server；WeaselDeployer 未在此轮测试。不是 S1 go。**

## 结果

- 用官方 Weasel 0.18.0 安装包安装 → 安装目录 `C:\Program Files\Rime\weasel-0.18.0`（官方 data 68 files，未改）。
- 将官方 `WeaselServer.exe` 备份为 `WeaselServer.official.exe`（sha256 `eed64f58b5d194c0154aa5d1d1f303c01b35711e7ca990ff3f64dcec23e1de07`），换成我们 **build-01 原始构建**的 `WeaselServer.exe`：
  - 实际文件 2,317,824 B，sha256 **`db33fb0da230a9773bcb3e963b5849c8fb15ad31a9453f5d97c193355b3b6554`**（`swap-server-our-build.txt`、`server-and-tsf-state-before-restore.txt`）。
  - 重启后 `WeaselServer` 进程（PID 6064，Path=`C:\Program Files\Rime\weasel-0.18.0\WeaselServer.exe`，StartTime 05:12:30）运行的是该 hash 的 exe；TSF `InprocServer32` 仍指向自研 UI DLL `C:\ThemePack\build-weaselx64-custom-ui-01.dll`（sha256 `2b003892…`）。
- 运行 WinForms 宿主（`typing12-ourserver.ps1`，Aurora 深色主题）：
  - `after typing edit=[] foreground=ThemePack S1 Typing Host`；`modules=C:\ThemePack\build-weaselx64-custom-ui-01.dll (1036288)`；
  - `after space edit=[你好] foreground=ThemePack S1 Typing Host`；
  - 面板日志 `render ok=1 dpi=96 px=463x149 cands=5 preedit_len=5 page=1/1`（Aurora/96）。
- 结论：**我们的 WeaselServer 构建可替换官方 server、配合官方 data + librime、自研 TSF/UI 完成真实拼音→候选→提交**。官方 data 与 user Rime 目录未修改；VM 测试后已恢复 clean（`restore-clean-log.txt`；probe 结果见 `../../s1-host-matrix-win32-01/vm-after-restore-probe.txt`）。
- 之前 `s1-custom-ui-*` 和 `s1-raw-input-01` 用的是官方安装包自带 server；本证据是首个“自研 server + 官方 data + 自研 UI”的组合。`WeaselServer.exe` 是 build-01 的原始上游构建（不是本轮 custom UI 构建；Server 不使用 WeaselPanel）；`WeaselDeployer.exe` 自研构建 + 官方 data **尚未**组合测试。

## 证据文件

- `02-custom-candidate.png` / `02-custom-candidate-crop.png`：自研 UI 候选窗；`03-after-space.png` / `03-after-space-crop.png`：提交后。
- `typing-log.txt`、`panel.log`、`swap-server-our-build.txt`、`server-and-tsf-state-before-restore.txt`、`run-typing12-task.txt`、`restore-clean-log.txt`。
- 官方备份 hash 与实际文件 hash 均记录在 `swap-server-our-build.txt`；备份文件随 clean 恢复移除。

## 复现

1. clean VM 安装官方 Weasel 0.18.0；部署自研 UI DLL + 主题；`InprocServer32` 指向自研 UI。
2. 将 `experiments/poc-s1/evidence/build-01/WeaselServer.exe` 拷入 VM；停止官方 server，备份 `WeaselServer.exe`→`WeaselServer.official.exe`，替换并启动；核对进程 Path 与文件 hash。
3. 选中小狼毫；计划任务 `/IT` 运行 `typing12-ourserver.ps1`；截图/日志；核对 `swap`/状态记录。
4. Restore clean + probe。

## 限制

- 单 VM / 单用户 / WinForms 宿主 / 100% DPI；未测 WeaselDeployer 自研构建、自研 WeaselServer 的长期运行/多实例/异常恢复/性能/安全；未测不同 data 版本。
- 不是 S1 go/D17 结论；host 矩阵的 Notepad/浏览器/UWP/管理员/150–200% DPI 仍未做。

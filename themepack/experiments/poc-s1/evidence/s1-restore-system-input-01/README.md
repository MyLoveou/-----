# S1 restore-system-input · clean 恢复后（无 Weasel）系统输入可用性

> 2026-12-27 · 隔离 VM `THEMEPACKLAB` / 26300.9457 / 1920×1080 / 100% DPI。**这是 clean checkpoint 恢复后的系统输入采样，不是运行官方 uninstaller 的卸载测试。**

## 结果

- `Restore-VMCheckpoint -Name clean` 后（restore/after-restore probe 见 `s1-host-matrix-notepad-01/vm-after-restore-probe-final.txt` 与各目录 `restore-clean-log.txt`）：
  - `rimeInstalled=False`；TSF `InprocServer32` 为空（Weasel 未注册）；host modules 无 weasel/rime；无自研候选面板。
- **`s1-restore-system-input-01`（Microsoft Pinyin 英文模式）**：WinForms 宿主（`typing13-after-restore.ps1`）`nihao` → 文本框 `nihao` → 空格 `nihao `；前景保持宿主。系统输入在普通文本路径可用。
- **`s1-restore-system-input-02`（切到中文模式）**：用 `keybd_event(VK_SHIFT)` 切中文后，屏幕出现 **Microsoft Pinyin 系统候选条**（`ni'hao`；`1 你好 2 你号 3 拟好 …`，见 `02-custom-candidate.png`），同时弹出微软拼音首启"启用来自必应的建议"提示并抢焦点 → 文本框仍空、空格未提交。这是 Microsoft Pinyin 自己的提示，不是自研 UI；它证明卸载/恢复后系统 IME 的候选 UI 仍能工作。
- **`s1-restore-system-input-03`（提示后英文回退）**：尝试点掉提示后（`after-bing-dismiss foreground=选择 管理员...`；点击命中未必是按钮），模式回到英文，`nihao` 再次变成纯文本 `nihao`。未再重试中文提交。
- 截图：`s1-restore-system-input-01/02-custom-candidate.png`（纯文本 `nihao`）、`s1-restore-system-input-02/02-custom-candidate.png`（**Microsoft Pinyin 系统候选条**）、`03-after-space.png` 等。

## 结论与限制

- **支持**：clean 恢复移除 Weasel TSF/server 后，宿主普通文本输入正常；Microsoft Pinyin 中文候选条可显示（系统 IME 未被破坏）。
- **未证明**：没有运行官方 uninstaller / 仅 restore clean；未验证官方卸载流程后的 profile/TSF 残留/重启后输入；未在系统 IME 下完成中文提交读回（首启提示抢焦点）；未测 Edge/UWP/管理员宿主下系统输入。
- 因此只作"恢复后系统输入可用"的部分证据；**不是 S1 go**。VM 最终再次 `Restore-VMCheckpoint -Name clean` 并 probe（`s1-host-matrix-notepad-01/vm-after-restore-probe-final.txt`）。

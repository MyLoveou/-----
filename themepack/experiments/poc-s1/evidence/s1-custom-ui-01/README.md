# S1 custom-UI-01 · 自研候选窗接入 WeaselUI：真实宿主内已替换上游 WeaselPanel

> 状态：**S1 核心接缝已打通（第一个 in-host 证据）**；仍是 **部分 S1**，不是 S1 go / D17 结论。  
> 2026-12-27 · 对应 `Weasel pin 3c7b5a5fbd08441d3016fc187559304074ffca2e`，隔离 VM `THEMEPACKLAB`（26300.9457，1920×1080，100% DPI）。

## 结论

- 在 **不改 `weasel::UI` facade / WeaselTSF / IPC / WeaselServer** 的前提下，用新的 `ThemePackPanel` 替换 `WeaselUI/UIImpl` 中原先的 `WeaselPanel`；窗口/绘制/鼠标命中由它实现，**渲染直接复用 `ThemePack.InputPreview` 的布局与 D2D/DWrite/WIC 渲染器**。
- VM 中用官方 Weasel 0.18.0 的 server/data/rime.dll，把 64-bit TSF `InprocServer32` 指向我们构建的 `C:\ThemePack\build-weaselx64-custom-ui-01.dll`；WinForms 宿主进程 **modules 记录加载了该 DLL**，面板日志记录 `panel.created`、`theme.loaded`、`render ok=1`。
- 输入 `nihao` 时，**出现在宿主进程内的是自研 Aurora 深色圆角候选窗**（preedit `ni hao`，高亮 `1 你好`，2–5 候选，蓝色高亮胶囊、4 层投影、圆角面板），不是上游 WeaselPanel 灰色视图；空格提交 `你好`，前景始终保持 `ThemePack S1 Typing Host`。
- **鼠标点击验证**：输入 `nihao` 后点击第 3 候选 `逆號`，文本框读回 **`逆號`**；面板日志 `mouse.down index=2` → `mouse.select index=2`，前景仍是宿主（未抢焦点）。
- **主题切换验证**：`THEMEPACK_S1_THEME=C:\ThemePack\themes\lumen-light.json` 时，使用同一 DLL/同一 TSF，渲染为 **竖向浅色圆角候选窗**（橙色高亮）；证明主题 JSON 驱动渲染生效，且横向/纵向两种布局都能在宿主内显示。该次光标停在第 3 候选上（上一次点击测试留下的鼠标位置），hover 将高亮移到 `逆號`，所以空格提交 `逆號`——这也顺带验证了 hover。
- 证据：[s1-custom-ui-01](#s1-custom-ui-01-aurora-dark-键盘提交)（Aurora 深色横向、空格提交）、[s1-custom-ui-02](#s1-custom-ui-02-aurora-dark-鼠标点击)（点击第 3 候选）、[s1-custom-ui-03](#s1-custom-ui-03-lumen-light-主题切换--竖向)（Lumen 浅色竖向 + hover）。

## 构建与集成（可复现）

- 集成方式：`WeaselUI/WeaselUI.cpp` 的 `UIImpl` 从 `WeaselPanel panel` 改为 `ThemePackPanel panel`；`WeaselUI.vcxproj` 加入 `ThemePackPanel.cpp` 与 `themepack/InputPreview` 的 19 个 `.cpp`，include 路径加 `WeaselUI\themepack\InputPreview`，并加 `/utf-8`。`WeaselPanel.cpp` 等上游源码保留但不再被 `UIImpl` 使用。
- 复现文件：[weasel-ui-01/](../../weasel-ui-01/)：`build-custom-ui.ps1`、`weasel-ui.patch`（只含被改的两个 tracked Weasel 文件）、`files/ThemePackPanel.{h,cpp}`。脚本会把本仓库 `src/ThemePack.InputPreview` 同步到 `C:\ThemePackBuild\weasel\WeaselUI\themepack\InputPreview`，应用 patch，`msbuild WeaselTSF Release x64`。
- 构建结果：`weaselx64.dll` **1,010,688 B，sha256 `2b0038924f80b27aba5ce42307f90305a766d7f2dfe32848936b64e9a7c01995`**（`build.log`；同一脚本重跑 hash 相同）。原始 build-01 构建 hash `6ea4b089…` 保留在 `build-01/` 历史证据。
- VM 部署（仅隔离 VM，测试后 clean 恢复）：官方 installer 安装 server/data；`C:\ThemePack\build-weaselx64-custom-ui-01.dll` = 上述构建；64-bit CLSID `{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\InprocServer32` 指向它；`THEMEPACK_S1_THEME` 指向 `C:\ThemePack\themes\aurora-dark.json`（或 lumen）；`THEMEPACK_S1_UI_LOG` 指向 `panel.log`。没有在主机运行/注册壳层或输入法。

## 实现要点（ThemePackPanel）

- `Refresh`：从 `weasel::UI::ctx()/status()` 映射 preedit/aux（aux 在 preedit 为空时回退）、候选 label/text/comment、highlighted、page（0-based → 1-based）；`UIStyle` 仅用于运行时上下文，**当前候选窗样式来自主题 JSON**（`THEMEPACK_S1_THEME`，缺省 `C:\ThemePack\themes\aurora-dark.json`；加载失败回退 `Style` 默认值并记日志）。
- 用 `TextMeasurer + ComputePreviewLayout + PreviewCanvas + PreviewRenderer` 离屏渲染到 WIC 32bpp PBGRA；`UpdateLayeredWindow` 以 `WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST` 弹出，保留逐像素 alpha/阴影；`WM_MOUSEACTIVATE` 返回 `MA_NOACTIVATE`。
- 鼠标：候选命中用与 `PreviewRenderer` 一致的 DIP 公式换算到像素；移动→hover 回调（`m_uiCallback(nullptr,&i,...)`）；按下→高亮；抬起→选择回调（`m_uiCallback(&i,...)`）；滚轮→翻页回调；`SetCapture` 保证按下/抬起配对。键盘仍完全由 WeaselTSF 处理。
- 定位：`UpdateInputPosition` 保存光标矩形；窗口 `x=rc.left-pad, y=rc.bottom+6-pad`，按锚点显示器 work area 夹取（`shadowPad` 含在画布内）；`WM_DPICHANGED` 重算。`ShowWithTimeout`/`IsCountingDown` 保持 UI facade 语义。
- 诊断：`THEMEPACK_S1_UI_LOG` 写 ASCII/UTF-8 行；面板日志包含 `panel.created`、`theme.loaded`、`render ok=... dpi=... px=... cands=... preedit_len=... page=...`、`mouse.down/select`、`mouse.wheel`、`panel.move`、`autohide`、`dpi.changed`。

## 证据目录

### s1-custom-ui-01（Aurora dark，键盘提交）
- `02-custom-candidate-crop.png` / `02-custom-candidate.png`：自研候选窗（`ni hao`；1 你好…5 你）；`03-after-space-crop.png`：空格提交后。
- `typing-log.txt`：`after typing edit=[] foreground=ThemePack S1 Typing Host` → 空格 → `after space edit=[你好]`；`modules=C:\ThemePack\build-weaselx64-custom-ui-01.dll (1036288)`。
- `panel.log`：`panel.created`、`theme.loaded C:\ThemePack\themes\aurora-dark.json`、`render ok=1 dpi=96 px=463x149 cands=5 preedit_len=5 page=1/1` 等。
- `build.log`、`point-tsf-to-custom-ui-01.txt`、`run-typing9-task.txt`、`restore-clean-log.txt`、`vm-after-restore-probe.txt`。

### s1-custom-ui-02（Aurora dark，鼠标点击）
- `01-candidate-crop.png`：点击前候选窗；`02-after-click-crop.png`：点击第 3 候选后文本框 `逆號`。
- `typing-log.txt`：`after typing edit=[] foreground=ThemePack S1 Typing Host` → `after click-3 edit=[逆號] foreground=ThemePack S1 Typing Host`；`panel.log` 记录 `mouse.down index=2`、`mouse.select index=2`。

### s1-custom-ui-03（Lumen light，主题切换 + 竖向 + hover）
- `02-custom-candidate-crop.png`：浅色竖向候选窗，高亮项 `1 逆號`（橙色）；`panel.log`：`theme.loaded C:\ThemePack\themes\lumen-light.json`、`render ok=1 dpi=96 px=346x326 cands=5`。
- `typing-log.txt`：光标遗留 hover 使高亮到逆號，空格得到 `逆號`；前景保持宿主。

## 限制（不要当成 S1 完成）

- **只测 1 个 WinForms 宿主 / 1920×1080 / 100% DPI**；未测 Notepad、浏览器、UWP/打包、管理员宿主、150/200% DPI、多屏/混合 DPI。`WM_DPICHANGED` 仅有代码路径，未实测。
- 未做正式 owned 检查、点击穿透/不抢焦点之外的焦点矩阵、键盘/无障碍；前景日志表明本次点击/输入未抢焦点，但非完整焦点测试。
- 主题仍用 **16 色子集 + 单主题 JSON**（`aurora`/`lumen`），不是 Weasel 完整 22 色/图标/`UIStyle` 全映射；未绘状态图标、提示 tips、候选分页按钮、上下页点击；**翻页只留了鼠标滚轮回调，尚未实测**；aux 只在 preedit 空时回退显示；inline preedit 未实现；未做候选截断/图标/真实模糊阴影。
- 预览模式只做了基础定位，未实现拖动/预览主窗联动；`WeaselDeployer`/设置预览未测；未替换/改造 WeaselServer/Deployer；未测我们自己的 server/deployer + 官方 data 组合。
- 未做性能测量、频繁刷新/泄漏、长时间运行；GDI 分层窗口是 S1 接缝验证实现，不是最终性能/渲染架构结论。
- **未验证**：S1 完整宿主矩阵、DPI、卸载/恢复后输入、真实用户系统；**D17/S1 go 仍未结论**；S1→S2 仍未开始。

## 复跑步骤（隔离 VM；本次已执行并恢复 clean）

1. clean 检查点开机；安装官方 Weasel 0.18.0（`weasel-0.18.0.0-installer.exe /S`）；等待 WeaselServer。
2. 用 `build-custom-ui.ps1` 构建；将 `artifacts/s1-weasel-ui/weaselx64.dll` 复制为 VM `C:\ThemePack\build-weaselx64-custom-ui-01.dll`。
3. 复制 `theme-aurora-dark.json`/`theme-lumen-light.json` 到 `C:\ThemePack\themes\`；`InprocServer32` 指向自定义 DLL。
4. 关闭 OneDrive/设置窗口（OneDrive 首次启动 toast 会挡托盘/抢焦点）；点击托盘输入指示器（约 1747,1051）→ 菜单“小狼毫”行（约 1600,940）→ 托盘出现 Weasel 图标。
5. 计划任务 `/IT` 运行 `typing/typing9.ps1`（aurora 键盘）、`typing10-click.ps1`（aurora 点击第 3 候选，坐标约 305,246）、`typing11-theme.ps1`（lumen）；见 `../../vm/typing/README.md`。
6. 收集证据后 `Restore-VMCheckpoint -Name clean` 并 probe：`dotnet` 未装、空闲 ≈102.06 GB、IP 172.31.174.196、checkpoint 仅 clean；官方 Weasel/注册表改动/计划任务/主题/日志均随 clean 移除。

已知 VM 操作坑：OneDrive 通知/设置会挡托盘并抢焦点；输入切换菜单在 100% DPI 1920×1080 下“小狼毫”行中心约 `(1600, 940)`（不是 938/885）；干净恢复后必须重新选小狼毫。

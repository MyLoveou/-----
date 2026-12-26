# S1 host-matrix-edge-02 · Microsoft Edge（Chromium）浏览器宿主内自研候选窗

> 2026-12-27 · VM `THEMEPACKLAB` / 26300.9457 / 1920×1080 / 100% DPI / clean；**浏览器宿主成功；仍不是 S1 go。**

## 结果

- 环境：官方 Weasel 0.18.0 + 自研 UI DLL（`point-tsf`）；**选择 Weasel 成功**：`select-weasel9.ps1`（tray `拼` 点击 **(1715,1051)**、菜单小狼毫行 **(1600,940)**；因本轮托盘多出图标，旧 `select-weasel8` 的 1752 命中 Quick Settings 失败）；`selection-menu-crop.png` 显示菜单含“小狼毫”，`selection-after-crop.png` 托盘显示 Weasel 激活（A + 双框图标）。
- Edge：`msedge.exe --no-first-run --no-default-browser-check --new-window file:///C:/ThemePack/edge-host.html`；窗口 `Chrome_WidgetWin_1 | ThemePack S1 Edge Host - 用户配置 1 - Microsoft​ Edge`；点击 textarea 聚焦（fg 保持 Edge）。
- `nihao` → **自研 Aurora 候选窗**（`ni hao`；1 你好 2 妳好 3 逆號 4 擬好 5 你；圆角深色）显示在 Edge 页面上；`02-candidate-crop.png`。
- `modules=msedge[7044]:C:\ThemePack\build-weaselx64-custom-ui-01.dll (1036288)` → **自研候选 UI 在 Edge 进程内**加载；前景始终 Edge。
- 空格 → Ctrl+A/C → 剪贴板 **`你好`**（`clipboard=[你好]`）；`03-after-space.png`。
- 说明：`panel.log MISSING`——Edge 的输入/TSF 宿主进程未继承 `THEMEPACK_S1_UI_LOG`（或经 broker 启动）→ 本次没有面板日志；以 **截图 + Edge 模块列表 + 剪贴板** 证明。`THEMEPACK_S1_THEME` 仍为 aurora-dark（截图颜色/布局与 Aurora 一致）。
- 证据：`typing-log.txt`、`01-edge.png`、`02-candidate-crop.png`、`03-after-space.png`、`selection-menu-crop.png`、`selection-after-crop.png`、`selection-log.txt`、`restore-clean-log.txt`、`vm-after-restore-probe.txt`。
- 对照失败：`../s1-host-matrix-edge-01/`（选择失败→Microsoft Pinyin 候选条，modules 空），不应当作宿主结果。

## 限制

- 只用本地 `file:///` HTML textarea 的单页；未测地址栏/搜索框、复杂网页（Monaco/Canvas/input method composition）、多标签/多窗口、Edge 首次运行/欢迎页（`--no-first-run` 跳过）、Edge 在 150%/175% DPI、锁屏/长稳。
- Edge 未继承 UI 日志环境变量 → 无 `panel.log`；只能截图/模块/剪贴板；未测自研候选窗的 hover/点击选择（Edge 中仅空格选择）。
- 浏览器是 Chromium/Win32 桌面应用（WebView2/Edge）；不是纯 UWP/AppContainer。
- 不是 S1 go；D17 未触发。

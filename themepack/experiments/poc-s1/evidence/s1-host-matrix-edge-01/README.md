# S1 host-matrix-edge-01 · 选择失败对照（Microsoft Pinyin 候选条，不是自研 UI）

> 2026-12-27 · 负例/踩坑记录，**不是宿主成功证据**；成功证据见 `../s1-host-matrix-edge-02/`。

- 本轮初始用旧 `select-weasel8.ps1`（tray 点击 1752,1051、菜单 1600,940）；但本轮托盘布局变化（多出 X 等图标，`拼` 在 ~1715、1752 是网络/Quick Settings）→ `log.txt`：`menu foreground=快速设置`；未选中 Weasel。
- 随后 Edge 中 `nihao` 出现的是 **Microsoft Pinyin 系统候选条**（`02-candidate-crop.png`：白底、`ni'hao`、7 个候选、右侧图标），不是 Aurora；`modules=` 空；`panel.log MISSING`；剪贴板仍得到 `你好`（系统拼音提交）。
- 结论：**托盘坐标随图标数量/通知变化**，必须用选择后的托盘截图/模块确认；本目录只证明“选择失败时是系统拼音”，不计入浏览器宿主成功。成功运行改 `select-weasel9.ps1`（拼 1715,1051）后见 edge-02。
- 证据：`typing-log.txt`、`02-candidate-crop.png`、`03-after-space.png`；restore/probe。

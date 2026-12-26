# M0 S1 · 输入法 TSF 边界 + 自研候选 UI 接缝（第一切片）

> **状态：S1 第一切片 + 原始 Weasel x64 构建 + VM 真实输入基线 + 自研候选窗首个 in-host 接缝 + 第二宿主（Win32 EDIT）+ 自研 WeaselServer 构建组合 + 150%（144 DPI）/175%（168 DPI）宿主内验证 + **打包版 Notepad / elevated 管理员 Win32 host / clean 恢复后系统输入**（仍 partial）；不是 S1 完成，不是 D17/G1 结论。**
> 2026-12-27 · 对应 [06 §2.2 S1](../../../设计/06-落地方案与验证计划.md) 与 [04 §5 输入法](../../../设计/04-各表面技术方案.md)。
> 已做：①「**自研候选窗渲染器核心 + `WeaselThemePreview` 只读 harness 可行性**」；②**原始 WeaselTSF / WeaselServer / WeaselDeployer x64 Release 构建成功**（上游 WeaselUI）；③**VM 真实输入基线**：官方 Weasel 0.18.0 与我们的 build-01 `weaselx64.dll` 都被成功加载；选中小狼毫 → 输入 `nihao` → 宿主进程内候选窗 → 空格提交得到 `你好`；④**自研候选 UI 接缝（本轮）**：`ThemePackPanel` 替换 `WeaselUI/UIImpl` 的 `WeaselPanel`，在 VM 宿主进程内用 **`ThemePack.InputPreview` 渲染器**显示 Aurora 深色圆角候选窗（`ni hao`/候选），空格提交、鼠标点击第 3 候选提交 `逆號`、切到 Lumen 浅色竖向主题、hover 均可用，前景保持宿主；⑤**第二宿主**：经典 Win32 EDIT 独立进程（非 WinForms）内同样显示自研候选窗、空格提交 `你好`；⑥**自研 WeaselServer（build-01 `db33fb0d…`）+ 官方 data + 自研 UI** 组合跑通 `nihao`→候选→`你好`；⑦**DPI 矩阵**：DPI-aware Win32 host 在 **150%（144 DPI）** 与 **175%（168 DPI）** 下自研候选窗按 1.5×/1.75× 像素渲染（`px=694x223` / `809x260`），空格提交 `你好`；200% 未达成（`DpiValue=4/5/6/8` 均停在 168）；⑧**打包版 Notepad**（`Microsoft.WindowsNotepad 11.2605.34.0`，MSIX 打包 WinUI 桌面应用；非纯 UWP）内自研候选窗、空格→剪贴板 `你好`；⑨**elevated 管理员 Win32 host**（`admin=True highIntegrity=True`）内候选窗/空格 `你好`；⑩**clean 恢复后**（无 Weasel TSF/server）普通文本输入正常、Microsoft Pinyin 候选条可显示（首启 Bing 提示抢焦点，中文提交未完成；未跑官方 uninstaller）。**未做**：完整 22 色/图标/状态tips/inline preedit、翻页点击/滚轮实测、**纯 UWP/AppContainer/Edge/Start 搜索、elevated Notepad**、200% DPI/多屏/混合 DPI、WinForms 非100% DPI、owned 正式检查、`WeaselThemePreview` 接共享 renderer、官方 uninstaller、自研 WeaselDeployer + 官方 data；见 `evidence/s1-custom-ui-01/README.md`、`evidence/s1-host-matrix-win32-01/README.md`、`evidence/s1-server-our-build-01/README.md`。

## 1. 结论先行

- **可行（只读预览范围）**：自研 C++17 候选窗渲染器（Direct2D 1.0 + DirectWrite + WIC，无 ATL/WTL/Boost）可以在 **隔离 VM（26300.9457）** 上以只读方式、无 TSF/Server/网络/用户配置访问，稳定渲染固定 `Context` + Weasel 风格样式为 PNG。
- **已跨过构建门槛（原始 shell）**：`weaselx64.dll`（WeaselTSF+上游 WeaselUI）、`WeaselServer.exe`、`WeaselDeployer.exe` 已从 pin 源码 + Boost 1.88 + prebuilt librime 1.19.0 构建成功（x64 Release，0 errors）；**尚未在 VM 安装/注册/运行**。
- **已跨过真实输入基线**：VM 内官方 Weasel 0.18.0 与我们构建的 `weaselx64.dll` 都可加载；交互式宿主进程中输入 `nihao` 出现候选窗、空格提交 `你好`；我们构建的 DLL 被测试进程实际加载（`modules=C:\ThemePack\build-weaselx64.dll`）。**该基线候选窗是上游 WeaselUI。**
- **已打通自研候选 UI 第一个 in-host 接缝（本轮）**：`ThemePackPanel` 替换 `WeaselUI/UIImpl` 的 `WeaselPanel`；VM 中加载自研 `weaselx64.dll`（`modules=C:\ThemePack\build-weaselx64-custom-ui-01.dll`），host 进程内出现 **自研 Aurora 深色圆角候选窗**（由 `ThemePack.InputPreview` 的 `TextMeasurer + LayoutEngine + PreviewCanvas + PreviewRenderer` 绘制），空格提交 `你好`；鼠标点击第 3 候选读回 `逆號`（日志 `mouse.down index=2`→`mouse.select index=2`）；切 Lumen 浅色主题得到竖向窗口；输入/点击前后前景保持 `ThemePack S1 Typing Host`。证据 `evidence/s1-custom-ui-01/README.md`。
- **仍未证明（S1 完成态）**：仅 1 个 WinForms 宿主 / 1920×1080 / 100% DPI；未测 Notepad、浏览器、UWP/打包、管理员宿主、150/200% DPI、多屏；未做完整 22 色/图标/inline preedit、翻页点击/wheel 实测、owned 正式检查、WeaselServer/Deployer 自有构建组合；**D17「接缝是否成立」仍未结论**，不宣称 go。

## 2. 本次实际运行

| 运行 | 环境 | 结果 | 证据 |
| --- | --- | --- | --- |
| `preview-local-01` | 主机 BuildTools / Windows；执行渲染 | 12/12 renders，12/12 checks，`PASS` | `evidence/preview-local-01/` |
| `preview-vm-01` | Hyper-V guest `THEMEPACKLAB`，Windows 11 专业版 26H2，**build 26300.9457**，4 vCPU / 8GB，无真实 GPU；PowerShell Direct | 12/12 renders，12/12 checks，`PASS`；exe SHA256 与主机一致 | `evidence/preview-vm-01/`（+ `vm-context.json`、restore log、after-restore probe） |
| `build-01` | 主机 VS 2022 BuildTools / MSVC 14.44；x64 Release | 原始 `weaselx64.dll`/`WeaselServer.exe`/`WeaselDeployer.exe` 构建成功（上游 WeaselUI） | `evidence/build-01/` |
| `s1-raw-input-01` | VM 26300.9457，官方 Weasel 0.18.0 安装 + 自建 TSF 替换（raw 输入基线） | 官方与 build-01 TSF 都被宿主加载；`nihao`→候选窗→空格 `你好`（**上游 WeaselUI**） | `evidence/s1-raw-input-01/` |
| `s1-custom-ui-01/02/03` | VM 26300.9457；官方 server/data + **自研 UI `weaselx64.dll` sha `2b003892…`**；WinForms 宿主 1920×1080/100% DPI | **自研候选窗**：Aurora 深色横向（空格 `你好`）；点击第 3 候选 `逆號`；Lumen 浅色竖向（hover，空格 `逆號`）；前景保持宿主 | `evidence/s1-custom-ui-01/`（README 含 01/02/03） |
| `s1-host-matrix-win32-01` | VM；**经典 Win32 EDIT 独立进程**（非 WinForms，C++ host）+ 自研 UI/官方 server/data；1920×1080/100% DPI | 自研 Aurora 候选窗；空格提交 `你好`；前景 host；modules custom DLL；面板日志 `render ok=1 … cands=5` | `evidence/s1-host-matrix-win32-01/`（+ [hosts/win32-edit-host/](hosts/win32-edit-host/)） |
| `s1-server-our-build-01` | VM；官方 data + **自研 WeaselServer（build-01 `db33fb0d…`）+ 自研 UI（`2b003892…`）**；WinForms 宿主 100% DPI | `nihao`→自研 Aurora 候选窗→空格 `你好`；server 进程/hash 核对；前景保持宿主 | `evidence/s1-server-our-build-01/` |
| `s1-dpi-150-win32-01` / `s1-dpi-175-win32-01` | VM 1920×1080；DPI-aware Win32 EDIT host；PerMonitorV2；150%=144 DPI、175%=168 DPI（`DpiValue=2`/`4` + 重启） | 自研 Aurora 候选窗按真实 DPI 渲染：`dpi=144 px=694x223`、`dpi=168 px=809x260`；`nihao`→空格 `你好`；前景 host | `evidence/s1-dpi-150-win32-01/README.md`、`s1-dpi-175-win32-01/` |
| `s1-host-matrix-notepad-01` | VM 100% DPI；**打包版 Microsoft.WindowsNotepad 11.2605.34.0**（MSIX WinUI；class=Notepad）；elevated 控制器 | 自研 Aurora 候选窗；`nihao`→空格→剪贴板 `你好`；Notepad modules custom DLL；panel `px=463x149` | `evidence/s1-host-matrix-notepad-01/` |
| `s1-host-matrix-notepad-admin-01` | VM 100% DPI；官方 Weasel + 自研 UI；**elevated（admin/highIntegrity）打包版 Notepad**（`Start-Process notepad.exe -Verb RunAs`） | 控制器 admin=True highIntegrity=True；Notepad pid 10220 `elevation=elevated`（WindowsApps 11.2605.34.0）；`modules=Notepad[10220]:custom-ui.dll (1036288)`；`panel.log` render ok dpi=96 px=463x149 cands=5；自研 Aurora 候选窗截图；空格→剪贴板 **`你好`**，前景 `*你好 - Notepad`；VM restore clean | `evidence/s1-host-matrix-notepad-admin-01/README.md` |
| `s1-uninstall-01`（+`s1-preuninstall-01`、`s1-after-uninstall-01`、`s1-after-uninstall-cn-01`） | VM clean；官方 Weasel 0.18.0 安装→自研 UI→**官方 `uninstall.exe /S`** | 卸载前自研候选→`你好`；uninstaller exit 0；`weasel-0.18.0` 目录消失、TSF InprocServer32 空、server/deployer procs 0、无卸载项；卸载后普通文本 `nihao` 正常、Shift 出现 **Microsoft Pinyin 系统候选条**（首启 Bing 提示抢焦点，中文提交未完成）；`C:\Program Files\Rime` 空父目录残留；VM restore clean | `evidence/s1-uninstall-01/README.md` |
| `s1-host-matrix-edge-02` | VM 100% DPI；官方 Weasel + 自研 UI 已选中；**Microsoft Edge（Chromium）** 本地 `file:///` HTML textarea | 自研 Aurora 候选窗在 Edge 中显示（截图）；`modules=msedge[7044]:custom-ui.dll (1036288)`；空格→剪贴板 `你好`；前景保持 Edge；`panel.log` 缺失（Edge 未继承 UI 日志 env）；选择失败对照 `edge-01`（MS Pinyin） | `evidence/s1-host-matrix-edge-02/README.md` |
| `s1-host-matrix-startsearch-01` | VM 100% DPI；Win 键开始→Windows 搜索（UWP `Windows.UI.Core.CoreWindow | 搜索`） | **负结果**：显示 **Microsoft Pinyin 系统候选条**+首启 Bing 提示，**不是自研 UI**；SearchHost/StartMenu/TextInputHost 均无 custom modules；`panel.log` 缺失 → Windows Search UWP 宿主未加载 Weasel 自研 TSF；打包宿主以 Notepad 为准 | `evidence/s1-host-matrix-startsearch-01/README.md` |
| `s1-host-matrix-admin-01` | VM 100% DPI；elevated 控制器（admin=True highIntegrity=True）启动 Win32 host | 自研候选窗；`nihao`→空格→`你好`；前景 host；modules custom DLL | `evidence/s1-host-matrix-admin-01/` |
| `s1-restore-system-input-01..03` | VM clean 恢复后（无 Weasel）：`rimeInstalled=False`、TSF 未注册、无 custom modules | 普通文本 `nihao` 正常；切中文后 **Microsoft Pinyin 系统候选条**可见（首启提示抢焦点，中文提交未完成） | `evidence/s1-restore-system-input-01/README.md` |

- **构建位置**：本切片用主机 **VS 2022 Build Tools / MSVC 14.44.35207** 构建（`/MT` 静态 CRT，native x64，无 .NET 依赖）；**运行证据在 VM**。完整 Weasel 的 C++ 构建仍必须在合适 build VM/工具链中完成（见 §5）。
- **VM 复跑**：stage 原生 exe + inputs + matrix 脚本 → guest 运行 `run-s1-matrix.ps1 -RunContext vm` → 拉回 25 文件 → `Restore-VMCheckpoint -Name clean` → probe 核对（`Dotnet: not installed`、C: 空闲 ≈102 GB、IP 回 172.31.174.196、checkpoint 仅 clean）。VM 现为 clean；未改 VM/主机真实配置。
- 构建/运行命令：

  ```powershell
  cd D:\Project\灵感项目\桌面主题包\themepack
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build-s1-preview.ps1
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\run-s1-matrix.ps1 `
    -ExePath artifacts\s1-preview\ThemePack.InputPreview.exe `
    -InputsDir experiments\poc-s1\inputs -OutDir experiments\poc-s1\evidence\preview-local-01 -RunContext host
  ```

  VM 复跑脚本见 `vm/README.md`（stage-s1 → guest-invoke run-s1-guest → collect-s1 → restore-clean）。

## 3. 视觉证据

- `preview-contact-sheet.png`：2 主题 × 2 固定 Context @ 96 DPI（Aurora dark horizontal；Lumen light vertical）。
- `preview-dpi-scaling.png`：Aurora/pinyin 在 96 / 144 / 192 DPI 的位图尺寸（798×168 → 1197×252 → 1596×336；布局以 DIP 计算，D2D 应用 DPI）。
- 原始 12 张 PNG + 每张 `*.report.json` + `summary.json` 在 `evidence/preview-local-01/` 与 `evidence/preview-vm-01/`。

![S1 preview contact sheet](preview-contact-sheet.png)

## 4. 实现内容

**源码**：`src/ThemePack.InputPreview/`

- `main.cpp`（薄入口，14 行）：只负责调用 `Cli::PreviewApplication::Run`；CLI 解析在 `Cli/CliParser`，加载在 `Io/ThemeLoader|ContextLoader`，报告在 `Io/ReportBuilder|ReportWriter`。
- `Json/`：无第三方依赖的 JSON 读取（`JsonParser`/`JsonValue`/`JsonAccess`，支持 UTF-8/代理对）；`Utilities/`：颜色解析、文本编码、转义、页码、hex 等纯工具；`Models/`：`Color/Candidate/Style/Context/ThemeDoc/ItemLayout/PreviewLayout/FontDips` 一模型一文件。
- `Rendering/`：`TextMeasurer`（DWrite 测量）、`LayoutEngine`（纯布局计算）、`PreviewCanvas`（D2D/WIC 目标）、`PreviewRenderer`（阴影/面板/preedit/候选/高亮/页码业务绘制）、`PngEncoder`；绘制工具在 `Rendering/Utilities/`（COM RAII、HRESULT、形状、文本）。C++17，`/MT` 静态 CRT 构建。
- **渲染能力**：预编辑行（preedit）；候选标签/文本/注释；高亮候选圆角块（填充/边框/近似阴影）；水平/垂直两种布局；页指示器；主题面板圆角/边框/近似柔化阴影；按 DPI 缩放。
- **样式输入**：Weasel 风格 JSON 子集（见 `inputs/theme-*.json`）。当前消费：
  - 16 个颜色键：`back_color`、`text_color`、`preedit_text_color`、`border_color`、`shadow_color`、`candidate_text_color`、`candidate_border_color`、`candidate_shadow_color`、`hilited_candidate_back_color`、`hilited_candidate_text_color`、`hilited_candidate_border_color`、`hilited_candidate_shadow_color`、`label_color`、`hilited_label_color`、`comment_text_color`、`hilited_comment_text_color`；支持 `#RRGGBB`/`#AARRGGBB` 和 `rgb()/rgba()`。
  - 字体：`font_face/font_point`、`label_font_face/label_font_point`、`comment_font_face/comment_font_point`。
  - 几何/布局：`layout`（horizontal/vertical）、`min_width/max_width`、`margin_x/margin_y`、`spacing`、`candidate_spacing`、`hilite_padding_x/y`、`corner_radius`、`border_width`、`shadow_radius`、`shadow_offset_x/y`、`show_labels`、`show_comments`、`show_page_indicator`。
  - **未覆盖**：完整 22 色键、四态图标、`inline_preedit`/preedit attribute、圆角结构 `round_corner`、真正高斯阴影、字体 `:medium/:bold` 面列表与回退控制、色彩格式 `abgr/argb/rgba` 兼容细节；v1 完整语义待补。
- **固定输入**：2 个 theme（`theme-aurora-dark.json` 水平深色；`theme-lumen-light.json` 垂直浅色）；2 个 context（`context-pinyin-zh.json`：preedit `ni hao`、6 候选、highlighted=0、页码 1/2；`context-english.json`：preedit `theme`、4 候选、highlighted=1、ascii_mode=true、页码 1/3）。
  - **注意**：theme/context JSON 是 S1 预览 fixture，手写展开为 Weasel 风格子集，**不是 `themec` 编译器产物**；尚无 source→pack 映射。
- **只读边界**：不连接 WeaselServer/TSF、不创建窗口/不注册/不写注册表/用户目录/真实 IME 配置、不联网；只写 `--out` PNG 与 `--report` JSON。VM 运行后只留下 evidence 目录，恢复 clean 已清除。

### 12 项自动检查（`summary.json`）

- exe 存在且记录 SHA256；12 张 PNG 全产出且非空（>2 KB）；各 context/theme 组合 96/144/192 齐全；
- 每个组合的 150% 位图宽高 ≈ 96 DPI ×1.5（±2 px）、200% ≈ ×2.0（±2 px）；
- `context-english` 的 highlighted=1 渲染为 6 张（2 主题 × 3 DPI）。
- 全部通过。尚未做**像素级**主题差异/高亮差异断言（当前靠目视 + 报告/几何检查）；加入图片哈希基线或像素采样属下一步。

## 5. S1 接缝现状与下一步（原始 WeaselTSF 已构建；接缝未做）

### 5.1 本轮构建里程碑（`evidence/build-01/`）

- **已构建**（主机 build cache `C:\ThemePackBuild`，x64 Release，0 errors）：
  - `weaselx64.dll`（1,091,072 B，sha256 `6ea4b089285ea567…`；**上游 WeaselUI 绘制，未接自研 renderer**）
  - `WeaselServer.exe`（2,317,824 B）、`WeaselDeployer.exe`（1,218,560 B）
- **工具链/输入**：VS 2022 Build Tools 17.14 / MSVC **14.44.35207** / v143 / Windows SDK 10.0.26100；主机 BuildTools 补装 **ATL + ATLMFC/MFC**（`afxres.h` 需要）；**Boost 1.88.0** 静态 /MT x64（1.84 在 MSVC 14.44 下 b2 失败）；**prebuilt librime 1.19.0** Windows msvc x64（未从源码构建 librime）；Weasel pin `3c7b5a5f…`（未改源码）。
- 第一次 TSF 构建因 `afxres.h` 缺失失败（仅 ATL 不够），补 MFC 后通过；`WeaselServer`/`WeaselDeployer` 直接通过。日志/哈希/pin 在 `evidence/build-01/artifact-manifest.json`。
- **仍未做**：自研 renderer 接缝 patch；VM 安装/注册/真实输入；Rime data 部署；点击/提交/焦点/宿主矩阵/DPI。**当前产物不是自定义候选 UI 的证据**。
- **pin 决策待固化**：Weasel 子模块 `librime` pin `1c233581…` vs 设计 §3.3 `d7292702…`；本轮用官方 prebuilt **1.19.0**（来自 rime/librime release）作为构建输入；Boost 用 1.88（上游默认 1.84）。需在 build recipe/决策记录里固化，不能当最终 pin。
- **位置偏差**：设计说构建工具只在 VM；本轮在主机 BuildTools + `C:\ThemePackBuild` 构建（没有在主机运行壳层/输入法/注册）；后续需决定 build VM 方案并记录。

### 5.2 VM 真实输入基线（`evidence/s1-raw-input-01/`）

- 在隔离 VM（clean 起点）静默安装官方 **Weasel 0.18.0**（`weasel-0.18.0.0-installer.exe`，sha256 `f2eebdc0…`）；注册 TSF/TIP、WeaselServer 运行、data 68 files、语言列表含微软拼音 + 小狼毫。
- 因 PowerShell Direct 在 session 0，GUI 测试用**计划任务 `/IT`** 在 console session 1 跑；新 Notepad 打包版无可用 `MainWindowHandle`，改用**同进程 WinForms Form + 多行 TextBox** 做宿主；点击任务栏输入指示器（约 `1747,1051`）→ 系统“键盘布局”菜单 → “小狼毫”（约 `1600,938`）切换 IME。
- **官方 TSF 基线**：输入 `nihao` → 文本框仍空（composition）→ 屏幕出现**宿主进程内**候选窗（`ni hao`；1.你好 2.你好 3.逆號 4.擬好 5.你）；空格 → 文本读回 **`你好`**。截图/日志：`candidate-official.png`、`typing-official.txt`。
- **我们的 build-01 x64 TSF**：实际安装把 x64 TSF 放在 `C:\Windows\System32\weasel.dll`；直接替换 Program Files 的 `weaselx64.dll` 不生效。VM 中把 64-bit TSF CLSID `InprocServer32` 临时指向 `C:\ThemePack\build-weaselx64.dll`（sha256 `6ea4b089…`）后，新宿主进程 **modules 记录 `C:\ThemePack\build-weaselx64.dll`**；输入 `nihao` → 候选窗 → 空格提交 `你好`。见 `candidate-our-build.png`、`typing-our-build.txt`、`point-tsf-to-our-build.txt`。
- **仍是上游 WeaselUI**：候选窗是官方 WeaselPanel/D2D 样式，不是自研 renderer；主题/22 色/icons/DPI 适配未接。只验证了 1 个 WinForms 宿主 / 100% DPI / 空格提交；未测 Notepad/浏览器/UWP/管理员宿主、点击选择、焦点/owned、150–200% DPI、卸载/恢复后打字。
- **VM 已恢复 clean** 并 probe 核对（`vm-after-restore-probe.txt`）；官方 Weasel/注册表改动/计划任务/通知设置全部随恢复移除。我们构建的 `WeaselServer.exe`/`WeaselDeployer.exe` 未与官方 data 跑组合（本轮 raw 输入用的是官方安装包自带 server/data/rime.dll）。
- 排错：OneDrive 通知/设置窗口会抢焦点（测试前杀 OneDrive/SystemSettings、关 toast、点表单聚焦）；Win+Space 未切换 IME，必须走任务栏输入指示器菜单；候选 composition 期间 `Text` 为空，提交后才有字。详见 `s1-raw-input-01/README.md`。

### 5.3 上游接缝事实与计划

已读本地研究快照 `research/upstream/weasel`（**研究快照不是构建输入；构建用复制到 `C:\ThemePackBuild\weasel` 的同一 pin**）：

- **Weasel pin**：`3c7b5a5fbd08441d3016fc187559304074ffca2e`（2026-12-24；0.18 系列快照）。
- **子模块**：研究快照为 `--depth 1` 浅克隆，`librime`/`plum` 子模块**未检出**；`git ls-tree` 显示 Weasel 的 `librime` 子模块 pin 为 `1c23358157934bd6e6d6981f0c0164f05393b497`、`plum` 为 `cab9ed35289f2022b6888503750d2dfb1851dbe0`；而设计 §3.3 的 librime pin 是 `d7292702c7177d080fca037bb372146c5fb4df5b`（独立研究 clone）。**构建前必须决定并记录 pin 关系**（建议优先 Weasel 配套子模块 pin，或在独立 build checkout 中显式更新并记录）。见 `决策记录` 后续。
- **构建依赖与本次解决**：需要 MSVC（C++17）、ATL/MFC、WTL headers（repo 自带）、Boost、Windows SDK、librime；本轮已通过主机 BuildTools 补装 ATL/MFC + Boost 1.88 + prebuilt rime 1.19.0 解决；clean VM 仍没有 VS/Boost（真实输入 VM 只需部署二进制 + Rime data）。设计要求的 build VM 方案仍未建。
- **WeaselUI 接缝（源码事实）**：`include/WeaselUI.h` 定义 `weasel::UI` facade：`Create(HWND parent, bool preview_mode=false)`、`Update(Context const&, Status const&)`、`Refresh/Show/Hide/ShowWithTimeout/UpdateInputPosition`、`style()/ostyle()/uiCallback()/hwnd()`；`WeaselUI/WeaselUI.cpp` 里 `UIImpl` 持有 `WeaselPanel`；`WeaselPanel.*` 拥有 HWND 并用 `d2d.*` 绘制；布局在 `HorizontalLayout/VerticalLayout/StandardLayout/VHorizontalLayout`。`include/WeaselIPCData.h` 的 `Context` = `preedit`、`aux`、`cinfo.{currentPage,totalPages,highlighted,is_last_page,candies,comments,labels}`，`CandidateInfo` 文本为 `Text{str,attributes}`；该头文件含 Boost serialization（预览用 JSON 不依赖它）。
- **下一步（按序）**：
  1. 把当前 `Rendering/PreviewRenderer` + `Models/`（`Context`/`Style` 等）进一步提取为可共享 `CandidateRenderer`，对齐 `WeaselIPCData.h` 字段和完整 22 色/图标/阴影，预览与 WeaselUI 适配器共用；补渲染器单测/像素基线。
  2. **最小 patch series**：保留 `weasel::UI` facade，用共享 renderer/HWND 替换 `WeaselPanel` 绘制；映射 `Context/Status/UIStyle → CandidateModel`；在 VM 用同样的“InprocServer32 → 自研 DLL + 官方 server/data”方式验证：候选窗在宿主进程内、主题样式可见、可点击/可提交、不抢焦点；记录自研 renderer 是否真正加载。
  3. 宿主矩阵：Notepad、浏览器、UWP/打包、管理员宿主、100/150/200% DPI；验证 input optional、不自动提权、不替换系统输入法；卸载/恢复后可用；`WeaselThemePreview` 与共享 renderer 对齐。
  4. 补测我们的 `WeaselServer.exe`/`WeaselDeployer.exe` + 官方 data 的组合；固化 pin/构建配方（librime、Boost、MFC、build VM 或主机 build 的偏差）；结论：S1 go 或触发 D17 范围门；在此之前不宣称接缝成立。
- **本轮不做**：不安装/注册 Weasel 到真实主机、不改主机用户配置/输入法；VM 中的安装/注册/计划任务已随 clean 恢复移除。

### 5.4 自研候选 UI 首个 in-host 接缝（s1-custom-ui-01..03，本轮）

- **改哪里**：保留 `weasel::UI` facade、WeaselTSF、IPC、WeaselServer/data 不变；只把 `WeaselUI/UIImpl` 的 `WeaselPanel` 换成 `ThemePackPanel`（新文件 `ThemePackPanel.{h,cpp}`），并在 `WeaselUI.vcxproj` 加入 `ThemePackPanel.cpp` + `themepack/InputPreview` 的 19 个 `.cpp`（include 路径与 `/utf-8`）。上游 `WeaselPanel.cpp` 等文件保留未删，但 UIImpl 不再使用。
- **绘制**：`Refresh` 映射 `weasel::Context/Status → ThemePack Context`（preedit/aux、label/text/comment、highlighted、page、ascii/full_shape），用 `TextMeasurer + ComputePreviewLayout + PreviewCanvas + PreviewRenderer` 画到 WIC 32bpp PBGRA，再 `UpdateLayeredWindow` 到 `WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST` 弹出窗；保留圆角/逐像素 alpha/4 层近似阴影；`WM_MOUSEACTIVATE → MA_NOACTIVATE`。
- **主题**：`THEMEPACK_S1_THEME` 指定主题 JSON（缺省 `C:\ThemePack\themes\aurora-dark.json`）；Aurora dark（横向）与 Lumen light（竖向）都验证。**当前样式来自主题 JSON，不是 `UIStyle` 全映射**；加载失败回退 `Style` 默认值。
- **交互**：键盘仍由 WeaselTSF 处理；鼠标用与 `PreviewRenderer` 相同的 DIP 公式命中：move→hover 回调、down→highlight、up→select 回调、wheel→翻页回调；`SetCapture`。会话日志 `mouse.down index=2`/`mouse.select index=2` 与文本框 `逆號` 对应；前景日志始终 `ThemePack S1 Typing Host`。
- **可复现构建**：`experiments/poc-s1/weasel-ui-01/build-custom-ui.ps1`（同步 InputPreview→WeaselUI、应用 `weasel-ui.patch`、msbuild WeaselTSF Release x64）；输出 `weaselx64.dll` 1,010,688 B，sha256 **`2b0038924f80b27aba5ce42307f90305a766d7f2dfe32848936b64e9a7c01995`**；重跑 hash 相同；日志 `evidence/s1-custom-ui-01/build.log`。
- **尚未做/限制**：只测 1 个 WinForms 宿主、1920×1080、100% DPI；未测 Notepad/浏览器/UWP/管理员宿主、150/200% DPI、多屏；主题只消费 16 色子集 + 单 JSON，未映射完整 22 色/四态图标/状态 tips/inline preedit/圆角结构/真实高斯阴影；未画/测分页按钮与滚轮、候选截断、预览拖动；未做正式 owned/焦点矩阵/无障碍；未测自研 WeaselServer/Deployer + 官方 data；未做性能/长稳；**不是 S1 go，不是 D17 结论**。

### 5.5 宿主矩阵扩展 + 自研 WeaselServer 组合（round 5，2026-12-27）

- **第二宿主（独立 Win32 EDIT 进程）**：新增经典 Win32 host（C++ 源码 [hosts/win32-edit-host/](hosts/win32-edit-host/)；exe 164,352 B，sha256 `d05f4026…`），由控制脚本启动/聚焦/点击 EDIT/SendKeys/截图，EDIT 文本通过 `WM_APP+1` 快照。VM 中 `InprocServer32` → 自研 UI DLL；`modules=C:\ThemePack\build-weaselx64-custom-ui-01.dll`；`nihao`→自研 Aurora 候选窗（`render ok=1 px=463x149 cands=5`）→空格→EDIT 读回 `你好`；前景保持 `ThemePack S1 Win32 Host`。详见 `evidence/s1-host-matrix-win32-01/README.md`。
- **自研 WeaselServer + 官方 data**：官方安装包安装后备份官方 `WeaselServer.exe`（sha256 `eed64f58…`），换成 build-01 的 `WeaselServer.exe`（2,317,824 B，sha256 **`db33fb0da230a9773bcb3e963b5849c8fb15ad31a9453f5d97c193355b3b6554`**）；重启后 server 进程 Path 为该文件；官方 data 68 files 未改；TSF 仍指向自研 UI。WinForms 宿主输入 `nihao`→自研候选窗→空格 `你好`；前景保持宿主。详见 `evidence/s1-server-our-build-01/README.md`。`WeaselDeployer` 自研构建未在此轮组合测试。
- **仍缺**：Notepad/Edge/UWP/管理员宿主、150–200% DPI、多屏、owned/焦点矩阵/无障碍、长稳/性能；22 色/图标/inline preedit/翻页滚轮实测；自研 Deployer；因此 S1 仍不 go / D17 未结论。
- **VM 坑**：任务栏图标数量会变，IME 指示器位置漂移；本轮“拼”在约 `(1712,1051)`（上一轮是 1747），菜单“小狼毫”行约 `(1600,940)`；OneDrive 会挡托盘并抢焦点，先杀 OneDrive/SystemSettings；选择脚本 `select-weasel5.ps1` 使用新坐标。VM 测试后已恢复 clean 并 probe。

### 5.6 DPI 矩阵：150%（144 DPI）与 175%（168 DPI）（round 6，2026-12-27）

- **DPI-aware host**：`win32_edit_host.cpp` 在创建窗口前 `SetProcessDpiAwarenessContext(PER_MONITOR_AWARE_V2)`；控制器截图/点击前同样设置（重编 host sha `699977ed…`；round5 旧非 DPI-aware host `d05f4026…`）。
- **改 VM 缩放**：SetDPI 1.1.0 在本 VM 无效（AppliedDPI 仍 96）；改用 `HKCU\Control Panel\Desktop\PerMonitorSettings\<monitor>\DpiValue` + `shutdown /r`（AutoAdminLogon）。`DpiValue=0`→96；`2`→**144（150%）**；`4`→**168（175%）**；`5`→仍 168；**200% 未达成**。probe 任务确认 `GetDpiForWindow(foreground)=144/168`、`AppliedDPI=144/168`、`Screen=1920x1080`（DPI-aware）。
- **结果**：同一个自研 `weaselx64.dll`（`2b003892…`）/Aurora 主题；150%：`panel.log render ok=1 dpi=144 px=694x223 cands=5 preedit_len=5`；175%：`dpi=168 px=809x260`；对应 100% 的 463×149 → 约 1.5×/1.75× 像素（整像素取整），截图文字/圆角/阴影清晰（非位图拉伸）；`nihao`→候选→空格→EDIT `你好`；前景始终 `ThemePack S1 Win32 Host`；host modules 记录 custom DLL。详见 `evidence/s1-dpi-150-win32-01/README.md`（含 150%/175% 截图、托盘/菜单坐标与脚本）及 `evidence/s1-dpi-175-win32-01/`。
- **仍缺**：200%；WinForms 宿主/Notepad/Edge/UWP/管理员宿主在非 100% DPI；多屏/混合 DPI、跨屏拖动 `WM_DPICHANGED` 实时重排；owned/焦点/无障碍/性能；因此 S1 仍不 go / D17 未结论。VM 已恢复 clean 并 probe。

### 5.7 宿主矩阵补测：打包 Notepad、管理员宿主、恢复后系统输入（round 7，2026-12-27）

- **打包 Notepad**：`Microsoft.WindowsNotepad_11.2605.34.0_x64__8wekyb3d8bbwe`（MSIX 打包 WinUI 桌面应用，不是纯 UWP/AppContainer）；`EnumWindows` 找到 class=`Notepad`、title=`无标题 - Notepad` 窗口（`Get-Process.MainWindowHandle` 不可靠），聚焦文本区输入 `nihao` → 自研 Aurora 候选窗（`render ok=1 dpi=96 px=463x149 cands=5 preedit_len=5`）→ 空格 → Ctrl+A/C 剪贴板 **`你好`**；Notepad 进程 modules 含 `C:\ThemePack\build-weaselx64-custom-ui-01.dll`；前景 `*你好 - Notepad`。详见 `evidence/s1-host-matrix-notepad-01/README.md`。控制脚本 `hosts/notepad/host-notepad-typing.ps1` 需 UTF-8 BOM（PS 5.1 中文字符）。
- **elevated 管理员 host**：计划任务 `/RL HIGHEST /IT` 的控制器日志 `user=THEMEPACKLAB\labadmin admin=True highIntegrity=True`（`whoami /groups` 含 `S-1-16-12288`）；其直接子进程 Win32 host 内自研候选窗、`nihao`→空格→`你好`、前景 host、modules custom UI DLL。见 `evidence/s1-host-matrix-admin-01/README.md`。这是 elevated Win32 host，不是 elevated Notepad/浏览器。
- **clean 恢复后系统输入**：`Restore-VMCheckpoint -Name clean` 后 `rimeInstalled=False`、TSF `InprocServer32` 空、无 custom modules；WinForms 宿主普通 `nihao` 文本输入正常；Shift 切中文后 **Microsoft Pinyin 系统候选条**可见（`ni'hao`，1 你好…），但其首启“启用来自必应的建议”提示抢焦点 → 未完成中文提交；尝试点掉提示后回到英文模式。**未运行官方 uninstaller**，仅 restore clean；因此"卸载/恢复后系统输入可用"只得到部分证据。
- **200% DPI**：`DpiValue=4/5/6/8` 均停在 168 DPI（175%）；本 VM 未找到 200% 路径（详见 `evidence/s1-dpi-150-win32-01/README.md`）。
- 仍缺：纯 UWP/AppContainer、Edge/Start 搜索、elevated Notepad/浏览器；200%/多屏/混合 DPI/WM_DPICHANGED；完整 22 色/图标/inline preedit/翻页滚轮；官方 uninstaller；WeaselDeployer；owned/焦点/无障碍/性能；**S1 仍不 go，D17 未结论**。VM 最终已恢复 clean 并 probe。

### 5.8 官方卸载与系统输入（round 16，2026-12-27）

- 官方 Weasel 0.18.0 安装 → TSF 指向自研 UI → WinForms 宿主确认自研候选窗（`render ok=1 dpi=96 px=463x149 cands=5`）→ 空格 **`你好`**；随后运行官方 **`uninstall.exe /S`**：exit **0**；`C:\Program Files\Rime\weasel-0.18.0` 消失；TSF `InprocServer32` 空；`WeaselServer`/`WeaselDeployer` procs 0；无 Weasel 卸载注册项；`C:\Program Files\Rime` 空父目录残留。
- 卸载后：WinForms `nihao` 纯文本 → `nihao`（modules 空）；Shift 切中文 → 截图见 **Microsoft Pinyin 系统候选条**（`ni'hao`；1 你好…），首启“启用来自必应的建议”提示抢焦点 → 中文提交未完成。`rimeInstalled=True` 仅因空父目录 `C:\Program Files\Rime` 存在（Weasel 程序目录/TSF 已无）。
- 证据 `evidence/s1-uninstall-01/README.md`、`s1-preuninstall-01/`、`s1-after-uninstall-01/`、`s1-after-uninstall-cn-01/`；VM 已 restore clean/probe。**不是 S1 go；D17 未触发。**

### 5.9 浏览器 Edge（成功）与 Windows Search/UWP（失败）（round 18，2026-12-27）

- **Edge（Chromium）**：本轮托盘布局变化（多出图标）；旧 `select-weasel8` 点 1752 命中 Quick Settings（`edge-01` 负例：显示 Microsoft Pinyin，modules 空）；改 `select-weasel9`（拼 1715,1051；菜单小狼毫 1600,940）选中后，Edge 本地 `file:///` textarea 中 `nihao` → **自研 Aurora 候选窗**（`02-candidate-crop.png`），`modules=msedge[7044]:build-weaselx64-custom-ui-01.dll (1036288)`，空格→剪贴板 **`你好`**，前景保持 Edge；`panel.log` 缺失（Edge 未继承 UI 日志 env；截图/模块/剪贴板为证）。证据 `evidence/s1-host-matrix-edge-02/README.md`、`s1-host-matrix-edge-01/README.md`（负例）。
- **Windows Search / 开始（UWP）**：Win 键→`Windows.UI.Core.CoreWindow | 搜索`，`nihao` → **Microsoft Pinyin 系统候选条**（`ni'hao`）+ 首启 Bing 提示，不是自研 UI；枚举 SearchHost/StartMenuExperienceHost/TextInputHost 均无 weasel/rime/custom-ui modules；`panel.log` 缺失。**结论：Windows Search UWP 未加载 Weasel 自研 TSF 候选 UI；不能算 UWP 宿主成功**；打包宿主以 MSIX Notepad 为证据；纯 UWP/AppContainer 仍未支持（原因未深究）。证据 `evidence/s1-host-matrix-startsearch-01/README.md`。
- 限制：Edge 仅本地 file 单页 textarea、空格选择、未测地址栏/复杂网页/多标签/150-175% DPI；Start 搜索仅一次；**S1 仍不 go；D17 未触发**。

### 5.10 管理员打包版 Notepad（elevated，round 23，2026-12-27）

- `TP-S1-R23-NotepadAdmin`（RL HIGHEST）运行 `host-notepad-typing-admin.ps1`：控制器 `admin=True highIntegrity=True`；`Start-Process notepad.exe -Verb RunAs` → 两个 Notepad 进程（WindowsApps `Microsoft.WindowsNotepad 11.2605.34.0`）token 探针均 **`elevated`**；选 pid 10220。
- `nihao` → `modules=Notepad[10220]:build-weaselx64-custom-ui-01.dll (1036288)`，panel.log `render ok=1 dpi=96 px=463x149 cands=5`，截图见自研 Aurora 候选；空格→剪贴板 **`你好`**、前景 `*你好 - Notepad`。
- 证据 `evidence/s1-host-matrix-notepad-admin-01/README.md`；VM restore clean + probe。限制：单次、100% DPI、无翻页/点击；未测 UAC 提示交互、elevated Edge/UWP；**S1 仍不 go；D17 未触发**。

## 6. 边界与诚实声明

- 当前是 **S1 第一切片 + 原始 Weasel x64 构建 + VM 真实输入基线 + 首个 in-host 自研候选 UI 接缝 + 第二宿主 + 自研 WeaselServer 组合 + 150/175% DPI 宿主内验证 + 打包 Notepad / elevated host / clean 恢复输入采样 + 官方 uninstall.exe 卸载后系统输入采样**：完成了“自研候选窗渲染器 + 只读预览 harness”“原始 WeaselTSF/Server/Deployer 构建”“官方/原始构建在 VM 真实输入”“自研 ThemePackPanel 在宿主内绘制候选窗、键盘空格提交、鼠标点击提交、Aurora/Lumen 主题切换、hover”；**没有**完成完整 22 色/图标/inline preedit、翻页交互、纯 UWP/AppContainer/Edge/elevated Notepad、200% DPI/多屏、owned/焦点矩阵、官方 uninstaller、自研 WeaselDeployer 组合；**不是 S1 go，不是 D17/G1 结论**。
- 构建在主机 BuildTools 上进行、运行在隔离 VM；没有修改主机真实壁纸/输入法/注册表/系统配置，没有修改 `小狼毫皮肤/`；VM 已恢复 clean。
- VM 真实输入/候选窗/点击已测（官方 server/data + 自研 UI DLL）；没有性能/安全/许可结论；`preview-*` PNG 是同一渲染核心的离屏输出，`s1-custom-ui-*` 是真实屏幕截图。
- 证据/脚本/输入均在本目录；构建产物 `artifacts/s1-preview/` 被 `.gitignore` 忽略，可用 `scripts\build-s1-preview.ps1` 重现（MSVC 14.44；exe SHA256 见 `summary.json`）。

## 7. 文件索引

| 路径 | 内容 |
| --- | --- |
| `src/ThemePack.InputPreview/Models/` | 一模型一文件：`Color/Candidate/Style/Context/ThemeDoc/ItemLayout/PreviewLayout/FontDips`（字段全注释） |
| `src/ThemePack.InputPreview/Json/`、`Utilities/`、`Io/`、`Cli/` | JSON 解析/访问、纯工具（颜色/编码/转义/hex/页码）、加载器/报告、CLI 参数与 `PreviewApplication` |
| `src/ThemePack.InputPreview/Rendering/` | `TextMeasurer`/`LayoutEngine`/`PreviewCanvas`/`PreviewRenderer`/`PngEncoder` + `Rendering/Utilities/`；`main.cpp` 薄入口 |
| `scripts/build-s1-preview.ps1` | MSVC 构建（/MT，x64） |
| `scripts/run-s1-matrix.ps1` | 2 theme × 2 context × 3 DPI 矩阵、自动检查、summary |
| `inputs/` | 2 个 Weasel 风格主题 fixture + 2 个固定 Context |
| `evidence/preview-local-01/` | 主机渲染证据（12 PNG + reports + summary + contact sheets） |
| `evidence/preview-vm-01/` | VM 渲染证据（同上 + vm-context/restore/probe） |
| `evidence/build-01/` | **原始 Weasel x64 Release 构建证据**：weaselx64.dll / WeaselServer.exe / WeaselDeployer.exe、哈希、build logs/scripts、pin/toolchain manifest |
| `evidence/s1-raw-input-01/` | **VM 真实输入基线**：官方 Weasel 0.18.0 + 我们的 build-01 TSF 被加载；候选窗/空格提交 `你好`；截图日志、TSF 路径/哈希、恢复记录；**上游 UI，不是自研接缝** |
| `evidence/s1-custom-ui-01/README.md` | **自研候选 UI 首个 in-host 接缝**：`ThemePackPanel` + InputPreview 渲染器；Aurora 深色空格 `你好`、点击 `逆號`、Lumen 浅色竖向 hover；build/恢复/限制/复跑 | 
| `evidence/s1-custom-ui-02/`、`evidence/s1-custom-ui-03/` | 点击选择（`mouse.select index=2` → `逆號`）与 Lumen 浅色竖向主题切换截图/日志 |
| `evidence/s1-host-matrix-win32-01/` | **第二宿主**：经典 Win32 EDIT 独立进程；自研 Aurora 候选窗/空格 `你好`；exe hash/日志/恢复探针 |
| `evidence/s1-dpi-150-win32-01/`、`s1-dpi-175-win32-01/` | **DPI 矩阵**：150%=144 DPI、175%=168 DPI 宿主内渲染/提交；README、截图、面板日志、DPI probe、恢复探针 |
| `evidence/s1-host-matrix-notepad-01/` | **打包版 Notepad** 内自研候选窗/空格 `你好`；打包信息、窗口枚举、modules、日志、截图 |
| `evidence/s1-host-matrix-admin-01/` | **elevated 管理员 Win32 host**：admin/highIntegrity 日志、候选窗/`你好`、恢复探针 |
| `evidence/s1-restore-system-input-01..03/` | **clean 恢复后系统输入采样**：普通文本正常、Microsoft Pinyin 系统候选条；未跑 uninstaller |
| `evidence/s1-server-our-build-01/` | **自研 WeaselServer 构建 + 官方 data + 自研 UI**：server hash `db33fb0d…`、`nihao`→候选→`你好`、状态核对 |
| `hosts/win32-edit-host/` | Win32 EDIT host 源码、`build-host.ps1`、`host-win32-typing.ps1` 控制器 |
| `weasel-ui-01/` | `ThemePackPanel.{h,cpp}`、`weasel-ui.patch`、`build-custom-ui.ps1`（可复现构建） |
| `vm/` | stage / guest run / collect 脚本、日志、踩坑 |
| `preview-contact-sheet.png` / `preview-dpi-scaling.png` | 视觉汇总 |
| `research/upstream/weasel`（仓库外 research） | 只读研究快照（含 `WeaselUI`/`WeaselIPCData` 源码；不是构建输入） |

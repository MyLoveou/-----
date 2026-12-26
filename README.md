# 桌面主题包 · 灵感项目

> **状态：详细设计 v0.3（2026-12-26）· 技术路线与技术栈已确认；待 M0 PoC 验证；仍未进入实现。**
> 详细设计入口：**[设计/00-设计基线与索引.md](设计/00-设计基线与索引.md)**。路线/栈决策：**[设计/11-技术路线与技术栈提案.md](设计/11-技术路线与技术栈提案.md)**（已确认）。
>
> 阶段提醒：当前只做需求/架构/技术方案/调研/落地设计，**不写业务代码、不装依赖、不启动样机、不改系统/在研小狼毫**。文中构建、性能、可行性结论都是待验证项，不是实测。

## 这个灵感是什么

把 Windows 桌面当作一个整体来换主题：**桌面动态壁纸、动态效果、桌面小组件、桌宠、输入法外观**是同一个主题下的五个表面，不是互不相干的几个软件。目标：

- **一键部署**：一次应用，整套生效；失败能回滚。
- **可更换**：整套换、按表面换、能换回上一个主题 / 安装前。
- **可配置**：常用项在设置里改；改完还在；主题更新不覆盖用户改的值。
- **可扩展、可集成**：主题描述要什么能力，引擎按能力选 provider；新后端不改主题，新主题不改核心。

## 已确认的范围（2026-12-26）

- **Windows-first**（Windows 11 x64 26H2；VM 基线 build 26300.9457，单主屏/单用户首版）。**跨平台（macOS/Linux）后续再考虑**（其他平台当前不成熟）；当前不启动跨平台实现或 PoC，只保留低成本 adapter/target 边界。分析见 [10](设计/10-桌面壁纸范围与跨平台打包分析.md)。
- **动态壁纸只做桌面壁纸**：不做文件管理器、开始菜单、任务栏、窗口边框的动态背景；Windows 桌面仍由 Explorer 桌面窗口树（WorkerW/Progman/raised desktop）承载，这是桌面壁纸底层，不是 Explorer 换肤/注入。
- **壳层不做**，不注入 Explorer；**Electron 排除**。
- **路线 = 自研产品层 + 有限复用**（用户确认 [11](设计/11-技术路线与技术栈提案.md)）：
  - 自研：Supervisor、编译器/CLI、Theme Source/ThemePack、作者工具链、Theme Manager、`wallpaper.native` 薄宿主、`widgets.native`、`pet.native`、自研候选窗 UI/主题渲染。
  - 复用：输入法的 **WeaselTSF/CandidateList/IPC/WeaselServer 外壳**（替换 WeaselUI 为自研候选 UI/主题）、**librime** 引擎、**mpv** 媒体、必要的 Windows API/Win32。
  - 不默认 fork Lively/Rainmeter/VPet 整包；它们只作历史调研参考/对照，不是 v1 依赖。
- **v1 四个真实 provider**：`wallpaper.native`、`widgets.native`、`pet.native`、`input.weasel`；`effects` 随所属表面（无独立 worker/provider）；`shell` 不在 v1。**动态壁纸只做桌面**。
- **技术栈**：.NET 10/C# + WPF；输入法 C++/Win32/COM/ATL/WTL/Direct2D + librime；mpv；TypeScript + React + Vite 浏览器 Studio + ASP.NET Core Authoring Service；Named Pipes + JSON Lines；JSON + JSON Schema；Windows WiX MSI + 便携构建。
- **内核与创作者工具不强制同栈**：内核/运行时用 .NET 10/WPF + C++/TSF + mpv；作者用浏览器 Studio（TypeScript+React+Vite）或 CLI 写 Theme Source JSON，不需要 C#/.NET/WPF。Authoring Service 暂用 .NET 只是复用编译器/校验；未来可换前端/编辑器/服务实现，保持 Theme Source/ThemePack/CLI/管理 API 契约与唯一编译真源即可。
- 用户明确：工期/人力/资源、安全/许可、当前未测性能**不作为现阶段门槛**；性能在实现阶段持续测量。需求/领域/架构/逐表面/作者工具文档已按栈完成 v0.3 回写，后续随 PoC 校正。

## 当前设计文档

| 文档 | 内容 |
| --- | --- |
| **[00 设计基线与索引](设计/00-设计基线与索引.md)** | 总入口：前提、范围、术语、已确认栈、基线架构、不可变原则、路线摘要、文档索引 |
| [01 需求分析与用例](设计/01-需求分析与用例.md) | 85 条功能需求、15 条 NFR、16 个用例、MVP/v1 验收；v0.3 对齐自研路线 |
| [02 领域模型与数据契约](设计/02-领域模型与数据契约.md) | 实体、Theme Source/ThemePack/Plan、Profile/Active/Previous/Baseline、状态机、IPC、错误码；v1 provider 仅四个 |
| [03 系统架构与进程协议](设计/03-系统架构与进程协议.md) | Supervisor + 每表面 worker、ApplyTransaction/LiveMutation、effect-first、预览、layout-edit、协议 |
| [04 各表面技术方案](设计/04-各表面技术方案.md) | 自研薄壁纸宿主 + mpv、WPF 组件/桌宠、C++ TSF 外壳 + 自研候选 UI；effects/shell；PoC 验收 |
| [05 创作者工具链与预览](设计/05-创作者工具链与预览.md) | Theme Source、编译器、Studio、PreviewSession、真实预览、诊断、ThemePack 打包 |
| [06 落地方案与验证计划](设计/06-落地方案与验证计划.md) | M0–M5、仓库/构建、VM/测试矩阵、验证门、范围门、风险、交付物 |
| [07 评审修订记录](设计/07-评审修订记录.md) | 两轮评审 + v0.3 技术栈确认后的回写与未决项 |
| [08 最优性与替代方案](设计/08-最优性与替代方案.md) | 决策前的最优性/替代方案分析（历史）；已由 11 的路线确认收敛 |
| [09 自研为主路线评估与调研清单](设计/09-自研为主路线评估与调研清单.md) | 自研/复用边界与调研清单（历史+输入）；路线以 11 为准 |
| [10 桌面壁纸范围与跨平台打包分析](设计/10-桌面壁纸范围与跨平台打包分析.md) | 只做桌面壁纸；Windows-first；跨平台/多目标打包为后续分析 |
| [11 技术路线与技术栈提案](设计/11-技术路线与技术栈提案.md) | **已确认**的路线/栈：自研产品层 + 有限复用、.NET 10/WPF、C++/TSF、librime、mpv、TypeScript Studio |
| [12 产品需求分析](设计/12-产品需求分析.md) | 产品级需求分析：问题/目标、5 个 persona、JTBD、8 段旅程、14 个 Epic、需求取舍、成功标准、Q1–Q10 |
| [13 用例总览与索引](设计/13-详细用例规格.md) | **v2.0**：16 篇逐用例详细设计（`设计/用例/UC-01..UC-16-*.md`）的入口、不变式、验收追溯、待数据模型/内核统一的问题（U1–U19） |
| [用例详细设计（16 篇）](设计/用例/00-用例详细设计模板与规范.md) | 每用例一文档：模板见 `用例/00`；UC-01..UC-16 各自的前置/主成功/详细行为/异常/后置/数据副作用/GWT/待确认 |
| [14 数据模型详细设计](设计/14-数据模型详细设计.md) | **数据模型入口 v1.0**：ER/所有权、约定、U1–U19 裁决、不变量、存储/版本、schema 摘要、UC 追溯、待内核问题 |
| [数据模型/README](设计/数据模型/README.md) | 字段级三章（主题源/编译产物；用户状态/偏好/包库；事务/预览/运行态）+ 运行态 JSON Schema（67 `$defs`）+ 16 valid/5 invalid 夹具 + 验证结果 |
| [themepack/README](themepack/README.md) | **实现仓库（M0 S0 + hardening + S1 预览切片）**：.NET 10 本地工具链、FakeWorker/Supervisor、Job/恢复/自动重启、**自研候选窗 D2D/DWrite 渲染器 + 只读预览 harness（12 渲染/12 检查，主机+VM）**；26 xUnit、S0Harness 38 checks；**不是 G1** |
| [设计/调研/00 调研指南](设计/调研/00-调研范围与阅读指南.md) | 底层原理调研入口（TSF、壁纸、透明窗口/命中、性能度量）与结论 |
| [vm/README.md](vm/README.md) | 隔离测试 VM 配置（Hyper-V ThemePack-Win11-26H2、clean 检查点、使用限制） |
| [决策记录.md](决策记录.md) | 用户拍板与阶段纠正的短记录 |

### 底层原理调研（已用于 v0.3）

- [01 TSF 输入法底层原理与自研边界](设计/调研/01-TSF输入法底层原理与自研边界.md)
- [02 桌面壁纸层原理与薄宿主方案](设计/调研/02-桌面壁纸层原理与薄宿主方案.md)
- [03 透明窗口与命中测试原理](设计/调研/03-透明窗口与命中测试原理.md)
- [04 运行时性能与度量原理](设计/调研/04-运行时性能与度量原理.md)
- [05 调研归纳与自研复用建议](设计/调研/05-调研归纳与自研复用建议.md)

**关键结论**：TSF 纯外部进程不可行——v1 复用 WeaselTSF 外壳 + 自研候选 UI/主题 + librime；动态壁纸没有公开 API，目标 build 26300.9457 的 WorkerW/raised + 真实 mpv/D3D 表面必须在 M0 验证，静态 `IDesktopWallpaper` 兜底；pet/widget v1 用 WPF 分层小窗，DComp 仅作数据不达标后的局部渲染层备选；性能按 PSS/Private Commit/子进程聚合口径，在实现阶段持续测，当前无数字。

## 当前状态与下一步

- **已完成**：v0.2 两轮设计评审与回改；替代方案/自研路线分析；底层原理调研（4 份专题 + 归纳，均附证据标记/源码行号/官方 URL）；用户确认 Windows-first、动态壁纸只做桌面、技术路线/栈；**00–06 已按已确认路线完成 v0.3 回写**；07 记录回写；08/09 标为历史分析；10/11 状态更新；**详细需求分析与用例：12（产品分析）+ 13（用例总览/索引）+ `设计/用例/` 下 UC-01..UC-16 共 16 篇独立详细设计**；**数据模型：14 + `设计/数据模型/` 三章 + 运行态 JSON Schema/16 valid + 5 invalid 夹具（16/16、5/5、48/48 探针通过）**；01/02/03 已做相关收口；**实现阶段**：本地 .NET 10.0.405、`themepack/`、M0 S0 原型；Job Object、非终态事务/op 启动恢复、重启自动拉起 workers、worker 自动重启与 SafeMode；**主机 `local-07` 与隔离 Hyper-V VM `vm-03`（build 26300.9457）均 26/26 xUnit、38/38 S0Harness checks**；VM 已恢复 `clean` 并 probe 核对；**S1 第一切片**：自研候选窗渲染器（C++17/Direct2D/DirectWrite/WIC）与只读 `WeaselThemePreview` harness，2 主题×2 context×3 DPI = **12/12 renders、12/12 checks**，主机 `preview-local-01` 与 VM `preview-vm-01`（26300.9457）均通过，exe hash 一致；**S1 原始 Weasel x64 构建**：`weaselx64.dll`/`WeaselServer.exe`/`WeaselDeployer.exe` 从 pin 构建成功（Boost 1.88、prebuilt librime 1.19.0、MSVC 14.44、ATL+MFC）；**S1 VM 真实输入基线**：官方 Weasel 0.18.0 与我们的 build-01 TSF 均被加载，选中小狼毫 → `nihao` → 宿主进程内候选窗 → 空格提交 `你好`（候选窗仍是上游 WeaselUI）；证据 [build-01](themepack/experiments/poc-s1/evidence/build-01/README.md)、[s1-raw-input-01](themepack/experiments/poc-s1/evidence/s1-raw-input-01/README.md)。VM 预览/输入后均已恢复 clean。见 [S0](themepack/experiments/poc-s0/README.md)、[S1](themepack/experiments/poc-s1/README.md)。
- **代码质量（2026-12-27）**：已按用户要求完成 ①一模型一文件 ②字段/方法注释 ③工具封装 ④函数 ≤50 行 ⑤目录分层；并追加 **所有常量统一进各项目 `Constants/` 目录**（Core/Supervisor/FakeWorker/InputPreview/Harness）。规则 [themepack/docs/CODE_STYLE.md](themepack/docs/CODE_STYLE.md)；重构验证 [refactor-20261227](themepack/experiments/refactor-20261227/README.md)、[refactor-constants-20261227](themepack/experiments/refactor-constants-20261227/README.md)。门禁：`check-quality.py` 0 违规（203 C# + 65 C++；0 超长/0 缺注释/0 多类型/`constants outside Constants/: 0`）、build 0 warnings、xUnit 26/26、S0Harness 38/38、S1 preview 12/12 且 PNG 逐字节一致。git 已初始化（main）。
- **S1 自研候选 UI 首个 in-host 接缝（2026-12-27）**：`ThemePackPanel` 替换 `WeaselUI/UIImpl` 的 `WeaselPanel`（保留 `weasel::UI` facade/TSF/IPC/server），以 `ThemePack.InputPreview` 的 TextMeasurer/LayoutEngine/PreviewCanvas/PreviewRenderer 在宿主进程内绘制候选窗。VM 中自研 `weaselx64.dll`（sha256 `2b003892…`）被加载：Aurora 深色圆角候选窗、空格提交 `你好`、点击第 3 候选 `逆號`（`mouse.select index=2`）、Lumen 浅色竖向主题 + hover；前景保持宿主；VM 已恢复 clean。只是首个接缝：仅 1 个 WinForms 宿主/1920×1080/100% DPI，16 色子集，无图标/inline preedit/翻页实测/多宿主/DPI 矩阵；不是 S1 go/D17 结论。见 [s1-custom-ui-01](themepack/experiments/poc-s1/evidence/s1-custom-ui-01/README.md)、[weasel-ui-01](themepack/experiments/poc-s1/weasel-ui-01/)。
- **S1 第二宿主 + 自研 WeaselServer 组合（2026-12-27 round 5）**：新增独立经典 Win32 EDIT host（非 WinForms）；自研 Aurora 候选窗在 host 内显示，`nihao`→候选→空格 `你好`（EDIT 读回），前景保持 host。另将 build-01 `WeaselServer.exe`（sha `db33fb0d…`）替换官方 server（备份 `eed64f58…`），官方 data 未改，自研 UI + 自研 server + 官方 data 下同样 `你好`。仍未测 Notepad/Edge/UWP/管理员宿主、150–200% DPI、多屏、自研 Deployer；不是 S1 go/D17。证据 [host-matrix-win32-01](themepack/experiments/poc-s1/evidence/s1-host-matrix-win32-01/README.md)、[server-our-build-01](themepack/experiments/poc-s1/evidence/s1-server-our-build-01/README.md)。
- **S1 DPI 矩阵（2026-12-27 round 6）**：DPI-aware Win32 host（per-monitor-v2，重编 sha `699977ed…`）；VM 通过 `PerMonitorSettings DpiValue=2/4` + 重启得到 **150%=144 DPI** 与 **175%=168 DPI**（`GetDpiForWindow(foreground)=144/168`；200% 未达成：`DpiValue=4/5` 后停在 168；SetDPI 工具在本 VM 无效）。同一个自研 UI DLL：面板日志 `dpi=144 px=694x223`、`dpi=168 px=809x260`（100% 为 463x149），文字/圆角/阴影清晰；`nihao`→候选→空格→EDIT `你好`，前景保持 host。仍未测 200%/多屏/混合 DPI/WinForms 非100%/Notepad/Edge/UWP/管理员宿主；不是 S1 go/D17。证据 [s1-dpi-150](themepack/experiments/poc-s1/evidence/s1-dpi-150-win32-01/README.md)、[s1-dpi-175](themepack/experiments/poc-s1/evidence/s1-dpi-175-win32-01/)。
- **S1 宿主矩阵/恢复补测（2026-12-27 round 7）**：**打包版 Notepad**（Microsoft.WindowsNotepad 11.2605.34.0，MSIX WinUI 桌面应用，非纯 UWP）内 `nihao`→自研 Aurora 候选窗→空格→剪贴板 `你好`，Notepad modules 含 custom UI DLL；**elevated 管理员 Win32 host**（`admin=True highIntegrity=True`）同样 `你好`；clean 恢复后（无 Weasel）普通 `nihao` 输入正常、Microsoft Pinyin 系统候选条可见（首启 Bing 提示抢焦点，中文提交未完成；未跑 uninstaller）；200% DPI 仍不可达（DpiValue 4/5/6/8 均 168，本 VM 上限 175%）。仍未测纯 UWP/AppContainer、Edge/Start 搜索、elevated Notepad、官方卸载器、完整 22 色/图标/翻页、多屏、自研 Deployer；不是 S1 go/D17。证据 [notepad](themepack/experiments/poc-s1/evidence/s1-host-matrix-notepad-01/README.md)、[admin](themepack/experiments/poc-s1/evidence/s1-host-matrix-admin-01/README.md)、[restore](themepack/experiments/poc-s1/evidence/s1-restore-system-input-01/README.md)。
- **S2 首轮探针（2026-12-27 round 8）**：目标 VM 26300.9457 为 **raised desktop**（Progman `WS_EX_NOREDIRECTIONBITMAP`；DefView 是其 layered 子窗；无 Progman WorkerW 子窗）。真实 mpv `v0.42.0-269` + testsrc2 视频：`0x052C` 超时/树不变；mpv 以 layered 或 plain WS_CHILD 挂 Progman 且在 DefView 之下时**结构/矩形正确但无视频像素**（默认壁纸）；挂 DefView 的 FolderView 之下也黑；顶层则视频盖图标（不可接受）；naive E（DefView→mpv）视频黑。**A/A′ 首轮不成立；DComp 宿主/H2/静态 IDesktopWallpaper 兜底未做；不据此断言 9457 动态绝无可能，进入 D04 范围门评估**。证据 [poc-s2/README.md](themepack/experiments/poc-s2/README.md)。S2 未 go。
- **S2 关键发现：mpv `--wid=0`（H3）在 26300.9457 成立（2026-12-27 round 9）**：clean VM 中真实 mpv `v0.42.0-269` 自带 desktop mode 自己创建 `Progman→WorkerW→mpv` 子窗：**test-pattern 视频在桌面图标之下可见**（回收站/Edge 图标可见、任务栏正常）；双击回收站 → 资源管理器正常打开（`CabinetWClass | 回收站`），视频继续在壁纸层；mpv 不抢焦点/无任务栏按钮；停止后桌面恢复、无顶层 mpv 残留。对照：`--wid=Progman`（WorkerW 存在后）也可；`--wid=DefView` 图标消失拒绝；首轮宿主手写 SetParent（无 WorkerW）无像素。**H3 偏离设计 H1/H2，需 ADR/评审**；薄 Host、静态 IDesktopWallpaper 兜底、Explorer 重启/锁屏/暂停恢复/长稳未做；S2 未 go、D04 暂不触发。证据 [s2-wid-01](themepack/experiments/poc-s2/evidence/s2-wid-01/README.md)、[s2-wid-02](themepack/experiments/poc-s2/evidence/s2-wid-02/README.md)。
- **S2 薄 Host PoC + 静态兜底（2026-12-27 round 10）**：`experiments/poc-s2/host/ThemePack.S2Host/`（.NET 10 自包含 WinExe）以 `--wid=0` 启动真实 mpv，经私有 named-pipe IPC 控制。`s2-host-01`：`playing→paused→resumed→stopped`，pause 后 time-pos delta 0.000 / 恢复 4.067；截图像素差分 playing 6.665、paused 0.000、resumed 4.414；前景 Shell_TrayWnd、无 mpv 顶层/任务栏；quit 后 mpv 正常退出。`s2-static-07`：registry baseline + `SystemParametersInfo` set test-pattern（diff 116.7）/restore Spotlight（diff 3.845）；**IDesktopWallpaper 在 Spotlight 下 Get 空串、Set 返回 S_OK 但黑屏 → 未成立**，静态走 SPI 需 ADR/后续。未接 Supervisor/Job/Baseline；未测 Explorer 重启/锁屏/全屏/多屏/长跑；H3 需 ADR；**S2 未 go**。证据 [host-01](themepack/experiments/poc-s2/evidence/s2-host-01/README.md)、[static-07](themepack/experiments/poc-s2/evidence/s2-static-07/README.md)。
- **S2 Explorer 重启恢复（2026-12-27 round 11）**：`s2-explorer-01` 探针：杀 Explorer → 旧 mpv 自动退出、新 Explorer/新 Progman；重新 `--wid=0` 可再次视频在图标下。`s2-recover-01`：Host `--watch` 检测旧 mpv 退出并重拉（launch=2 pid 9156），`recovering→recovered`；约 2–3s 恢复窗口（after-restart 默认壁纸），恢复后视频在图标下、停止恢复；host exit 0、`mpv procs after=0`；差分 before↔recovered 3.87 / after-restart↔recovered 117.185 / recovered↔later 6.064。最新 host 73,561,851 B sha256 `dfb35b9f…`。未做挂住/退避/预挂载、锁屏/全屏/Win+D/多屏/长跑；S2 未 go。证据 [explorer-01](themepack/experiments/poc-s2/evidence/s2-explorer-01/README.md)、[recover-01](themepack/experiments/poc-s2/evidence/s2-recover-01/README.md)。
- **S2 Win+D / 顶层全屏窗口（2026-12-27 round 19）**：Host+mpv 播放中 Win+D → fg=Progman、mpv=1、视频仍在图标下；再 Win+D 恢复。顶层全屏（WinForms 模拟）覆盖时 mpv 仍存活、CPU 32.375→40.156（2s）→ 未实现全屏暂停策略；关闭后视频恢复；host exit 0、mpv 0；VM restore clean。未测真实全屏游戏/锁屏/睡眠/多屏；S2 未 go。证据 [s2-desktop-01](themepack/experiments/poc-s2/evidence/s2-desktop-01/README.md)。
- **S2 Host 全屏暂停/恢复（2026-12-27 round 20）**：Host build `77b8785b…` 检测前景全屏（非 shell 类窗口覆盖显示器）→ IPC pause true、状态 fullscreen-paused；离开恢复。实测 playing CPU delta 6.75/2s → 全屏 **delta 0**（15.265625→15.265625）→ 关闭后 playing、视频恢复、CPU delta 7.938；host log fullscreen.pause/resume；host exit 0、mpv 0。WinForms 模拟全屏（非真实独占游戏）；排除 CoreWindow（UWP）；未测多屏/锁屏/睡眠/Win+Tab；CPU 粗测非性能结论；S2 未 go。证据 [s2-fullscreen-01](themepack/experiments/poc-s2/evidence/s2-fullscreen-01/README.md)。
- **S3 首轮 PoC（2026-12-27 round 12）**：`experiments/poc-s3/`（.NET 10 WPF，PerMonitorV2，自包含 exe sha256 `97d59162…`）。WPF 小窗普通态 `WS_EX_TRANSPARENT` 点击穿透到 Target（targetClicks 0→1，前景保持 Target）；Manager 覆盖层分窗（穿透参考层 + 独立手柄）；拖拽预览只改内存（profile rev/epoch 不变）；`commit` → rev 1→2/epoch 1→2/offset -228,0；`cancel` 恢复；`clamp` 不落屏外；提交后穿透恢复（1→2）。**100% 与 150%（144 DPI）通过**，同 offset -228,0、48px 边距、rect 1.5×；150% 文案截断、200% VM 不可达。未做 pet per-pixel alpha、toolwindow/DPICHANGED 对照、多屏/Win+D/开始菜单/任务栏、真实 Supervisor/Job/Baseline；S3 未 go。证据 [S3 README](themepack/experiments/poc-s3/README.md)。
- **S3 pet per-pixel alpha（2026-12-27 round 13）**：`s3-poc-04`（pet 版 exe sha256 `4b9f8611…`）：透明 WPF Pet 椭圆（无 `WS_EX_TRANSPARENT`）——不透明中心点击 petClicks 0→1/target 不变；矩形内透明角点击 pet 不变/target 0→1（alpha=0 穿透）；随后 widget 点击 target 1→2；begin→drag（仅内存 preview）→commit（rev 1→2/epoch 1→2/offset -228,0）→提交后 target 2→3；cancel/clamp 通过。OneDrive 自启弹窗需在 VM 关闭自启（`s3-poc-03` 失败已删）。pet 150% 未重跑；hidden owner/DPICHANGED、多屏、Win+D/开始菜单/任务栏、真实 Supervisor/Job/Baseline 未做；S3 未 go。证据 [s3-poc-04](themepack/experiments/poc-s3/evidence/s3-poc-04/README.md)。
- **S3 pet + layout-edit @ 150% DPI（2026-12-27 round 25）**：VM DpiValue=2→reboot→AppliedDPI 144；补齐全部 6 个运行依赖后 `controller-s3-pet150.ps1` 通过：widget rectPx 1452,750,1872,960（1.5×）；pet rect 210,210,510,510，opaque (360,360)→petClicks 1/target 0，transparent (225,225)→petClicks 1/target 1；click-through target 1→2；preview rev/epoch/offset 不变；commit rev2/epoch2/offset -228,0；post-commit click target 2→3；cancel 恢复；clamp within workArea 0,0,1920,1008；quit exit 0。仍缺 owner/DPICHANGED、运行期 DPI/多屏/真实 Supervisor；S3 未 go。证据 [s3-poc-pet-150-01](themepack/experiments/poc-s3/evidence/s3-poc-pet-150-01/README.md)。VM restore clean。
- **S4 初始 baseline（非门）**：`experiments/poc-s4/` 新 harness（自包含 exe sha256 `c3e2b88e…`）按 ShareCount 估 PSS、private WS/commit、handles/threads、child PIDs、Job 累计 CPU。空 VM idle（39 进程）PSS ≈480.6 MiB（3 次噪声 ±0.45 MiB）、commit 567.9 MiB；echo stand-in 1/2/4 PSS 4.92/9.88/19.78 MiB、Job CPU 15.6/46.9/125 ms、IPC 50/100/200 全成功；真实 S2 host+mpv 组 PSS ≈108.7 MiB、privateWS 95.3 MiB、commit 122.4 MiB、Job CPU 75.25 s（VM 软件解码，不作性能结论）；Supervisor idle PSS ≈13.7 MiB、commit 12.5 MiB、Job CPU 234 ms。未测真实 FakeWorker/TSF 候选 UI 成本/物理机/shared commit；无阈值、非门。证据 [S4 README](themepack/experiments/poc-s4/README.md)。
- **M1 首切片：themec v0 + 契约 + golden（2026-12-27 round 14）**：`themepack/themec/`（.NET 10 CLI：init/validate/compile/export/verify/catalog）+ `contracts/schema/{source,pack,capabilities,state}` + `contracts/fixtures/golden-*` + `samples/aurora-mini`。**25 PASS / 0 FAIL**：init=sample 14 文件；两次 compile 13 文件全字节一致（generation `sha256:27f3ecd5…`）；两次 export zip sha 相同（`c77174d6…`）；verify pack/zip OK；token 未解析/循环、未知/不可用 capability、篡改 artifact、额外 exe、generation 不一致等负例正确 exit 1；JSON Schema 合约 `CONTRACTS_OK`。未做真实 FakeWorker/Supervisor E2E、ApplyTransaction/LiveMutation/ops/Baseline 串联、ipc/ops/tx schema、真实 Weasel 生成器；**M1 未完成、G1 未评审**。证据 [poc-m1](themepack/experiments/poc-m1/README.md)、[themec](themepack/themec/README.md)、[contracts](themepack/contracts/README.md)。
- **M1 契约扩展（2026-12-27 round 15）**：新增 `contracts/schema/ipc/envelope-1.json`（WireEnvelope）与 `state/{previous,baseline,tx-pre,tx-journal,op-pre,op-journal}-1.json`；`fixtures/s0-state/` 复制 S0 真实持久化样本（active/previous/baseline/tx.pre/tx.journal/op.pre/op.journal），`fixtures/ipc/` hello/welcome/firstFrame 示意；`validate-contracts.py` 共 **30 项 CONTRACTS_OK**；`run-m1.ps1` 仍 **25 PASS / 0 FAIL**。未做：ipc 载荷级 schema、真实 FakeWorker/Supervisor E2E、themec→ApplyTransaction/LiveMutation/Baseline 串联、真实 Weasel 生成器；M1 未完成，G1 未评审。
- **M1 worker 载荷级 schema（2026-12-27 round 22）**：`contracts/schema/ipc/payloads-1.json` 覆盖 11 个 worker 消息载荷（hello/welcome/prepare/commit/applyDelta/rollback/pause/stop/firstFrame/health/state）+ 11 个示例；`validate-contracts.py` **41 项 CONTRACTS_OK**；`run-m1.ps1` 仍 25 PASS/0 FAIL。仍缺控制通道 ControlRequest/Response 与 describe/resume 载荷、真实 FakeWorker/Supervisor E2E、事务串联、真实 Weasel 生成器。M1 未完成，G1 未通过。
- **M1 控制通道 schema（2026-12-27 round 24）**：`contracts/schema/ipc/control-1.json`（auth/request 9 methods/response/params 等 9 个 `$defs`）+ 18 个示例；`validate-contracts.py` **59 项 CONTRACTS_OK**；`run-m1.ps1` 仍 25 PASS/0 FAIL。仍缺 result 载荷逐字段 schema、describe/resume 载荷、真实 FakeWorker/Supervisor E2E、事务串联、真实 Weasel 生成器。M1 未完成，G1 未通过。
- **M1 控制 result 载荷（2026-12-27 round 27）**：`control-1.json` 增补 9 个 result `$defs`（status/debug.ping/apply/rollback/disable/restore-baseline/uninstall/profile.apply/app.exit）+ 9 示例；合约 **68 项 CONTRACTS_OK**；`run-m1.ps1` 仍 25 PASS/0 FAIL。result 核心字段宽松（嵌套 active/profile/baseline 未强制）；仍缺真实 FakeWorker/Supervisor E2E、themec→事务串联、真实 Weasel 生成器。M1 未完成，G1 未通过。
- **S1 官方卸载/系统输入（2026-12-27 round 16）**：安装官方 Weasel 0.18.0 → 自研候选 UI → `你好`；运行 **官方 `uninstall.exe /S`** exit 0：`weasel-0.18.0` 目录消失、TSF `InprocServer32` 空、`WeaselServer/WeaselDeployer` 0、卸载注册项无；`C:\Program Files\Rime` 空父目录残留。卸载后 WinForms 普通 `nihao` 文本正常（modules 空）；Shift 切中文出现 **Microsoft Pinyin 系统候选条**（首启 Bing 提示抢焦点，中文提交未完成）。VM restore clean。证据 [s1-uninstall-01](themepack/experiments/poc-s1/evidence/s1-uninstall-01/README.md)。S1 仍不 go。
- **S1 浏览器 Edge + Windows Search/UWP（2026-12-27 round 18）**：Edge（Chromium）内自研 Aurora 候选窗成功（`modules=msedge[7044]:custom-ui.dll`，空格→剪贴板 `你好`；`panel.log` 缺失因 Edge 未继承 env）；托盘坐标变化导致旧选择点命中 Quick Settings → `edge-01` 负例为 Microsoft Pinyin。**Windows Search/开始（UWP）失败**：显示 Microsoft Pinyin 系统候选条+首启 Bing 提示，SearchHost/StartMenu/TextInputHost 无 custom modules，`panel.log` 缺失 → UWP 未加载自研 TSF；打包宿主以 Notepad 为准，纯 UWP 仍未支持。VM restore clean。S1 仍不 go。证据 [edge-02](themepack/experiments/poc-s1/evidence/s1-host-matrix-edge-02/README.md)、[startsearch-01](themepack/experiments/poc-s1/evidence/s1-host-matrix-startsearch-01/README.md)。
- **S1 elevated 打包版 Notepad（2026-12-27 round 23）**：管理员任务启动 `notepad.exe -Verb RunAs`，Notepad (WindowsApps 11.2605.34.0) token 探针 **elevated**；自研 UI 在 Notepad 进程（`modules=Notepad[10220]:custom-ui.dll`）；`nihao`→自研 Aurora 候选窗（panel.log render ok 463x149）→空格→剪贴板 `你好`、前景 `*你好 - Notepad`；VM restore clean。单次/100% DPI；未测 UAC 提示/elevated Edge/UWP；S1 仍不 go。证据 [notepad-admin-01](themepack/experiments/poc-s1/evidence/s1-host-matrix-notepad-admin-01/README.md)。
- **未做**：完整 S0 收尾（health watchdog、recover fallback、真实 ACL/对端校验、PSS/Job 记账、preview/Trial 等）；**S1 自研候选 UI 接缝尚未实现**：`weaselx64.dll` 仍是上游 WeaselUI，自研 renderer 未接入 WeaselPanel；未验证自研主题样式、点击选择、焦点/owned、多宿主矩阵、150–200% DPI、卸载/恢复后打字；未测我们的 WeaselServer/Deployer + 官方 data 组合；librime pin mismatch、Boost 1.88、主机 BuildTools 构建偏差待固化；无 D17/S1 go 结论；**S2–S4 尚未开始**；真实 `themec` 编译器/mpv/WPF/安装包；M1；G1 评审；真实桌面/性能/安全结论。VM 证据覆盖 S0 fake 控制面、S1 只读预览、S1 raw 输入基线（无真实 GPU），不是完整 M0/G1。
- **下一步**：按顺序继续 S1：提取共享 renderer + `WeaselUI`/`WeaselPanel` 适配器 patch → VM 验证 in-host 自研候选窗/主题样式、点击选择/提交、焦点/owned、多宿主矩阵/150–200% DPI → 补测我们的 WeaselServer/Deployer + 官方 data → 固化 librime/Boost pin 与 build VM 方案 → S1 go 或 D17 范围门；随后 S2 mpv、S3 WPF、S4 资源账、M1。产品问题 Q1/Q3/Q4/Q5/Q6/Q9 等确认后再冻结对应默认；TSF/壁纸/编辑范围门触发时由用户拍板；不默认切回整包 fork。
- **仍待 PoC 的未知**：TSF 外壳接缝与宿主兼容；`WeaselThemePreview` 自研渲染器只读预览；WorkerW/raised 在 26300.9457 真实表面；WPF alpha 命中/点击穿透/DPI/toolwindow；mpv 集成；.NET 10/WPF 多进程资源；多屏/混合 DPI 完整范围；等等（详见 00 §8、06 §5/§8）。
- **当前不讨论/不设门槛**（用户明确）：工期/人力/资源、安全/许可、未测性能；发布前再处理安全/许可/SBOM/资产检查，性能在实现阶段持续测。

## 历史调研（仅追溯）

以下早期文档记录了 v0.2 之前的探索、源码门槛复核与候选假设，仅作历史参考；其中涉及 Lively/Rainmeter/VPet fork、跨平台或候选选择的旧结论已被 v0.3 路线取代。**冲突时以 00–06、11 为准。**

- [研究分析.md](研究分析.md) — 概念/生态/对象模型/验收草案/候选路线（早期分析）。
- [技术选型.md](技术选型.md) — WPF / WinUI 3 / Tauri / C++ Win32 / Qt / Avalonia 的取舍（早期，无实测）。
- [选型门槛.md](选型门槛.md) — 开源/不易碎/性能/成熟/创作者便捷性门槛（早期）。
- [内核集成路线.md](内核集成路线.md) — 早期「内核集成优先」与 fork 思路（已被 11 取代）。
- [进程架构.md](进程架构.md) — 早期进程模型（控制面 + 每表面 worker；与 v0.3 一致的部分仍有效）。
- [创作者便捷性.md](创作者便捷性.md) — 创作者便捷性 × 性能（与 v0.3 的 Studio/预览设计一致的部分仍有效）。
- [系统壳层换肤与VM验证.md](系统壳层换肤与VM验证.md) — 壳层研究历史（首版不做）。
- [research/README.md](research/README.md) 与 [research/reports/](research/reports/) — 首轮 7 个仓库只读源码调研（历史事实与源码引用仍有效）。
- [决策记录.md](决策记录.md) — 决策时间线。

## VM 与操作边界

- Hyper-V `ThemePack-Win11-26H2`：Windows 11 专业版 26H2 build **26300.9457**，4 vCPU、8 GB 静态内存、128 GB VHDX、Gen2、Secure Boot + vTPM、1920×1080；`clean` 检查点已建；**尚未做任何主题/壳层测试**。详见 [vm/README.md](vm/README.md)。
- **所有高风险/系统外观测试只在隔离 VM**，不在主机生效系统上做；在研的 [小狼毫皮肤](../小狼毫皮肤/README.md) 只读，**绝不修改**；不切换用户真实壁纸/输入法配置。VM 只做功能/相对比较，物理机做真实 GPU/HDR/多屏/性能/功耗结论（见 06 §6–§7）。
- 当前只做了只读源码调研、文档/调研输出；**没有改动主机系统设置或在研小狼毫文件**；过去对 Wallpaper Engine 只做过只读查询，未切换壁纸/写配置。

## G1 状态（round 17 预审）

**G1 未通过（pre-review）**：S0 go（既有证据）、S1 partial、S2 conditional、S3 partial、S4 初值（非门）、M1 partial；D17/D04 未触发；范围门与 ADR-001/002/003 待用户批准。详见 [G1 预审报告](设计/15-G1-预审报告.md) 与 [G1-STATUS.json](themepack/docs/G1-STATUS.json)。

## 交付状态与交接

见 [设计/16-交付状态与交接.md](设计/16-交付状态与交接.md)（当前状态、证据索引、复跑命令、关键哈希、需用户/G1 决定事项）与 [设计/15-G1-预审报告.md](设计/15-G1-预审报告.md)。**G1 未通过；M1 未完成；S1/S2/S3 未 go。**

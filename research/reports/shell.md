# Open-Shell-Menu 源码评估：统一主题内核适配性

> 对象：`research/upstream/Open-Shell-Menu`，HEAD `729c3686d093da88ac70095aff18d09f4f1352cf`（2026-11-07，“Start button's context menu: add the Win+X menu (#2578)”）；浅克隆，仅 1 个提交。
> 方法：只读源码/文档，未构建、未运行、未改系统；下文路径相对该仓库根目录，行号为该快照行号。
> 总判断：**不适合作为“统一主题内核”整体 fork；仅适合作为经典开始菜单的参考实现或限定范围的 StartMenu fork。** 皮肤只是编译后的 GDI 资源换皮，不是设计令牌系统。

## 0. 结论速览

- Open-Shell 是“恢复经典 Windows 功能”的桌面工具集合，不是主题引擎：README 只列出开始菜单、Explorer 工具栏/状态栏/经典复制、IE 标题栏/状态栏（`README.md:6,14-19`）。
- 它靠**注入 explorer.exe**、线程钩子、窗口子类化、IAT 钩子和未公开 API 工作；Win11 还要压制 twinui 的 Win/Ctrl+Esc 热键。这正属于任务要排除的“易碎方案”类别。
- 皮肤是 MSVC 编译的资源 DLL（后缀 `.skin`/`.skin7`），颜色、字体、位图、切片和少量选项可改；布局、控件、交互、动效由 C++ 硬编码，且没有设计令牌 schema、实时换肤或作者工具。
- 表面覆盖很窄：主要是开始菜单/开始按钮，另有**可选的现有任务栏外观改造**（不是任务栏替代），没有通用窗口边框/标题栏主题能力。
- 代码总体是 MIT，但仓库内 `Src/LICENSE.txt` 对预置位图、图标、皮肤、文档另有限制；商业项目中直接打包这些资产前需法务确认，不能把整个仓库当“纯 MIT 资产包”。

## 1. 是什么、源码组成、构建与 Windows 11 证据

### 1.1 组成

| 目录 | 作用与入口 | 证据 |
|---|---|---|
| `Src/StartMenu` | `StartMenu.exe`（启动/注入控制）+ `StartMenuDLL.dll`（注入 explorer 的菜单/开始按钮/任务栏绘制）+ `StartMenuHelper.dll`（UWP 固定、上下文菜单等外壳扩展）+ `Skins/` | `Src/Setup/BuildBinaries.bat:46-72`；`StartMenu.cpp:38-110`；`StartMenuHelper.cpp:63-131` |
| `Src/ClassicExplorer` | Explorer 的 BHO、工具栏 Band、状态栏、经典复制 UI；BHO 在 HKLM 的 `Browser Helper Objects` 注册 | `ExplorerBHO.rgs:28-53`；`ExplorerBHO.cpp:1188-1199`；README 第 16–18 行 |
| `Src/ClassicIE` | 为旧 IE 体系设计的 BHO、标题栏/状态栏；入口依赖向 IE 进程注入 DLL | `README.md:19`；`ClassicIE.cpp:198-218` |
| `Src/Lib`、`Src/Setup`、`Src/Update`、`Src/Localization` | 公共库、MSI/WiX 安装器、更新、本地化 | `Src/Setup/Setup.wxs:42,522-572` |
| `Src/Skins` | 16 个预置皮肤工程（Classic、Aero、Metro、Immersive 等） | `Src/Setup/BuildBinaries.bat:74-89`；`Setup.wxs:522-572` |

补充：`StartMenuHelper` 不只是被动的固定功能 DLL；它写入 Explorer CLSID 的 `TreatAs` 模拟项、给 UWP/系统设置 ProgID 添加上下文菜单，并调整注册表 ACL（`StartMenuHelper.cpp:63-131`；`StartMenuExt.rgs:22-53`）。这是另一层侵入式 Explorer 兼容逻辑。

### 1.2 构建方式与依赖

- 官方构建入口：`Src/Setup/__MakeFinal.bat`；工具要求 Visual Studio 2022（Desktop C++、ATL）、Windows 11 SDK `10.0.22621.0`、HTML Help Workshop、WiX 3.14、7-Zip（`Src/BUILDME.txt:1-16`）。
- 工程为原生 MSVC/ATL：v143、C++20、Win32/x64/ARM64；核心 start menu 工程链接 comctl32、uxtheme、dwmapi、WTS、Wintrust 等系统库，另引用共享 `Lib`（`Src/Common.props:19-25,34-37`；`StartMenuDLL.vcxproj:49-50,67,143-146`）。
- CI 在 windows-2022 上调用 `BuildBinaries.bat`、`_BuildEnglish.bat` 等，并对手动 master 构建做 SignPath 签名（`.github/workflows/build.yml:56-60,88-92,145-156`）。此快照默认后备版本仍写 `4.4.1000`（`Src/Common.props:6-7`）。
- 这是 Windows-only 的本地代码栈；没有 .NET、Node、WebView 或跨平台运行时依赖。性能上免去了 Web 壳，但也没有可供主题内核复用的跨平台渲染抽象。

### 1.3 Windows 11 支持证据

- README 明确称开始菜单支持 Windows 7、8、8.1、10、11（`README.md:15`）；issue 模板要求 Win11 使用 4.4.190 或更新版（`.github/ISSUE_TEMPLATE/bug_report.yml:9-10`）。
- 版本检测经 `RtlGetVersion`，`dwBuildNumber >= 22000` 判为 Win11（`Src/Lib/ResourceHelper.cpp:697-720,742-752`；声明见 `Src/Lib/ResourceHelper.h:70-71`）。
- StartMenuDLL 有实质 Win11 分支：修正按钮矩形/XAML 点击区、标题栏右侧偏移（`StartMenuDLL.cpp:700-702,1346-1348`）；取消 twinui 已注册的 Win/Ctrl+Esc 热键（`:3091-3117`）；异步 Win+X 与悬停菜单竞态处理（`:4268-4279`）。HEAD 提交标题本身就是新增 Win+X 菜单入口。
- 判断：**代码层确实在持续适配 Win11**；但支持依赖具体 Explorer/XAML 内部结构，且本次未实机验证，不能由 README 推断所有未来 Win11 版本都稳定。

## 2. 开始菜单如何工作：注入 + 输入拦截 + 自建窗口

### 2.1 启动与注入链

1. `StartMenu.exe` 找到 `Progman`，确认其进程是 `explorer.exe`，再找 `Shell_TrayWnd` 任务栏；建立一个隐藏的 `OpenShellMenu.CStartHookWindow` 接收 `TaskbarCreated`、退出/重开等消息（`Src/StartMenu/StartMenu.cpp:38-110,114-185,730-777`）。
2. 它用 `SetWindowsHookEx(WH_GETMESSAGE, HookInject, StartMenuDLL.dll, taskbarThreadId)` 把 DLL 推进 explorer 的 GUI 线程；`HookInject` 在首条消息里执行 `InitStartMenuDLL()`（`StartMenu.cpp:99-109`；`Src/StartMenu/StartMenuDLL/StartMenuDLL.cpp:4374-4379`）。
3. `InitStartMenuDLL` 在 explorer 内安装更多钩子：对 Progman 线程和任务栏线程的 `WH_GETMESSAGE`、Win11 的 `WH_MOUSE`，以及 `WH_CBT` 新窗口钩子；并为 Win11 的 `ShellRegisterHotKey`、任务栏绘制等装 IAT 钩子（`StartMenuDLL.cpp:2983-3125,3237`）。
4. 因此**确实存在 shell 级 hook**：目标进程是 explorer.exe，不是单独运行的菜单进程；崩溃影响面包括 Explorer 本身。源码为此准备了 `CSM_Crash*.dmp` 崩溃转储（`StartMenuDLL.cpp:96-154`），并有注释明确警告清理顺序错误会“crash Explorer”（`:3328-3329`）。

### 2.2 原开始按钮与菜单窗口

- 对 Win8+，它找到任务栏中类名 `Start` 的原始按钮，子类化、隐藏，并在同一位置创建自己的 `OpenShell.CStartButton` 分层窗口（`StartMenuDLL.cpp:3149-3167,2546-2584`；`Src/StartMenu/StartMenuDLL/StartButton.cpp:34,608-615`）。按钮图片、尺寸、动画由独立设置/资源控制（`StartButton.cpp:485-549`；`SettingsUI.cpp:4459-4473`）。
- 点击不靠按钮回调：任务栏线程的 `WH_GETMESSAGE` 钩子里判断落点，随后 `ToggleStartMenu()`（`StartMenuDLL.cpp:3862-3932`）。Win 键、右键、悬停、拖放也在这套消息钩子/子类化里处理（`:3823-3845,3855-3860,4087-4123`）。
- 菜单本体是 explorer 线程里创建的 `WS_POPUP` 顶层窗口，窗口类 `OpenShell.CMenuContainer`；主菜单和子菜单由 `CMenuContainer::Create` 创建，再以 `SetForegroundWindow`/`SetWindowPos` 控制前台与任务栏前后关系（`MenuContainer.h:252-269`；`MenuContainer.cpp:8140-8150,8190-8210,8618-8626`）。所以它是“**注入进程内的独立弹出窗口**”，既不是独立进程，也不是注册式系统 Start 菜单提供者。

### 2.3 与原系统搜索、固定项的关系

- **不是托管原 Windows 搜索 UI**：Open-Shell 自建搜索框和 `CSearchManager`，自己枚举程序/设置并渲染结果（`StartMenuDLL/SearchManager.cpp:108-134`）。文件搜索通过 OLE DB 查询 Windows Search 的 `SystemIndex`（`:1017-1080`）；另有独立菜单项可调用外部搜索命令，默认 `search-ms:`（`SettingsUI.cpp:4362`）。
- **固定项来自经典快捷方式目录**：枚举 `FOLDERID_StartMenu`、`FOLDERID_CommonStartMenu`、任务栏固定目录和 Metro 应用目录；经典“固定程序”文件夹默认是 `%APPDATA%\OpenShell\Pinned`（`ItemManager.cpp:564-599,2833-2854`；`SettingsUI.cpp:4292-4295`）。在这些枚举位置中未发现 Windows 10/11 现代开始菜单的固定项/磁贴数据库；它不合并原生 Start 的图钉布局。
- 原生 Windows 菜单仍可被调用：触发 `SC_TASKLIST` 的 `WSMK`/`WSMM`/`CSM` 等内部参数，或 Win11 上向任务栏投递 Win+X 的 `WM_HOTKEY`（`StartMenuDLL.cpp:3532-3547,1668-1676`）。设置里可分别把左键、Shift+左键、Win 键、悬停等映射到经典菜单/Windows 菜单/自定义命令（`SettingsUI.cpp:4172-4224`）。因此它是**并行菜单 + 输入劫持**，不是单一不可切回的替换。
- 在 Win11 上，为了接管 Win 键，它会 IAT hook `twinui.dll` 调用的 `user32!ShellRegisterHotKey` 并撤销现有注册（`StartMenuDLL.cpp:3095-3116`）。这直接依赖 explorer 与 twinui 的内部实现。

## 3. 皮肤/资源/主题机制：能做什么，不能做什么

### 3.1 皮肤文件是什么

- `.skin`/`.skin7` **不是文本包或压缩包，而是资源型 DLL**：皮肤工程 `ConfigurationType=DynamicLibrary`、`TargetExt=.skin`；`SkinDescription.txt` 作为 `SKIN` 资源（ID 1）编入，位图作为资源 ID（`Src/Skins/Win7Aero/Win7Aero.vcxproj:17,25,29-30`；`Win7Aero.rc:52-83`）。
- 加载路径是 `StartMenuDLL.dll` 所在目录的 `Skins\`；安装到安装目录的 `Skins` 子目录（`SkinManager.cpp:3267-3280`；`Setup.wxs:42,522-572`）。`LoadLibraryEx(..., LOAD_LIBRARY_AS_DATAFILE|LOAD_LIBRARY_AS_IMAGE_RESOURCE)` 后 `FindResource(..., L"SKIN")` 解析（`SkinManager.cpp:3078-3176,1719-1744`）。
- 运行期以“皮肤名 + 变体 + 选项 + DPI + 系统/Metro 颜色 + 文件时间”算哈希，命中则复用缓存；否则重读。颜色变化会清哈希（`SkinManager.cpp:3108-3156`；`StartMenuDLL.cpp:327-330`）。

### 3.2 哪些东西由皮肤控制

- `MenuSkin` 结构集中定义：主/子菜单背景（`Main_background`、`Main_bitmap`、`Submenu_background` 等）、四态文字颜色与阴影、字体、内边距、选中项/图标框/箭头/分隔线位图与九宫格切片、滚动条、搜索框、用户头像等（`SkinManager.h:39-405`；`SkinManager.cpp:1973-2050,2174-2200,2778-2816`）。绘制由 `MenuPaint.cpp` 的 GDI `FillRect`/`AlphaBlend`/九宫格拉伸完成（`:437-460,622-633,1590-1610`）。
- 颜色值支持 `#` 十六进制颜色（6 位或 8 位），也支持 `$System*` 系统色和 `$Immersive*`/短名 Metro 色；`_mask`/`_tint1..3` 可把单色遮罩按系统强调色/背景色重新染色（`SkinManager.cpp:334-398,426-460,834-877`）。`Immersive` 皮肤即用 `$StartPrimaryText`、`$ImmersiveSystemBackground` 等令牌生成颜色与遮罩（`Src/Skins/Immersive/SkinDescription.txt:24-43,57-77`）。
- 皮肤还支持 `Variation1...`、运行期 `Options`、条件/宏展开和选项值；这是“同一套位图/描述多套配色或形态”的扩展点（`SkinManager.cpp:1748-1931`）。
- 程序项图标**不来自皮肤**，来自 Shell 图像列表/ExtractIcon（`ItemManager.cpp:2205-2218,2287-2305`；`MenuPaint.cpp:2282-2295`）。皮肤只控制程序项图标周围的选择位图/图标框、箭头、固定图钉、关机、搜索、滚动条、头像等辅助元素。开始按钮另有独立图标/位图链（`StartButton.cpp:485-549`）。

### 3.3 能否注入设计令牌、如何现代化

- **有限可注入**：可以通过构建自定义 `.skin` 把颜色、字体、位图、间距、状态色、变体注入；现有 `$Immersive*`/系统色和 tint 机制可在**打开菜单时**响应亮暗/强调色。适合做“有限套皮 + 主题变体”。
- **不能直接注入**：没有 JSON/CSS 式令牌契约，没有可枚举的全部设计变量导出，也没有从外部主题服务热更新的 API；皮肤字段只在 C++ 解析器中存在。布局、列宽、菜单结构、键盘/触摸行为、动画时长、菜单生命周期在 `MenuContainer.cpp`（9,262 行）、`MenuPaint.cpp`（3,191 行）等硬编码。`MenuStyle` 甚至会切换整段 Win7/经典分支，不只是换皮肤（`MenuContainer.cpp:7597,7673-7690`）。
- **现代化改造成本高**：要圆角、新排版、过渡、动效、响应式/动态设计令牌，必须改 `MenuPaint`/`MenuContainer` 的绘制与布局，乃至替换为 Direct2D/DirectWrite 或 WinUI/WPF 类渲染层；对 `Src` 的源码检索未发现 Direct2D、DirectWrite、XAML、WebView 代码，现有实现是 GDI + DWM/alpha。只复用 `SkinManager` 的解析与位图切片，价值有限。
- **作者体验差**：制作皮肤要在 Visual Studio 里编辑 `.txt` + 位图并编译资源 DLL；仓库 README 只给出归档的外部教程链接（`README.md:43-44`），没有 schema、编辑器、热重载或独立校验工具。源码里的失败反馈是运行期气泡提示（`MenuContainer.cpp:8628-8653`）。对“设计令牌一处改、全表面生效”的作者体验，它基本不提供基础设施。

## 4. 维护活跃度、技术债与易碎点

### 4.1 活跃度（受浅克隆限制）

- 快照 HEAD 为 2026-11-07，距本次评估约 7 周；提交内容是新功能（Win+X），并有 GitHub Actions、签名、ARM64 工程，说明**快照时点仍在维护且新增 Win11 适配**。
- 但克隆深度为 1、`rev-list --count` 只有 1，无法据此计算提交频率、发布节奏或 issue 处理速度；未核对 GitHub 远端状态。

### 4.2 技术债与依赖

- 历史包袱明显：160 个 `Src/**/*.cpp|h` 源文件中 97 个仍带“Classic Shell (c) 2009-2017 / Open-Shell (c) 2017-2018”及“Confidential information ... prior written consent”旧头（如 `MenuContainer.cpp:1-3`）；与 `Src/LICENSE.txt` 的 MIT 声明需要法务对齐。
- 单文件/单类过大：`MenuContainer.cpp` 9,262 行、`SettingsUI.cpp` 5,300 行、`StartMenuDLL.cpp` 4,442 行、`MenuCommands.cpp` 3,580 行、`ItemManager.cpp` 3,928 行；`CMenuContainer` 有大量静态全局状态（`MenuContainer.h:880-1082`）。改造成本和合并上游冲突都高。
- 搜索中见 21 处 `HACK` 注释（10 个文件），包括“系统 bug 兜底”、私有消息 `0x5C5`、仅在 Win7 上改写 Explorer 资源头（`StartMenuDLL.cpp:1983,2560-2577,4025`）。还手工声明未公开的 `IImmersiveLauncher80/81` 等 COM vtable（`StartMenuDLL.cpp:163-200`），说明高度贴着 Explorer 内部实现走。
- 大量未公开 API：`uxtheme` 序号 95/96/98/132（`SkinManager.cpp:3331-3341`；`ResourceHelper.cpp:757-780`）、`dwmapi` 序号 127/138/140/141（`SkinManager.cpp:599-604`；`StartMenuDLL.cpp:3000-3007`）、`user32` 序号 2671（`StartMenuDLL.cpp:3097`）、`shlwapi` 序号 383（`ExplorerBHO.cpp:581-590`）、`shell32` 序号 818（`SearchManager.cpp:1624-1628`），以及 `0x5C5`/`0x5CB`/`0x5BB` 等私有窗口消息。任何编号变更都可能静默失效或崩溃。
- IAT hook 是常态而非边角：任务栏自定义、Win11 热键、主题绘制均用 `SetIatHook`（`StartMenuDLL.cpp:3005-3007,3038-3070,3095-3116`）；`Lib/IatHookHelper.cpp` 自行改写导入表。任务栏代码还专门检测 `taskbar.dll`、`ep_taskbar` 并做 ExplorerPatcher 兼容（`StartMenuDLL.cpp:71-72,3021-3053`）——上游还要追第三方 shell 补丁的变动。
- README 自己给出安全级警告：ARM 旧版本安装后重启可能无法登录（`README.md:27-30`）。这虽针对旧版本，但反映该软件运行在登录/Explorer 关键路径上的风险级别。
- 依赖本身不重（Windows 系统库 + 静态 ATL/CRT 风格，构建工具链重）；重的是**平台耦合**，而不是包管理。

### 4.3 许可风险

- 根 `LICENSE` 为 MIT（`LICENSE:1-3`），`Src/LICENSE.txt:2-24` 对源代码也给 MIT；但同文件第 28–39 行明确：位图、图标、皮肤、HTML 文档等 **assets 用于商业项目须作者书面同意**，仅免费项目/自由修改获例外；第 41–43 行还声明 Open-Shell 品牌和 logo 为商标。若要商用桌面主题包，不能默认打包仓库里这套皮肤/图标/字体资源；代码与资产的授权要分开评估。

## 5. 与统一主题内核/作者体验的适配判断

| 方案 | 判断 | 主要理由 |
|---|---|---|
| 全仓 fork 作为统一主题内核 | **不建议** | 原生 ATL/GDI 单体、Explorer 注入 + 未公开 API + IAT hook；只覆盖少数经典表面；没有令牌/预览/跨表面模型 |
| 只 fork StartMenu 子模块 | **有条件的备选** | 若产品明确必须保留“经典开始菜单”，可固定 commit 并隔离；需自带 Win11 适配与崩溃应对，维护长期成本中高 |
| 只制作 `.skin` 换皮 | **低风险但非内核** | 可快速验证配色/素材方向；只能改外观资源，无法满足现代布局、动效、全表面令牌化 |
| 自研 shell 替代表面 | **成本高，但长期可控** | 渲染、搜索、无障碍、输入、DPI 都要自建；若仍要换掉原生开始按钮，同样逃不掉 hook/注入 Explorer 的兼容问题 |

- **内核适配判断**：不能作为“统一主题内核”的实现底座。它可以作为“经典开始菜单表面适配器”的源码参考，但不提供主题变量、跨组件同步、作者工作台或通用皮肤运行时。把它的 `MenuSkin` 抽出来做库，也仍要围绕 GDI 位图/资源 ID/固定字段工作，无法自然承接我们的设计令牌和动态主题模型。
- **自研替代表面意味着什么**：需要自建菜单窗口与渲染层（如 Win2D/Direct2D 或 WinUI/WPF）、搜索服务接入、经典/UWP 应用与固定项、键盘/触摸/无障碍/高 DPI/多屏，以及外观令牌系统。最难的并不是画菜单，而是**替换原生开始按钮的入口**：不 hook 就只能是独立启动器/热键面板，而不是“替换开始菜单”；要真替换仍须处理 explorer/XAML 的输入与热键，脆弱性与 Open-Shell 同源。较稳妥的产品边界是先做不侵入 Explorer 的独立启动器/面板，再评估是否值得增加可选 shell 适配层。
- **作者体验**：统一内核应让作者用令牌 + 预览/热更新产出主题；Open-Shell 的编译资源皮肤无法达到。自研渲染器反而更直接满足；若前期保留 Open-Shell，只能作为研究素材或短期验证皮，不应进入内核依赖。建议下一步：做一次隔离的 StartMenu 皮肤原型验证视觉上限，同时以“无 hook 的独立启动器”验证核心体验；在实测 Win11 多版本、崩溃/回滚、许可与维护成本前，不把 Open-Shell 列为内核候选。

## 6. 源码里看得到/看不到的 shell 表面（如实边界）

- **看得到**：开始菜单、开始按钮、菜单内搜索、固定/最近程序；Explorer 工具栏、状态栏、经典复制 UI（仅 Win7，README 第 18 行）；IE 标题栏/状态栏；以及可选的**任务栏外观**。
- **任务栏的真相**：设置 `CustomTaskbar`（默认关闭）可改任务栏颜色、透明度、文字色、纹理、玻璃/模糊；实现是对现有 `Shell_TrayWnd` 子类化并 hook `SetWindowCompositionAttribute`、`DrawThemeText`、`StretchDIBits`、`SHFillRectClr` 等绘制（`SettingsUI.cpp:4475-4493`；`StartMenuDLL.cpp:1883-1962,3021-3070`）。它是**在 explorer 任务栏上叠画/改写外观**，不是重建任务栏，也没有通知区域/任务视图/系统托盘的新实现。
- **看不到**：通用窗口边框/标题栏主题、DWM 窗口材质/圆角引擎、任务栏替代、通知中心/锁屏、壁纸/桌面图标、开始菜单之外的全系统 Shell 表面。`ExplorerBHO.cpp:598-629` 只有针对 Explorer 自身的深色模式 `WM_NCPAINT`/`WM_ERASEBKGND` 硬编码修补，不是通用窗口框架渲染。
- **不要误读**：`StartMenuDLL` 内有任务栏相关代码，不等于具备统一任务栏主题内核；其能力边界、兼容层和 hook 方式见上。Win11 原生 XAML 表面不在它的可主题范围内。

## 7. 未验证点与建议验证项

- 未构建/运行，故 Win11 实机行为、崩溃率、资源占用、时延、DPI/多屏、与当前 Win11 更新及第三方任务栏补丁的兼容性均未实测；上述为静态源码/文档证据。
- 未评估上游长期提交频率、release 质量、issue 响应；浅克隆仅 1 次提交。也没有审计完整安全面（IAT hook、注册表 ACL、提权/注入路径）；`StartMenuHelper` 的 `TreatAs`/上下文菜单写注册表行为应在安全评审中单列。
- 未做法律意见；MIT 代码与 assets 限制、97 个旧专有头的关系需要项目法务确认，尤其是商业发行与再分发皮肤/位图/图标。
- 若继续尽调：在独立、可回滚的 Win11 测试实例里验证（只在明确获准后）启停/崩溃恢复、Win 键与任务栏输入、皮肤编译流程、动态主题；再核算 fork 的维护预算。当前结论以“只读快照”为准。

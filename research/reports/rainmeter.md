# Rainmeter 源码调研：可复用内核、扩展边界与统一主题模型

> 对象：`research/upstream/rainmeter`，HEAD `35c3c1be5930b5d8daa49cfdf64ced3c17953a40`（2026-12-22，“Common/Library: Use USTR for portable string and character literals”）。
> 方法：只读源码/文档（read/grep/glob），未构建、未运行、未修改系统；行号为该快照；下文路径均相对 `research/upstream/rainmeter/`。为省重复，未带目录的 `Skin.cpp`/`Measure.cpp`/`Rainmeter.cpp` 等均在 `Library/`，`Canvas.*` 在 `Common/Gfx/`，`String.h` 在 `Common/`。
> 总判断：Rainmeter 是 Windows-only 的 C++20 + Direct2D 桌面小工具**应用**，功能完整但强耦合单例、窗口与整个应用壳。**适合 fork 整个应用/进程级集成，不适合作为可直接内嵌的库**；它的 layout 也不是主题格式。

## 0. 结论速览

- 真正的实现都在 `Rainmeter.dll`（`Library` 工程，目标名 `Rainmeter`）；`Rainmeter.exe` 只是启动器，`SkinInstaller.exe` 也复用同一个 DLL（`Application/Application.cpp:126-171`；`Library/Library.vcxproj:6-7`；`SkinInstaller/SkinInstallerLauncher.vcxproj:50-52`）。
- 引擎是**按需更新 + 变化才重绘**：每个 Skin 一个 `SetTimer`，默认 1000 ms；`Update()` 先跑 Measure 再跑 Meter，只有值变化/尺寸变化/Refresh 才 `Redraw()`；重绘是整窗重画后 `UpdateLayeredWindow`，不是脏矩形/连续渲染循环（`Library/Skin.cpp:57,547-550,3525-3610,3130-3342`）。
- 渲染为 D2D1 + D3D11 + DirectWrite + WIC，硬件加速默认关（`HardwareAcceleration` 默认 0），失败自动 WARP 软件回退；每 Skin 一个 DXGI swapchain（`Library/Rainmeter.cpp:280-291`；`Common/Gfx/Canvas.cpp:94-167,242-273`）。
- 扩展是**进程内原生 DLL 插件** + **Lua 脚本**：DLL 经 `LoadLibrary` 载入并直接调用导出函数；Lua 直接 `luaL_openlibs`；bang 可 `ShellExecuteEx` 启动任意程序；.rmskin 可安装 DLL 并在后续加载。未发现插件/皮肤包签名校验或沙箱（详见 §3.4）。
- 复用面：`Common`（含 `Gfx` 30 个文件）不引用主应用，可作为低层 D2D 画布参考/组件；`Library` 粗检索有 **约 463 处 `GetRainmeter()`，分布在 43 个文件**（排除 taglib；含 `GetInstance()` 共 466 处），另有单例、消息循环、模块名、窗口类假设——抽库成本高。
- 许可：README 明确 GPLv2（`README.md:1`；`LICENSE:1-2`）；分发衍生作品需满足 GPLv2，需法务确认（本文不构成法律意见）。
- 主题模型建议：**另建类型化 manifest/IR，生成 `.ini` + layout**；不要用 `Rainmeter.ini`/layout 反过来当主题真源（见 §6）。

## 1. 项目结构、框架/依赖/构建

### 1.1 工程清单与边界

| 工程 | 产物/角色 | 证据 |
|---|---|---|
| `Application` | `Rainmeter.exe` 启动器（仅 2 个 `.cpp` + 1 个头）：校验必须叫 `Rainmeter.exe`、加载 `Rainmeter.dll`、调导出序号 1 → `RainmeterMain(args)`；另有卸载入口 | `Application/Application.cpp:126-171,139-145`；`Application/Application.vcxproj:6-7,23` |
| `Library` | 事实上的**整个应用核心**：`Rainmeter.dll`；包含 Rainmeter 单例、Skin/Measure/Meter、配置、图形、命令/bang、托盘、各对话框、GameMode、更新检查、日志、Lua、SkinInstaller 对话框 | `Library/Library.vcxproj:6-7,20-27`；`Library/Exports.def:3-5,21-25`；`Library/SkinInstaller.cpp:16-190` |
| `Common` | 静态库：字符串/路径/INI/数学/解析/DPI/文件/对话框辅助 + `Common/Gfx`（D2D/DirectWrite/WIC 画布、Bitmap、SVG、Text、RenderTexture、Shape）；`StdAfx.h` 声明不依赖 C++ 运行库头文件 | `Common/Common.vcxproj:6,19-20`；`Common/StdAfx.h:4-5`；`Common/Gfx/Canvas.h:59-70` |
| `PluginAPI` | **不是运行时**，仅用空函数生成插件导入库（`Rainmeter.lib`）的桩；真正导出在 `Library/Exports.def` | `PluginAPI/PluginAPI.cpp:3-6` |
| `ThirdParty` | `fmt`、`taglib`（媒体标签）、`zlib/minizip`（rmskin 解包）、`LuaJIT`、`PCRE`、`ankerl::unordered_dense` 等；`Brotli` 有独立工程但未被 Library/Application 引用 | `Library/Library.vcxproj:20-21,308-330`；`ThirdParty/*.vcxproj` |
| `SkinInstaller` | `SkinInstaller.exe` 启动器（转调 Library 的 `SkinInstallerMain`） | `SkinInstaller/SkinInstallerLauncher.vcxproj:6-7,50-52`；`Library/SkinInstaller.cpp:16-190` |
| `RainLexer` | 独立 sln 的 Notepad++ 词法插件；不在主 sln 构建链内 | `RainLexer/RainLexer.sln`；`RainLexer/RainLexer/Lexer.cpp` |
| `Common_Test`、`Library/*_Test.cpp` | VS Native Unit Test；测试可编入 Library（`ExcludeTests` 控制） | `Docs/UnitTests.md:1-32`；`Library/Library.vcxproj:34-40` |

规模参考（本快照计数）：`Library` 非 taglib 的 `.cpp/.h` **247** 个，`Common` **91** 个（其中 `Common/Gfx` **30** 个），taglib 另 **184** 个。`Library` 是“应用实现 DLL”，把安装器 UI、Tray、GameMode、UpdateCheck 也编在一起（`Library.vcxproj` 文件列表；`Rainmeter.cpp:465-466`）。

### 1.2 构建与依赖

- 官方构建：VS Community 2026（Desktop C++）、.NET Framework 4.7.1 Developer Pack、NSIS 3；打开 `Rainmeter.sln` 或 `Build\Build.ps1`（`Docs/Building.md:12-28`）。
- 工具集 `v145`，C++20（`stdcpp20`），Release `/MT` 静态 CRT，异常关闭、RTTI 关闭；仅 **x64 / ARM64EC**，无 Win32（x86）配置（`Build/VS/Rainmeter.Cpp.Default.props:25`；`Rainmeter.Cpp.props:54,59,73,96`；`Rainmeter.sln:34-39`）。
- 运行环境门槛：Windows 10 1903（build 18362）及以上（`Library/Rainmeter.cpp:205-208`）。
- `Library` 引用 `Common`、`ThirdParty_Fmt`、`Library_Taglib`、`ThirdParty_Zlib`、`ThirdParty_LuaJIT`、`ThirdParty_PCRE`；系统库包括 d2d1/d3d11/dcomp/dwrite/windowscodecs/dwmapi/gdiplus/wininet/winmm/wintrust/wlanapi/ws2_32/wtsapi32 等（`Library/Library.vcxproj:20-27,308-330`）。
- 纯 Windows 原生栈，没有 .NET/Node/WebView；跨平台不能从当前代码得到支持（`Common/String.h:11-13` 只是为 USTR 做了非 Win 宏，应用层仍是 Win32/D2D）。

## 2. Measure/Meter 引擎如何启动

### 2.1 启动链路（入口与关键类）

1. `wWinMain` → 加载 `Rainmeter.dll` → 调 `RainmeterMain(cmdLine)`（`Application/Application.cpp:155-171`；导出 `@1 NONAME`：`Library/Exports.def:21`）。
2. `RainmeterMain`：解析 `/Restart`、`!Launch` 启动 bang、ini 路径；若命令行是 bang/`!Launch` 且已有控制窗，则 `FindWindow(L"DummyRainWClass", L"Rainmeter control window")` 后 `WM_COPYDATA` 投 bang 并退出；否则进入 `Rainmeter::Initialize(iniFile, layout, startupCommand)` → `MessagePump()`（`Library/Rainmeter.cpp:52-149`；类名见 `Rainmeter.h:31-32`）。
3. `Initialize`：校验 OS → `Gfx::Canvas::Initialize` → 单实例 mutex → 注册 `DummyRainWClass` 并创建隐藏控制窗 → 读 `Rainmeter.ini` 路径/语言/皮肤目录 → Tray → `ReloadSettings()`（`ReadFavorites`/`ScanForSkins`/`ScanForLayouts`/`ReadGeneralSettings`）→ GameMode → 判断 layout 或 `ActivateActiveSkins()` → `SkinRegistry.StartWatching`（`Rainmeter.cpp:203-547,1063-1069`；`Skin.cpp` 类）。
4. `Rainmeter::ActivateSkin` 找到 ini → `CreateSkin` → `new Skin(folder,file,hasSettings)` → `skin->Initialize()`（`Rainmeter.cpp:1141-1200,1285-1297`）。
5. `Skin::Initialize`：`CreateWindowEx(WS_EX_LAYERED|WS_EX_TOOLWINDOW, "RainmeterMeterWindow", WS_POPUP)` → `Canvas.InitializeDeviceContextForWindow` → `Refresh(true, true)` → fade in → 注册电源通知（`Skin.cpp:294-356`）。
6. `Skin::Refresh`：`ReadSkin()` 重建全部对象 → `Update({refresh})` → 计算位置/尺寸 → `SetTimer(TIMER_METER, m_WindowUpdate)` → `STATE_RUNNING` → `OnRefreshAction`（`Skin.cpp:477-564`）。
7. `ReadSkin`：解析 ini → 通用选项/皮肤选项 → 变量 → 遍历 section，`Measure=...` 走 `Measure::Create`，`Meter=...` 走 `Meter::Create`（两个手工 `if/else` 工厂，没有类型注册表）；先读 Measure 选项，再 Meter→Initialize，最后 Measure→Initialize；首帧 `UpdateMeter(force)`、`ResizeWindow(true)`（`Skin.cpp:2598-3042,2896-3031,3034-3039`；`Measure.cpp:691-871`；`Meter.cpp:496-550`）。
8. 主循环：`GetMessage` 循环（`Rainmeter.cpp:707-728`）；每个 Skin 的 `WM_TIMER` 在 `Skin::OnTimer` → `TIMER_METER` → `Update()`（`Skin.cpp:3653-3660`；`Skin.cpp:6120-6127` 消息分发）。

- 工厂支持的 Meter：String/TextEdit/Image/SVG/Histogram/Bar/Bitmap/Line/RoundLine/Rotator/Button/Shape（`Meter.cpp:496-550`）；Measure 为内置约 40 种（CPU、Memory、NetIn/Out/Total、NowPlaying、WebParser、UsageMonitor、RunCommand、Script、Plugin、String、InputText、Loop、WindowMessage、DragDrop 等）加 `Measure=Plugin` 外部 DLL（`Measure.cpp:691-871`；`Measure.cpp:787-790,827-830`）。
- 典型驱动/扩展（Lua）入口：`Measure=Script`，`ScriptFile=...` 被绝对化后 `LuaScript.Initialize`；脚本 `Initialize/Update/GetStringValue` 回调（`MeasureScript.cpp:35-68,77-160`）。

### 2.2 更新与绘制

- `Skin::Update`（`Skin.cpp:3525-3610`）：先按 `UpdateDivider` 更新所有 enabled 的 Measure（`UpdateMeasure`，`Skin.cpp:3473-3490`），再更新所有 Meter（`Skin.cpp:3492-3523`），再 `UpdateRelativeMeters`；只要任一 Meter `Update()` 返回 true、或 `m_ResizeWindow`、或 refresh，就 `Redraw()`；最后 `PostUpdate` 启动/停止过渡计时器，并执行 `OnUpdateAction`（每 tick 都执行，见 `:3606-3609`）。
- `Measure::Update`：先 `UpdateCounter()`（`UpdateDivider` 到达才 `UpdateValue()`）；`Paused`/`Disabled` 直接跳过；返回 true 后外层才触发 `OnUpdateAction`/`OnChangeAction`（`Measure.cpp:440-517`；`Section.cpp:48-60`）。
- `UpdateDivider` 在公共 `Section::ReadOptions` 读取，默认 `DefaultUpdateDivider` 或 1；`DynamicVariables=1` 时 Measure/Meter 在到达 divider 时重新 `ReadOptions`（`Section.cpp:30-46`；`Skin.cpp:3485-3486,3504-3508`）。
- `Redraw`：`BeginDraw` → 清屏 → 背景（Image/Scaled/Tiled/Solid+gradient/bevel）→ 依序 `meter->Draw(canvas)`（容器走离屏纹理）→ `UpdateWindowContents()` 用 `UpdateLayeredWindow(..., ULW_ALPHA)` 提交；整窗重画（`Skin.cpp:3130-3342,3160-3181,3295-3311`；`Canvas.cpp:326-354`）。
- 绘制 API 是即时模式封装（`Canvas.h:119-171`：Clear/FillRectangle/DrawTextW/DrawBitmap/DrawSvg/DrawGeometry 等），不是保留式场景图；`Meter::Draw` 各个 Meter 自己画（`Meter.cpp:778-824`）。`Measure` 与 `Meter` 解耦：Meter 通过 `MeasureName/MeasureName2...` 绑定并拉取 `GetStringValue()`（`Meter.cpp:560-613`；`Measure.h:75-77`）。

### 2.3 配置、变量、覆盖与布局

- **文件层次**：`Rainmeter.ini`（全局 `[Rainmeter]` + 每个皮肤文件夹一个 `[folder\skin]` 设置节 + `Active`/`LoadOrder`）；皮肤自己的 `.ini`（`[Rainmeter]`、`[Variables]`、`[Metadata]`、Measure/Meter/Style 节）；可选 `@Include` 引入 `.inc`；`@Resources` 在 `root config` 根目录（首段文件夹）下（`Rainmeter.cpp:1630-1779`；`Skin.cpp:2598-2645,2615-2616`；`Skin.cpp:6308-6324`）。UI 文档不在仓库：`Docs/README.md:1` 指向 docs.rainmeter.net。
- **注入顺序/覆盖**：`ConfigParser::ReadIniFile` 先登记所有 section 再读 key；`@Include*` 被当作普通 key 处理，include 的 section 插在 `@Include` 所在 section 之后，**决定 Measure/Meter 创建顺序**；嵌套 include 深度上限 100（`ConfigParser.cpp:1642-1811,1665-1667,1774-1802`）。同一文件里重复 section 只读第一个、重复 option 只读第一个；跨 include 的同一 `(section,option)` 后者 `insert_or_assign` 覆盖前者（`ConfigParser.cpp:1690-1692,1758-1759,1807`）。
- **两级皮肤设置**：`Skin::ReadSkin` 首轮把皮肤 `.ini` 中的窗口选项（WindowX/Y、AlwaysOnTop、ClickThrough、AlphaValue…）写成 `Rainmeter.ini` 中的 `Default*`，随后从 `Rainmeter.ini` 的 `[folder]` 节读取覆盖值（`Skin.cpp:2632-2645,2286-2422`）。即：作者默认值在皮肤 ini，用户覆盖值在 `Rainmeter.ini`，二者都参与运行时。
- **变量**：`[Variables]` 支持 `#Var#`，还有内建 `#@#`（@Resources）、`#CURRENTPATH#/#CURRENTCONFIG#/#CURRENTFILE#/#CURRENTSECTION#` 等、section 变量 `[Measure]`、新式 `[#Var]`；读取时按 `ReplaceVariables`/`ReplaceMeasures` 展开（`ConfigParser.cpp:205-242,1228-1266`）。`GetVariable` 优先级：内建 > 当前配置 > 显示器变量 > 用户变量（`ConfigParser.cpp:177-203`）。
- **继承**：`@Inherit`（Meter 额外支持 `MeterStyle`）是按 `|` 列的 section 链，先查本节，再从链尾向前找；`GetInheritableOptionReader` 负责（`ConfigParser.cpp:77-97,1212-1226`）。这是作者复用样式的主要手段；`illustro` 的 `[styleTitle]` 等示例见 `Build/Skins/illustro/Clock/Clock.ini:53-106`。
- **皮肤版本门槛**：`SyntaxVersion>2` 要求 5.1、`AppVersion` 高于当前版本会拒绝加载（`Skin.cpp:2623-2630,2669-2676`）；生成器需写对版本字段。
- **布局 Layout**：`Layouts\<name>\Rainmeter.ini` 本质是**保存时刻的 `Rainmeter.ini` 副本**（可带 `Wallpaper.bmp`）；`ScanForLayouts` 只看目录；保存时直接复制 ini、可选剔除 `Active=0` 节与复制当前壁纸；加载时备份现 ini 为 `@Backup`、复制 layout 覆盖、保留 SkinPath/ConfigEditor/HardwareAcceleration 等固定全局键、恢复壁纸、删除全部 Skin 后按新 ini 重新激活（`Rainmeter.cpp:1538-1573,1860-1930`；`DialogManage.cpp:1891-1985`）。因此 **layout ≈ 用户当前运行状态快照，不是可移植主题描述**。
- 位置/尺寸/贴边/拖拽/缩放等窗口选项也持久化在 `Rainmeter.ini`；Skin 处于选择模式/延迟写选项时，写回被推迟到 `TIMER_WRITE_OPTIONS`（10 s）（`Skin.cpp:2424-2560` 附近）。"布局/变量"没有独立模型：布局是全局快照，变量是每皮肤局部，跨皮肤共享要靠 root config 的 `@Resources` + include 约定。

## 3. 图形绘制与插件体系；可信边界

### 3.1 Direct2D / GPU 与呈现

- `Canvas::Initialize` 建单线程 `ID2D1Factory1`、`IDWriteFactory1`（注册自定义字体集合加载器）、WIC；`AttachDevice` 按 `HardwareAcceleration` 选择 `D3D_DRIVER_TYPE_HARDWARE`，失败回退 `WARP`；再建 D2D Device/Context（优先多线程优化）（`Canvas.cpp:62-87,94-167,169-186`）。
- 每 Skin 一个 `ID2D1DeviceContext5` + `IDXGISwapChain1`（`CreateSwapChainForHwnd`，BGRA8、1 buffer、`DXGI_SWAP_CHAIN_FLAG_GDI_COMPATIBLE`、alpha ignore），`SetMaximumFrameLatency(1)`；允许 GDI 互操作以便 `UpdateLayeredWindow` 提交（`Canvas.cpp:19-32,242-273`；`Skin.cpp:3324-3343`）。每窗口有独立上下文/交换链，多 Skin = 多套 GPU 资源。
- `DComposition` 设备只在 `Measure=Mouse` 的点击捕获覆盖窗中使用（`ClickCapture.cpp:171-172`）；`Blur` 走 `DwmEnableBlurBehindWindow`（`Skin.cpp:5018-5035`）。
- 设备丢失：`EndDraw` 遇 `D2DERR_RECREATE_TARGET` 调回调；Rainmeter 5 秒后重试 `AttachDevice`，重建所有 Skin 的 canvas context 并重绘（`Canvas.cpp:339-354`；`Rainmeter.cpp:824-873`）。
- 图像共享缓存 `ImageCachePool`（key 含路径/文件大小/mtime/crop/rotate/flip/灰度/ColorMatrix 等），避免重复解码；设备丢失时失效（`ImageCache.h:45-58,110-130`；`Rainmeter.cpp:846`）。

### 3.2 插件 API 与 DLL 加载

- `Measure=Plugin`，`Plugin=Name`：先查程序目录 `Plugins\`，再查设置目录 `Plugins\`；补 `.dll`；`System::RmLoadLibrary` 清空当前目录搜索路径后 `LoadLibrary`；`GetProcAddress` 取 `Initialize/Reload/Update/GetString/ExecuteBang/Finalize/HandleSkinSettingChange`，并保留旧 API（`PluginAPI` 实例 ID 风格）兼容分支（`MeasurePlugin.cpp:93-190`；`MeasurePlugin.h:10-24`；`System.cpp:765-781`）。
- API 签名：新 API `Initialize(void** data, void* rm)`、`Reload(data, rm, &maxValue)`、`Update(data)->double`、`GetString(data)`、`ExecuteBang(data, cmd)`、`Finalize(data)`；旧 API 使用 `m_InstanceID`（`MeasurePlugin.h:10-24`）。
- 插件可经 `RmGet` 拿到 `RMG_SKIN`/`RMG_SKINWINDOWHANDLE`/设置文件路径等（`RainmeterAPI.h:239-258`；`Export.cpp:265-334`）；可 `RmExecute` 发任意 bang（`RainmeterAPI.h:200-218`；`Export.cpp:336-343`）；`!CommandMeasure` 的 `Plugin(...)` 形式允许调用 DLL 里任意导出函数（阻止列表只有 Initialize/Reload/Update/... 等内置 API 名），见 `MeasurePlugin.cpp:252-341`。
- 插件运行在**主 UI 线程**的 update 路径里（`Skin::Update` → `MeasurePlugin::UpdateValue`）；`RmExecute` 用 `SendMessage` 回主窗。`Export.cpp:77-85` 还专门处理“部分插件从工作线程调用导出”的情况，用 `SendMessage` 做同步，注释承认会阻塞主线程。

### 3.3 脚本与安装包

- `Measure=Script`：每个实例一个 Lua state，`luaL_openlibs` 打开全部标准库（含 `os`、`io`、`package` 等），注册 Rainmeter 绑定；UTF BOM 脚本支持 UTF-8/UTF-16LE；`lua_pcall` 执行 `Initialize/Update`（`LuaScript.cpp:27-150`；`MeasureScript.cpp:77-160`）。
- `.rmskin/.zip` 安装器：支持新格式 `RMSKIN.ini` 与旧 `Rainstaller.cfg`；把 `Skins/` 解到皮肤目录、`Layouts/` 解到 `Layouts/`、`Plugins/<arch>/*.dll` 解到用户 `Plugins/`、`Addons/`、字体等；`/Packager` 进入打包 UI（`DialogInstall.cpp:744-839,1029-1051`；`SkinInstaller.cpp:162-187`；`DialogPackage.cpp:41-46`）。解包代码未见对 `..` 条目或包内 DLL 的签名校验（本文未做完整安全审计）。
- Lua 用 LuaJIT（`ThirdParty_LuaJIT`，Makefile 工程）；PCRE 用于 `RegExpSubstitute` 等；TagLib 用于 NowPlaying 元数据；zlib/minizip 用于安装器。

### 3.4 信任边界与风险（源码证据）

- **皮肤 ≈ 任意代码执行**：MouseAction/bang 通过 `CommandHandler::ExecuteCommand` 最终 `RunFile` → `ShellExecuteEx` 启动程序/文件（`CommandHandler.cpp:484-507,548-577`）；`!WriteKeyValue` 只允许皮肤目录/设置目录内且拒绝 `..`（`CommandHandler.cpp:974-987`），但这不能阻止其他路径/程序启动。
- `Measure=RunCommand` 自己 `CreateProcess` 并读管道（`MeasureRunCommand.cpp:304-319`）；`WebParser` 支持 `IgnoreCertName/IgnoreCertDate` 等显式放松 TLS 的参数（`MeasureWebParser.cpp:453-460`）；Lua 有完整标准库（`LuaScript.cpp:49`）；插件是无约束进程内原生 DLL（`MeasurePlugin.cpp:113-189`）。
- **未发现**：插件 DLL 签名/哈希校验；皮肤包 `.rmskin` 的签名校验或插件白名单。`Library` 中 `WinVerifyTrust` 只出现在自动更新安装包的校验里（`Library/UpdateCheck.cpp:436-449`）。因此 `.rmskin` 和第三方插件必须当作不可信代码。
- 结论：内嵌/集成的产品若允许第三方皮肤/插件，必须自建**签名/审核/能力白名单**（最好只允许受限元数据/内置 Measure），不能依赖 Rainmeter 现有边界。另注意 `!SetClip/SendKey/SetWallpaper` 等系统副作用 bang（`CommandHandler.cpp:1299-1314`）。

## 4. 内嵌/改造：需要的库、独立性与成本

### 4.1 最小依赖集合

- 想复用"完整 Rainmeter 引擎"，至少要带：`Library` + `Common` + `ThirdParty_Fmt` + `Library_Taglib` + `ThirdParty_Zlib` + `ThirdParty_LuaJIT` + `ThirdParty_PCRE`，再加构建生成的 `Languages/*.rmlang`（源在 `Language/*.ini`；启动时从 `m_Path + "Languages\\"` 加载，`Rainmeter.cpp:390-395`；`Library.vcxproj:332-334`）以及运行所需的 `Skins/`、`Plugins/`、`Layouts/` 目录约定。`Application` 只是薄启动器，可替换；`SkinInstaller` 若不需要安装/打包可不带，但 `Library` 已经把它编进去了。
- 系统/运行要求：Windows 10 1903+；VS 2026 `v145`/C++20；COM STA（`Rainmeter` 构造里 `CoInitializeEx(COINIT_APARTMENTTHREADED...)`，`Rainmeter.cpp:176-181`）；一个持续泵消息的 UI 线程。

### 4.2 为什么不能当"库"直接用

- **没有公共引擎 API**：`Library/Exports.def` 只导出插件 API（`Rm*` 等）、`RainmeterMain @1 NONAME`、`SkinInstallerMain @8 NONAME`、`GetLanguageString @9 NONAME`。`RainmeterMain` 会跑完整的 `Initialize` + 阻塞 `MessagePump` + `Finalize`（`Rainmeter.cpp:52-149`），不是可重入的引擎对象；`Rainmeter` 构造/赋值私有且为进程单例（`Rainmeter.h:58,211-216`；`Rainmeter.cpp:197-201`）。
- **强全局状态**：`GetRainmeter()` 约 463 处/43 文件（粗计数），连 `ConfigParser`（9 处 `GetRainmeter()`）都要读皮肤路径/程序路径/日志/语言（`ConfigParser.cpp:223-228,1646`）；`m_CurrentParser` 是全局"当前解析上下文"（`Rainmeter.h:70-71,306`；`Skin.cpp:482,552`）。此外有 `WindowOcclusionTracker` 全局集合与 timer（`WindowOcclusionTracker.cpp:15-26`）、`System` 的静态窗口/状态（`System.cpp:42-48`）、`Canvas` 的静态 D3D/D2D 设备与回调（`Canvas.h:230-245`）、`ImageCachePool` 单例、`Skin::c_InstanceCount/c_IsInSelectionMode/c_MouseInputWindow`（`Skin.cpp:64-66`）、`GameMode` 单例、语言单例等。
- **窗口/主循环假设**：所有 Skin 窗口在主线程创建；`Skin` 自己注册/注销 `RainmeterMeterWindow` 类（`Skin.cpp:177-188,202-207`）；控制窗类名/标题固定（`Rainmeter.h:31-32`），bang 投递靠 `FindWindow`（`Rainmeter.cpp:90-113`）；`System` 自己创建 `RainmeterSystem` 隐藏窗和定时器（`System.cpp:52-118`）。`Rainmeter.exe` 还要求自身文件名就是 `Rainmeter.exe`（`Application.cpp:139-145`）；`Initialize` 用 `GetModuleHandle("Rainmeter")` 取模块路径作为 `m_Path`（`Rainmeter.cpp:211-222`）。嵌入宿主 EXE 时这些假设都要改。
- **单实例**：mutex 名 = `Rainmeter<MD5(ini 路径大写)>`，所以"不同 ini 路径"可并存；但控制窗类名/标题固定，`FindWindow` 在多实例下不区分实例（`Rainmeter.cpp:664-705` vs `:90-113`）。默认 ini 路径还会落到 `%APPDATA%\Rainmeter\Rainmeter.ini`（`Rainmeter.cpp:249-261`）。
- **插件二进制兼容**：插件导入库按 `Rainmeter.dll` 的导出符号链接（`Exports.def:3-5`；`RainmeterAPI.h:11` 为 `dllimport`）；若把库改名/嵌进宿主 EXE，既有插件二进制失效，需要同步改插件。这是"fork 整应用"相对"抽库"的明显优势。
- **副作用**：启动/运行会接管托盘、注册 .rmskin 关联、更新检查、写 ini/data/stats/log，`!LoadLayout` 会 `SPI_SETDESKWALLPAPER` 改壁纸，`DesktopWorkArea` 可改工作区（`Rainmeter.cpp:1630-1779,1912-1916,350-353`）。在宿主中需关闭这些行为或明确接管。
- `Common/Gfx` 未引用 `GetRainmeter`，依赖 `Common` 的字符串/路径/DPI/WIC，作为**低层 D2D 画布**可剥离；但它提供的是立即模式绘制原语，不含 Measure/Meter、配置、定时器、布局，拿它等于自己写主题引擎主体；`ConfigParser` 也带 `GetRainmeter` 依赖，不能原样拿走（`MathParser` 在 `Common` 中，无此依赖）。

### 4.3 路线与成本判断

| 路线 | 做法 | 可行性与成本 |
|---|---|---|
| A. Fork 整个应用（推荐起点） | 保留 `Rainmeter.exe + Rainmeter.dll`（同一进程）整套应用，改 UI/配置/策略，或仅把 Rainmeter 当渲染后端 | 构建链现成（VS 2026/C++20）；插件/皮肤生态兼容；成本集中在产品壳改造、GPL 履约与上游同步。要改默认行为/禁用功能需改 Library 多处 |
| B. 抽 `Gfx`（+ 部分 Common）自建引擎 | 取 `Canvas/Bitmap/Text/SVG/Shape` 与工具集，自写 Measure/Meter/布局/计时 | `Gfx` 规模约 30 文件，无单例耦合；但皮肤解析、布局、变量、bang、插件 API 都得重做，且要遵守 GPL。工作量接近新建引擎 |
| C. 抽 `Library` 当嵌入库 | 去单例、注入宿主窗口/消息循环/路径/日志，替换托盘/对话框/更新/GameMode 等 | 耦合面极大（460+ 处单例访问、各层 `GetRainmeter`、窗口类/模块名/消息循环假设）；插件兼容需保留 `Rainmeter.dll`；除非做长期大改，不建议 |
| D. 进程级轻集成 | 仍运行 Rainmeter，宿主写 ini/layout、发命令行/bang（`!LoadLayout`、`!ActivateConfig`、`!SetOption`、`WM_COPYDATA`）或输出插件桥接数据 | 改动最小、风险最低；缺点是 UI 是 Rainmeter 的、性能受其调度与全窗重绘约束、用户体验难完全统一 |

- 若目标是"统一主题包 + 创作者便捷 + 高性能"，A/D 组合最现实：fork 后以我们的 manifest 生成皮肤/layout，并保留一个受控插件/桥接层；B 只在必须自绘 UI/需要完全自有主题模型时考虑。C 不建议作为一期目标。
- 许可：`README.md:1` 明示 GPLv2，`LICENSE:1-2` 为 GPLv2 文本；fork/衍生分发需评估源码开放与许可证兼容；需法务确认，不是工程判断能替代的。

## 5. 性能相关的架构事实（代码可见部分）

- **更新频率**：每 Skin 默认 `Update=1000` ms；可由 `[Rainmeter] Update=` 或公式覆盖（`Skin.cpp:57,2580-2581`）；`!SetUpdate` 可运行时改；`Update=-1` 不装 timer；`DefaultUpdateDivider` + 每节 `UpdateDivider` 控制节流（`Skin.cpp:1234-1241,2741`；`Section.cpp:30-60`）。窗口 timer 用 `SetTimer`（Windows 普通 WM_TIMER，非高精度/非 vsync；实际误差本文未测——推断）。`Skin::m_UpdateCounter` 记录本 Skin 的 tick；节流用每节自己的 `m_UpdateCounter/m_UpdateDivider`。
- **Redraw 条件**：只在有 Meter 值变化/尺寸变化/refresh/RDP 允许时触发；否则整 tick 只有测量/属性计算，无绘制（`Skin.cpp:3571-3601`）。重绘是整窗且经过 GDI 互操作的 `UpdateLayeredWindow`，成本随像素面积/像素密度线性上升（代码推断，未实测）。
- **动态变量代价**：`DynamicVariables=1` 的 Measure/Meter 会周期重读选项并重算变量（`Skin.cpp:3485-3486,3504-3508`）——作者放大此开关要付费。
- **隐藏/遮挡**：`WindowOcclusionTracker` 以 16 ms（一般）/100 ms（拖拽中）定时器重新计算遮挡，隐藏或完全被遮时 `Redraw()` 直接记 `m_HasPendingRedraw` 并返回；恢复可见时补 `Update()`/`Redraw()` 并触发 `OnVisibilityChangeAction`（`WindowOcclusionTracker.cpp:12-13,219-231`；`Skin.cpp:3130-3138,4485-4507`）。**默认 `m_InvisibleUpdate=-1`，遮挡时测量仍照常更新**；只有作者写 `Update=1000|Invisible5000` 这类值（按 `Skin.cpp:2585-2593` 解析）才跳过测量更新（`Skin.cpp:3527-3543`）。`!ForceEnableVisibleMode` 可关闭遮挡跟踪（`Skin.cpp:1243-1245`）。
- **RDP/全屏**：`DisableRDP=1` 且远程会话时 `IsRedrawable()==false`，跳过 Redraw（`Rainmeter.h:155-156`；`Skin.cpp:3595-3600`）。**没有默认的全屏自动隐藏**；GameMode 可选用 `SHQueryUserNotificationState()==QUNS_RUNNING_D3D_FULL_SCREEN` 或进程列表触发，每 500 ms 轮询一次，默认关闭，触发时卸载全部皮肤或切 layout（`GameMode.cpp:28-29,58-102,250-254,386-446`）。`OnHover` 隐藏走 fade→`ShowWindow(SW_HIDE)`，进入 Hidden 后 Redraw 停、Update 默认继续（`Skin.cpp:3697-3725`；`Skin.cpp:3132-3135,3527-3543`）。
- **全局轮询/后台**：`System` 常驻 250 ms “显示桌面”轮询；鼠标轮询 500 ms 仅在有需求时开启并在空闲时 kill（`System.cpp:34-40,117,637-661`）；遮挡跟踪如上；网络统计 timer 120 s（`Rainmeter.cpp:45,875-883`）；GameMode 500 ms（仅启用时）；Lua/Ping/WebParser/FileView/RunCommand/ActionTimer 等可在工作线程执行，完成后 `PostMessage` 回主窗（`AsyncTask.cpp:13-27`；`MeasurePing.cpp`、`MeasureFileView.cpp`、`MeasureRunCommand.cpp:242+`、`Net.cpp:57,103`）。插件 `Update` 仍在主线程，慢插件会卡 UI。
- **GPU**：D3D11 硬件/软件（WARP）渲染，D2D1 设备上下文；`SetMaximumFrameLatency(1)`、1 缓冲；每 Skin 独立 swapchain（`Canvas.cpp:19-32,251-253,260`）。硬件加速是 ini 选项且**本快照默认 0**（`Rainmeter.cpp:280`），默认走 WARP；启用后才尝试 `D3D_DRIVER_TYPE_HARDWARE`（`Canvas.cpp:141-155`）。没有常驻动画循环/垂直同步等待；动画帧由 `BitmapTransitionFrames` + 独立 `TIMER_TRANSITION`（默认 100 ms）或 ActionTimer/Lua 驱动（`Skin.cpp:57-61,3458-3471,3670-3694`；`MeterBitmap.cpp:203-227,329-355`）。
- **可能的热点（静态观察）**：Skin 数量多→每 Skin 一个窗口/swapchain/timer；全窗重绘；Skin 级 `OnUpdateAction` 每 tick 执行；遮挡跟踪的定时器本身（16–100 ms 间隔，即使无 Redraw）；工作线程任务的完成消息；WebParser 网络/正则；字体/位图加载缓存（`ImageCache` 有共享缓存）；插件原生代码在主线程。以上均为架构推断，未做 profiling。

## 6. 作者/皮肤创作入口、配置负担与统一主题模型建议

- **创作入口**：本质是“文件夹 + 文本 `.ini`（+ 可选 `@Include` `.inc`、图片/字体、Lua）”；编辑用外部编辑器（`ConfigEditor` 默认取 `.ini` 关联程序，否则 Notepad；`Rainmeter.cpp:1670-1678`），改完手动 `!Refresh`/UI Refresh（`Skin.cpp:1216-1219,6205-6209`）；目录监视只监听文件名/目录变化（不含 `LAST_WRITE`），且只更新皮肤注册表，**没有保存即自动重载**（`SkinRegistry.cpp:165-205`；“未发现”为 grep 结果）。另有 `SkinInstaller.exe /Packager` GUI 打包 `.rmskin`（`SkinInstaller.cpp:180-187`）与独立的 `RainLexer` 语法高亮插件（Notepad++ 插件，`RainLexer/RainLexer/Plugin.cpp:3-7`）。
- **配置负担样例**：`illustro/Clock/Clock.ini`（138 行）包含 `[Rainmeter]` 外观/更新、`[Metadata]`、`[Variables]` 字体颜色、Time Measure、共享 `[style*]` 样式、若干 String/Image Meter（绝对/相对坐标 `X/Y`、`W/H`、`Text=%1`）。`System.ini` 的 Measure 用 `UpdateDivider=20`（20 s）节流（`Build/Skins/illustro/System/System.ini:32-48`）。作者要懂：`#Var#`/`[Measure]`/`%1` 三类替换、样式继承、相对坐标（`r`/`R`）、DPI/缩放、每节 divider、`OnRefreshAction`/`OnUpdateAction`/mouse 行为、`.ini` 两处覆盖（皮肤默认 vs 用户 `Rainmeter.ini`）、AppVersion/SyntaxVersion、资源路径与 `@Resources`、打包组件分类。无类型校验/schema；错误多为日志 `LogErrorF`（例如 `Measure.cpp:868`、`ConfigParser.cpp:1327`）。
- **对统一主题模型的具体建议**：
  1. **真源放我们自己的类型化 manifest/IR**（组件 id、设计 token、布局约束、交互、数据源、能力声明）。`Rainmeter.ini`/Layout 只当**编译产物/运行态快照**，不反向同步为用户编辑源；用户改位置等可在导入/应用时显式映射，或仅在“导出”时读取。
  2. **组件粒度映射**：一个桌面 widget ≈ 一个 Skin 文件夹（独立窗口、独立更新、独立 ini）；跨 widget 共享 token 用 root config 的 `@Resources` + `@Include` 生成，避免运行时重复；不要把多个 widget 塞进一个 Skin 再靠相对坐标拼（会失去独立更新/隐藏/点击边界）。
  3. **编译输出**：生成 `Skins/<root>/<widget>/*.ini`、`@Resources`（字体/图片/共享 `.inc`）、`Layouts/<theme>/Rainmeter.ini`（仅 Active/位置/ZPos 等）与壁纸引用；解析器按 section 顺序创建对象，再按固定顺序初始化（先读 Measure 选项 → Meter 初始化 → Measure 初始化），`@Include` 插入位置会影响该顺序，生成时应保持稳定 id/顺序。
  4. **桥接数据**：优先内置 Measure（Time/CPU/Net/WebParser…）；动态内容用受控的 `Measure=Plugin` 适配器或 ActionTimer/Script，插件版本与签名由我们控制；不要直接暴露上游 `Plugin`/`RunCommand`/`Script` 给不可信作者，需在 fork 的策略层禁用并加 allowlist（源码无此能力）。
  5. **性能映射**：默认 `Update` 按组件静态/动态分级（静态 1000 ms 或更长、可用 `UpdateDivider`；动态用 `Update=<ms>|Invisible<ms>` 允许遮挡降频）；避免每个 widget 常驻高频；避免 `DynamicVariables=1`；如果 theme 必须控 GPU/刷新率，需要在 fork 里加全局节流/暂停接口（`ForceEnableVisibleMode` 反义、自定义 tick 调度），现状只能逐 Skin 调。
  6. **安全策略**：普通主题包只允许数据元与受限资源；插件/脚本/可执行 bang 走签名审核或必须由我们编译；把 `.rmskin` 当代码分发而非“素材包”。
  7. **编辑体验**：上游没有保存即重载/预览/撤销；若要“创作者便捷”，fork 里补文件监视触发 `!Refresh`、错误面板与预览窗口，或在我们宿主里做实时预览，再导出 Rainmeter 皮肤（可能比改造 Rainmeter 编辑器便宜）。

## 7. 未验证点 / 局限

- 未构建、未运行、未做性能/内存/GPU 实测；§5 中“成本随像素面积上升”“WM_TIMER 误差”等是代码结构+Windows 常识的推断，不是测量结论。
- “无签名校验/无沙箱/无 `..` 过滤”来自对本快照的定点 grep 与关键文件阅读，不是完整安全审计；`DialogInstall` 的条目校验、RMSKIN 清单解析细节仍有未读路径，不能据此断言存在可复现漏洞。
- 未审全部 247 个 Library 源文件（重点读了入口、Skin/Measure/Meter 基类与工厂、ConfigParser、Canvas、插件、Lua、安装器、命令、GameMode、System、遮挡跟踪等）；各具体 Measure 的线程/定时器行为未逐一核。
- 第三方组件（TagLib、LuaJIT、PCRE、Brotli 等）许可证需逐项审计；`Brotli` 工程在主程序中的用途未查明（Library/Application 未引用）。
- `Rainmeter` 版本字段在该浅克隆中为占位（`Version.h:2-8`），实际发布版本号以构建/上游为准；快照很新（2026-12-22），接口与行为可能变化。
- GPLv2 对“我们产品”的具体约束、是否需要开源宿主等，需法务意见；本报告不作法律结论。

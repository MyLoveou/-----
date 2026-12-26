# 桌宠源码选型：VPet 与 BongoCat

- 范围：只读源码，不构建、不运行、不改产品代码或系统设置；本次唯一写入是本报告。
- VPet：`dfd3f9f277fdde040f467b147d9f6f6f5e851f41`（2026-12-26，main）。sparse checkout 含 Core、Windows.Interface、Tool 与根文档；宿主 `VPet-Simulator.Windows` 的接线来自同一 commit 的 git 对象（`git show`，未检出、未编译）。
- BongoCat：`47a73ed1765b13fdd674ec356d51b5b16a6b5a5b`（v2.4.1，2026-10-28，master），工作树干净。
- 引用约定：`V/`=`../upstream/VPet/`，`B/`=`../upstream/BongoCat/`；`C/`=`V/VPet-Simulator.Core/`，`I/`=`V/VPet-Simulator.Windows.Interface/`，`W/`=`V/VPet-Simulator.Windows/`，`BC/`=`B/crates/`。正文以源码事实为主；§5.3、§6.1 属选型判断，未验证项见 §7。

## 0. 结论速览

1. **VPet 是“可嵌入 WPF 的完整桌宠应用核”，不是干净引擎。** 动画/状态/主题/模组齐全，但经济、工作、聊天、工具栏与 WPF 全局资源深耦合；适合做 **WPF 宿主的 fork 基座**，不建议整包 NuGet 当纯库。
2. **只取行为/动画/状态机时，取 Graph 全链 + `MainDisplay` 显示编排 + `IGraph`/`IGraphConvert` 等接口；经济、工作、工具栏、聊天、商店必须剔除或重写。** `Main` 构造时无条件装配三套 UI，没有 headless 入口。
3. **BongoCat 当前 commit 已不是 Tauri 应用。** 它是 Rust 2024 + GPUI 设置界面 + 原生 D3D11/Metal 桌宠窗口；工作树无 Tauri 配置、`package.json`、WebView 或 JS。旧 `pre-refactor-tauri` 分支未克隆，旧版 Tauri 配置不可考。
4. **BongoCat 的输入、模型、回放层拆得干净，适合复用“输入可靠性 + 模型包管线”；但 Live2D 渲染/运行时要带闭源 Cubism Core。** 仓库自己把 Live2D 再分发列为发布阻塞，且不提供可嵌入库 ABI，宜作独立 Rust 运行时/伴随进程，而非 WPF 控件。
5. **主题化优先看 VPet，动作响应与性能架构优先看 BongoCat；两者不是同一层面的替代品。** 若“主题包”要求全局换肤与低门槛二创，VPet 调色板/图片/字体主题更贴题；若“桌宠就是 Live2D 模型 + 键鼠反馈”，BongoCat 更合适。

## 1. VPet：项目关系与嵌入方式

### 1.1 解决方案与构建关系

| 项目 | 目标/形态 | 关系与作用 |
|---|---|---|
| VPet-Simulator.Core | `net8.0-windows7.0` 类库；WPF + WinForms | 桌宠核心控件、图形/状态/存档接口（`C/VPet-Simulator.Core.csproj:3-8`）。 |
| VPet-Simulator.Windows.Interface | `net8.0-windows` 库 | 引用 Core；放 `IMainWindow`、`MainPlugin`、MOD 值对象、主题/资源类型（`I/VPet-Simulator.Windows.Interface.csproj:3-4,17`）。 |
| VPet-Simulator.Windows | `net10.0-windows7.0` WinExe | 真正宿主；同时引用 Core 与 Interface；窗体、输入、主题加载、MOD 加载都在此（`W/VPet-Simulator.Windows.csproj:3-4,276-277`）。 |
| VPet-Simulator.Tool | `net48` 控制台 Exe | 单功能小工具，不是 MOD 编辑器；只做动画去重与重命名（`V/VPet-Simulator.Tool/VPet-Simulator.Tool.csproj:3-4`；`Program.cs:9-25,58-87`）。 |
| VPet.Solution | sln 中独立项目 | 本轮范围未覆盖；不是桌宠 Core 嵌入链的必需项。 |

- sln 同时列出以上五个项目（`V/VPet.sln:6-20`）。Core 的第三方依赖有 LinePutScript、Panuon WPF/UI、SkiaSharp（`C/VPet-Simulator.Core.csproj:27-32`），会随内核进入依赖图。
- `README` 自称“可内置到任何 WPF 应用程序”并提供 NuGet；这是官方定位，不等于 API 已解耦（`V/README.md:5-9,88-112`）。

### 1.2 入口不是 Main，而是 WPF 控件

- Core **没有 `Window`/`Main()` 入口**；入口是 `public partial class Main : ContentControlX, IDisposable`（`C/Display/Main.xaml.cs:18`）。根部 `Viewbox` 包 500×500 `Grid`，宿主按窗口缩放（`C/Display/Main.xaml:1,16-35`）。宿主把 `Main` 放进 `DisplayGrid.Child`，窗体为透明无边框 `WindowX`（`W/MainWindow.xaml:13-19`；`W/MainWindow.cs:2337`）。
- 宿主初始化可作模板：实现 `IController` 赋给 `Core.Controller`（`W/MainWindow.cs:1707-1708`）；设 `Core.Save`；`Core.Graph = petloader.Graph(Set.Resolution, Dispatcher)`；`new Main(Core)`；`Load_0_BaseConsole()`、`Load_2_TouchEvent()`、`Load_2_WaitGraph(...)`；读档后 `Load_3_BindingTimer()`、`Load_4_Start()`（`W/MainWindow.cs:1920-1929,2061-2064`）。Core 的 `LoadALL` 把 `BaseConsole→Start` 五步串起（`C/Display/Main.xaml.cs:178-185`）。
- 最小嵌入伪代码（省略异常）：
  ```csharp
  var core = new GameCore { Controller = hostController, Save = hostSave };
  core.Graph = new PetLoader(lpsDocument, petDirectory).Graph(1000, Dispatcher);
  var main = new Main(core);
  hostDecorator.Child = main;
  main.LoadALL(waitCountCallback);   // 或像官方宿主那样拆为各 Load_* 步
  ```
- `GameCore` 只装 `Controller`、`TouchEvent`、`Graph`、`Save`（`C/Handle/GameCore.cs:10-28`）。必须自实现 `IController`（移动、四边距离、缩放、长按阈值、ShowPanel、EnableFunction、InteractionCycle 等，`C/Handle/IController.cs:6-89`）与 `IGameSave`（金钱/体力/心情/Health/Likability、`Mode`、`CalMode()` 等，`C/Handle/IGameSave.cs:8-172`）。

### 1.3 耦合与全局状态（决定能不能只取内核）

- **构造即依赖控制器**：`Main(GameCore)` 直接读 `core.Controller!.EnableFunction`，Controller 必须非空；若为 false 会把 `Core.Save.Mode` 写为 `NoFunctionMOD`（`C/Display/Main.xaml.cs:150-169`）。
- **构造即装配三套 UI**：`Load_0_BaseConsole()` 无条件创建 `WorkTimer`、`ToolBar`、`MessageBar` 并加入 `UIGrid`（`C/Display/Main.xaml.cs:56-70`）。即使 `EnableFunction=false` 能绕过经济结算，也绕不开控件构造；`ToolBar` 内还有工作列表、设置、换装、商店菜单（`C/Display/ToolBar.xaml.cs:27-43,183-281`）。
- **WPF 资源是应用级单例**：`Function.ResourcesBrush()` 直接读 `Application.Current.Resources`（`C/Handle/Function.cs:30-33`）；宿主把整个资源字典赋给 `Main.Resources` 及其子栏（`W/MainWindow.cs:2065-2072`）；主题加载也直接改该全局字典（`W/MainWindow.cs:56-104`）。多实例、多主题并存或只替换桌宠资源都会受影响。
- **静态/全局设施**：`Function.Rnd` 静态随机源（`C/Handle/Function.cs:24`）；`GraphCore.CachePath` 固定在程序集目录 `cache`，`SpriteSheetBuildLocks` 为静态并发字典（`C/Graph/GraphCore.cs:56-60`）；`PetLoader.IGraphConvert` 为静态注册表（`C/Handle/PetLoader.cs:63-69`）；无 DI 容器。
- **计时/线程模型依赖 Dispatcher**：`EventTimer` 是 15 秒 `System.Timers.Timer`，动画用后台 Task + `Thread.Sleep`，显示更新走 `Dispatcher.Invoke`；宿主必须保证 WPF Dispatcher 存活并正确 Dispose（`C/Display/MainLogic.cs:33-39`；`C/Display/MainDisplay.cs:600-621`；`C/Display/Main.xaml.cs:456-487`）。

## 2. VPet：动画、计时/状态、主题与 MOD

### 2.1 状态循环与动作选择

- **两套状态不可混为一谈**：`WorkingState` 是行为大状态 `Nomal/Work/Sleep/Travel/Empty`（`C/Display/MainLogic.cs:684-711`）；`IGameSave.ModeType` 是四档情绪 `Happy/Nomal/PoorCondition/Ill`，用于选图（`C/Handle/IGameSave.cs:141-159`）。
- 默认 `EventTimer` 每 15 秒：先抛 `TimeHandle`；启用功能时执行 `FunctionSpend(0.05)`（饮食、体力、健康、好感、经验、自动切情绪动画）；否则每 tick 把 Mode 写回 `NoFunctionMOD`；再抛 `TimeUIHandle`（`C/Display/MainLogic.cs:517-534`）。
- 闲置时按 `InteractionCycle` 与累计 `CountNomal` 做概率选择：移动(0-2)、Idel(3-5)、StateONE(6)、Sleep(7)、自定义交互(8-10)；`DisplayMove`/`DisplayIdel` 等实际是可替换委托（`C/Display/MainLogic.cs:536-580`；`C/Display/MainDisplay.cs:50-101`）。
- 交互入口是 `Main` 鼠标事件：右键开关工具栏，左键点击/长按遍历 `TouchEvent`，拖拽由 `IController.MoveWindows` 落地；鼠标来回划动还可触发摸头/摸身（`C/Display/Main.xaml.cs:314-342,353-443,498-577`）。触区由 `GraphConfig` 的 `touchhead/touchbody/touchraised/raisepoint` 定义（`C/Graph/GraphCore.cs:312-351`）。
- 动画按 Start→Loop→End 驱动；类型有 `Raised_*`、`Default`、`Touch_*`、`Idel`、`Sleep`、`Say`、`StateONE/StateTWO`、`StartUP/Shutdown`、`Work`、`Switch_*`、`SideHide_*` 等（`C/Graph/GraphInfo.cs:158-253`）；`ModeType` 找不到精确图时向相邻档位回退（`C/Graph/GraphCore.cs:130-169`）。这不是独立可序列化状态图；状态机由 `MainDisplay` 方法与回调链实现。

### 2.2 动画/渲染管线

- 图形按目录递归加载：`info.lps` 指定类型/路径，否则单 PNG 为 `Picture`、多 PNG 为 `PNGAnimation`（`C/Handle/PetLoader.cs:76-130`）。`PetLoader.IGraphConvert` 内置 `pnganimation/apnganimation/picture/foodanimation`，且是公开可扩展字典（`C/Handle/PetLoader.cs:59-69`）。
- PNG 序列帧从文件名取时长：`..._序号_毫秒.png` 最后一个 `_` 后的整数即每帧毫秒；`info.lps` 的 `graph/animat/mode` 可覆盖推断，`loop` 由加载器读取，`path` 可指向子目录（`C/Graph/PNGAnimation.cs:106,208-215`；`C/Graph/GraphInfo.cs:49-152`；`C/Graph/APNGAnimation.cs:96`）。示例见 `W/mod/0000_core/pet/vup/Eat/Nomal/info.lps:1-3`。
- `PNGAnimation` 用 SkiaSharp 把多帧横向拼成精灵图，落盘 `cache`，再用 WPF `CroppedBitmap` 逐帧显示；帧循环 `Thread.Sleep(frame.Time)`，每帧 `Dispatcher.Invoke` 换 `Image.Source`（`C/Graph/PNGAnimation.cs:142-200,208-217,260-295`）。
- APNG 是自写 chunk 解析/合成器：重建帧为横向精灵图，时长取 `fcTL` 的 delay；单张宽限制 60000px，逐帧休眠（`C/Graph/APNGAnimation.cs:101-160,373-378,467-499`）。
- APNG/PNG 实现 `IGraph.Run/Stop/SetContinue/IsReady/IsFail`（`C/Graph/IGraph.cs:10-99`）。`Main` 在 `PetGrid`/`PetGrid2` 间交替，隐藏旧层并清 Image.Source/缓存，避免叠帧闪烁（`C/Display/MainDisplay.cs:545-621,700-709`）。`FoodAnimation` 提供前中后夹层，可复用为叠加动画，但不必带入食物系统（`C/Graph/FoodAnimation.cs`）。
- 资源路径/命名是隐式协议：类型和状态可由目录名推断，帧时间由文件名推断；创作者改错命名就会缺图/错档。`FindGraph` 失败会宽松回退，`Main.Display` 无图会重试 Default 并最终停用模块（`C/Graph/GraphCore.cs:130-169`；`C/Display/MainDisplay.cs:545-567`）。

### 2.3 性能相关事实（不是基准结论）

- `PetLoader.Graph()` 先遍历**所有角色 path 下每个目录**；每个 `IGraph` 构造即 `Task.Run(startup)`，互相竞争线程与磁盘；`WaitGraph` 轮询所有图直到 ready/fail（`C/Handle/PetLoader.cs:26-32`；`C/Graph/PNGAnimation.cs:85`；`C/Graph/APNGAnimation.cs:88`；`C/Display/Main.xaml.cs:81-110`）。
- 宿主加载提示也明说“生成缓存可能耗时比较长”（`W/MainWindow.cs:1919-1929`）。本轮对 commit 的 git tree 统计：自带 `mod/0000_core/pet/vup` 下有 **4204 个 PNG、9 个 info.lps**（`git ls-tree` 统计，非行号）；这是默认角色全量资源，而非按场景懒加载。
- 内存/缓存有上限但较粗：默认图形分辨率 1000（`C/Graph/GraphCore.cs:26-28`）；启动前按 `Environment.WorkingSet > 2000 MB` 自旋等待（`C/Graph/PNGAnimation.cs:114-120`；`C/Graph/APNGAnimation.cs:101-106`）；缓存空闲 2 分钟、每 30 秒扫全部动画（`C/Graph/GraphCore.cs:30-50`；`C/Graph/PNGAnimation.cs:425-434`）。
- 每次切换图层（新图路径）都会 `Task.Run(GC.Collect)`；每帧 `Dispatcher.Invoke`；精灵图是 `Thread.Sleep` 串行播放（`C/Display/MainDisplay.cs:600-621`；`C/Graph/PNGAnimation.cs:260-295`）。默认宿主还跑音频、统计、自动购买等后台 Timer（`W/MainWindow.cs`，未全量展开）。
- **本轮检索未在 VPet 仓的 Markdown 检出 benchmark/帧率记录，也未实机测量**；不能把它说成“已证明卡”或“已证明快”。

### 2.4 主题与资源系统

- Core 的 `Theme.xaml` 只是**默认色板**（`Primary/Secondary/DARKPrimary` 等，`C/Display/Theme.xaml:6-42`），由 `ResourceStyle.xaml` 与 `ToolBar.xaml` 合并（`I/ResourceStyle.xaml:6-9`；`C/Display/ToolBar.xaml:10-14`）；它不是主题包管理器。
- 真正的主题数据模型在 Interface：`Theme` = 名字 + 图片目录 + `LpsDocument ThemeColor`；`IFont` = 字体路径（`I/Theme.cs:29-44,49-82`）。`ImageResources` 是资源名→路径覆盖表，后加覆盖先加（`I/Resources.cs:19-28,114-149`）。
- `CoreMOD` 扫描 MOD 的 `theme`：读 `*.lps` 成 `Theme`，收 `theme/fonts` 的 TTF，从主题 `Image` 子目录收 PNG（`W/Function/CoreMOD.cs:209-245`）。宿主 `LoadTheme()` 把颜色逐项写入 `Application.Current.Resources`，按 Primary/Secondary/DARK 生成透明色，并切换 `ImageSources`（`W/MainWindow.cs:56-105`）。
- 主题是**可换肤的调色板 + 图片包 + 字体**，简单但全局、非命名空间化；它不覆盖动画本身，动画形象由 `pet` 目录换。创意工坊/模组是主要分发单位（`V/README.md:48-64`）。

### 2.5 MOD 加载与 ModMaker 的真实边界

- `CoreMOD` 以 `info.lps` 为入口，支持 `theme/pet/food/image/file/photo/text/lang/plugin` 目录；`pet` 可新增角色或给同名角色追加目录与 `Config.Set` 覆盖；`theme` 可覆盖主题；`text` 载入说话/物品等 LPS；`plugin` 加载 DLL（`W/Function/CoreMOD.cs:116-131,209-374`）。加载器还做前置依赖、重复名与损坏检查（`W/Function/CoreMOD.cs:152-207,457-465`）。
- DLL 只认 `MainPlugin`/`UnifiedPlugin` 入口；扫描导出类型，按 `load.lps` 的 cpu/skip/ignoreError 处理，并检查信任与 `IsPassMOD`（`W/Function/CoreMOD.cs:372-451`）。`MainPlugin` 暴露 `LoadPlugin/GameLoaded/EndGame/Save/Setting/LoadDIY`（`I/MainPlugin.cs:6-63`）。`UnifiedPlugin` 来自宿主依赖包 `VPet-Simulator.Unified`，不在本次切片。
- README 宣称创意工坊可添加/修改动画、物品/食物、工作、说话文本、主题及代码插件；代码插件还能加新的动画逻辑/显示方案与功能（`V/README.md:54-64`）。这些是产品文档的宣称；制作器本身未核。
- README 所称 **MOD 制作器是独立仓库 `VPet.ModMaker`**（`V/README.md:52`），未克隆；本轮无法核其编辑器能力。当前仓库的 Tool 只有“精简相同图片”一个控制台功能：删除重复帧并把文件改名为 `名字_序号_持续ms.png`（`V/VPet-Simulator.Tool/Program.cs:9-25,58-87`）。
- 因此“内置 ModMaker”不能写进选型结论；能确认的只有上述目录加载、DLL 入口与帧处理工具。

## 3. VPet：只要行为/动画/状态机，取什么、避什么

### 3.1 推荐切片

| 层级 | 建议 | 理由 |
|---|---|---|
| 取 | `Graph/IGraph.cs`、`GraphInfo.cs`、`GraphHelper.cs`、`GraphCore.cs`、`APNGAnimation.cs`、`PNGAnimation.cs`、`Picture.cs`、`Handle/PetLoader.cs` | 相对独立的动画/资源内核；保留 `IGraph`/`IGraphConvert` 即可换显示后端。 |
| 取（改造后） | `Display/Main.xaml(.cs)`、`MainDisplay.cs`、`MainLogic.cs` 中触区、移动、显示切换、睡眠/空闲选择片段 | 真正的行为编排；必须拆掉工作/经济/发言/工具栏，不能原样引用。 |
| 取（接口） | `Handle/GameCore.cs`、`IController.cs`、`IGameSave.cs`、`IGraph.TaskControl` | 宿主适配边界；`IGameSave` 只留 `Mode` 与动画所需最小数据。 |
| 避 | `Handle/GameSave.cs` 养成数值、`IFood`、`WorkTimer.*`、`GraphHelper.Work` 经济字段、`ToolBar.*`、`MessageBar.*`、`SayInfo.cs` 完整聊天链、Interface 的 `Buff/ScheduleTask/Statistics/TalkBox/MutiPlayer`、Windows 主程序 | 与行为/动画/状态机无关；强依赖金钱/等级/工作/Buff/聊天 UI，会扩大 fork 面。 |
| 避 | 直接依赖 NuGet 全量 Core | 同一程序集包含上述耦合；`Main` 的 partial 文件也不能只编一半，必须源码级裁剪。 |

- **最小干净路径**：只迁 `Graph` + `PetLoader` + `IGraph`，用自写 `IController` 和小状态机驱动 Start/Loop/End；需重写触摸/移动策略，但边界清楚、可单测。
- **保留现成行为的路径**：以 `Main*.cs` 为蓝本 fork，而不是引用原 Dll；同时裁 `ToolBar/WorkTimer/MessageBar` 等工作/聊天 UI。**`EnableFunction=false` 不是免费裁掉养成**：它跳过 `FunctionSpend`，但仍构造全套控件，`IGameSave` 完整接口仍需空实现（`C/Display/Main.xaml.cs:56-70,150-169`；`C/Display/MainLogic.cs:522-531`）。
- **主题/MOD 层不在 Core 内**：`Theme`、资源覆盖表在 Interface，加载器与全局资源写入在 Windows 宿主 `LoadTheme`。只取 Core 只有 `Theme.xaml` 默认色板；要保留主题包能力，需连 Interface 模型与 `CoreMOD` 的 `theme`/`pet` 加载段一起 fork。
- **状态不是可插拔状态图**：`WorkingState`、`ModeType`、`DisplayType`、`IsIdel`、`CountNomal`、`RandomInteractionAction` 分散在 `MainLogic`/`MainDisplay`；若主题包要“状态→动画”可视化编辑，建议保留 `GraphInfo` 数据模型，重做状态层。

### 3.2 可复用的接口/插件点

- **动画类型注册**：`PetLoader.IGraphConvert` 按小写图形名注册 `LoadGraphDelegate`，是 L2D/Spine 等新格式的明确入口（`C/Handle/PetLoader.cs:59-69`）。
- **渲染接口**：`IGraph` + `IRunImage` + `TaskControl` 可替换播放器；`MainDisplay.GraphDisplayHandler` 每次切换抛 `GraphInfo`（`C/Graph/IGraph.cs:10-99,104-156`；`C/Display/MainDisplay.cs:539,579-580`）。
- **Main 事件/委托**：`TimeHandle`、`TimeUIHandle`、`DefaultClickAction/PressAction`、`Event_TouchHead/Body`、`FunctionSpendHandle`、`Event_MoveStart/End`、`RandomInteractionAction`、`SayProcess`、`StateTags`、`DisplayNomal/DisplayMove/...`（`C/Display/Main.xaml.cs:40-44,346-350`；`C/Display/MainLogic.cs:74,504-508,773-808`；`C/Display/MainDisplay.cs:50-101`）。
- **宿主接口**：`IController` 可接任意窗口；`IGameSave` 可换轻量状态。`MainPlugin` 在 VPet 宿主里是进程内 DLL，可直接改 `MW.Main`/`MW.Core`，权限大但无 ABI 隔离（`I/MainPlugin.cs:6-63`；`I/IMainWindow.cs:64-70,289-292`）。
- **Mod 目录点**：`theme`（换色/换图/字体）、`pet`（角色与动画覆盖）、`lang`（本地化）、`plugin`（DLL）。若做创作者平台，这是现成的“目录约定 + 覆盖”范式，但需重写加载器与资源命名空间。

## 4. BongoCat：当前架构（先纠正 Tauri 前提）

### 4.1 不是 Tauri；是 GPUI + 原生 Overlay 的 Rust 单应用

- 当前 `AGENTS.md` 明写：“Rust 2024 桌面应用：GPUI 设置 UI + Product/Live2D runtime；Windows 用 Raw Input、Win32、D3D11；macOS 用 CGEventTap、AppKit、Metal”，并要求“**不引入 Tauri、WebView、Node.js、JavaScript 或第二套 UI framework**”（`B/AGENTS.md:15-20`）。
- 根 `Cargo.toml` 列 25 个 workspace crate + 3 个源码插件；`bongocat-app` 依赖 GPUI Kit、runtime/overlay/live2d，不含 tauri（`B/Cargo.toml:3-32`；`BC/bongocat-app/Cargo.toml:1-35`）。当前 commit 的 `git ls-files` 未发现 `tauri.conf.json`、`package.json`、Vite/Vue/TS 入口；`git grep -i tauri` 只余历史注释/更新格式兼容说明。
- 技术设计写明：旧实现只在远端 `pre-refactor-tauri` 分支，当前工作树无其源码/资源/构建入口，也不读取旧 Tauri/Pinia 配置（`B/docs/technical-design.md:201-207,522-524`）。本地只有 master 引用；**旧版 Tauri 窗口/权限/配置不能由本 clone 判断**。
- 首发平台 Windows 10 1903+ 与 macOS 12+；Windows 只发布 `x86_64-pc-windows-msvc`，不支持 x86/ARM64 原生，Linux 不在首发（`B/AGENTS.md:15-18`；`B/docs/technical-design.md:4-6,25`）。

### 4.2 Workspace 与关键 crate

| 层 | crate（`B/crates/` 下） | 源码事实 |
|---|---|---|
| 应用/UI | `bongocat-app`、`bongocat-ui`、`bongocat-ui-protocol` | 入口、装配、生命周期；GPUI 只做设置/模型管理/快捷键/权限/更新/诊断，不驱动模型帧循环（`B/docs/technical-design.md:421-475`）。 |
| 输入 | `bongocat-input`、`bongocat-platform` | 平台无关事件/边缘/指针/手柄协议 + Windows/macOS 原生输入、窗口、托盘、快捷键。`bongocat-input` 仅依赖 serde/schemars/thiserror（`BC/bongocat-input/Cargo.toml:10-13`）。 |
| 状态/动画 | `bongocat-runtime` | 唯一业务状态所有者：pressed set、快捷键、动画选择、模型命令、随机行为；强类型命令/快照（`BC/bongocat-runtime/src/lib.rs:1-8`）。 |
| 模型/资源 | `bongocat-model`、`bongocat-model-store`、`bongocat-live2d-playback`、`bongocat-live2d-render`、`bongocat-render` | 只读 model3 解析、导入事务/Mver 转换、纯数值 motion/exp 求值、纹理/键位图解算、不可变渲染快照（`B/docs/technical-design.md:443-454`）。 |
| Live2D/窗口 | `bongocat-live2d`、`bongocat-overlay`、`bongocat-audio` | Cubism Core 生命周期/求值；原生透明 Overlay（D3D11/Metal）；motion 音效（`B/docs/technical-design.md:444-452`）。 |
| 周边 | `bongocat-config`、`bongocat-storage`、`bongocat-plugin-*`、`bongocat-update`、`bongocat-packaging` 等 | 配置 v1/环境隔离、插件、更新、打包；不是桌宠内核必需部分。 |

- 插件是**独立可执行进程**，不进入应用进程、不链接进应用二进制；应用侧只做协议消费、生命周期和 overlay 集成（`B/AGENTS.md:24-28`）。技术设计把“不提供进程内插件 ABI”列为非目标（`B/docs/technical-design.md:203-205`）。这与 VPet 进程内 `IGraphConvert`/`MainPlugin` 是两种扩展模型。

### 4.3 窗口、输入与模型渲染

- **双窗口而非单一控件**：设置窗口是 GPUI；桌宠是独立原生 `BongoCatProductOverlayWindow`（`BC/bongocat-overlay/src/windows/window.rs:3-10`）。宠物模式用 `WS_POPUP` + `WS_EX_NOACTIVATE` + `NOREDIRECTIONBITMAP`，可加 `WS_EX_TRANSPARENT | WS_EX_LAYERED` 点击穿透；普通窗口模式用 `WS_OVERLAPPEDWINDOW` 并显示任务栏（`BC/bongocat-overlay/src/windows/window.rs:113-165`）。
- Overlay 只支持 macOS/Metal 与 Windows/D3D11；`lib.rs` 的平台模块是互斥 `cfg`（`BC/bongocat-overlay/src/lib.rs:8-11,42-43`）。GPUI 与原生 overlay 明确分离：主猫使用独立原生 overlay，不嵌入 GPUI renderer（`B/AGENTS.md:113-117`）。
- **Windows 输入**：后台隐藏窗口注册 Raw Input（鼠标 usage `0x02`、键盘 `0x06`，`RIDEV_INPUTSINK | RIDEV_DEVNOTIFY`），`WM_INPUT` 收边沿；`GetAsyncKeyState` 周期校正；锁屏/切换、睡眠、设备移除发送 Reset（`BC/bongocat-platform/src/windows.rs:1045-1062,1141-1148,1191-1222,1494-1511`）。常量：服务 tick 16ms、校正 250ms、连续缺失 2 次才确认释放（`BC/bongocat-platform/src/windows.rs:70-75`）。
- 手柄由 `gilrs` 的 WGI/IOHID backend 接入（`BC/bongocat-platform/Cargo.toml:41-43`；`B/docs/technical-design.md:695-700`）。macOS 用只读 `CGEventTap`，区分 Input Monitoring 的 unknown/denied/granted/restart-required，不请求 Accessibility（`B/docs/technical-design.md:713-725`）。
- **Runtime/节奏**：强类型消息收命令、发快照；默认 60 FPS，可配 15–240，隐藏时 100ms；`FramePacer` 用固定 deadline 网格，超时跳帧不补帧（`BC/bongocat-runtime/src/lib.rs:1-8,72-75`；`BC/bongocat-runtime/src/pacing.rs:1-23,48-59`）。
- **模型/渲染**：`Live2dModel` 加载 `CommittedModel`、准备 RenderResources，应用输入/动作/表情/物理并产 RenderSnapshot（`BC/bongocat-live2d/src/lib.rs:66-90`）；`live2d-render` 负责纹理、背景与键位图（`BC/bongocat-live2d-render/src/lib.rs:35-80`）；Windows renderer 持 D3D11 device、DirectComposition visual、swap chain，按不可变快照合成（`BC/bongocat-overlay/src/windows/renderer.rs:1-7,70-95`）。内置 `resources/models/{standard,keyboard,gamepad}` 三个 Live2D 模型包（`.moc3/.model3.json/.motion3.json`、键位图、背景）。
- **输入到模型**：`model_input.rs` 把指针、左右手、鼠标键、手柄轴/键映射到 `ProductParameter`（MouseX/Y、EyeBall、HandDown、Stick* 等），模型不支持的参数直接丢弃（`BC/bongocat-runtime/src/rendering/model_input.rs:1-6,22-70`）。按键图由 `resolve_key_overlays` 按左右手候选名匹配并去重（`BC/bongocat-live2d-render/src/lib.rs:58-80`）。

### 4.4 Live2D/Cubism 的开源/闭源边界

- **自有 Rust 代码是 Apache-2.0**：workspace `license = "Apache-2.0"`（`B/Cargo.toml:34-40`），根 `LICENSE` 为 Apache 2.0。
- **Cubism Core 是闭源厂商二进制**：`BC/bongocat-live2d/build.rs:1-28` 按 target 静态链接 `vendor/cubism/5-r.5/Core` 下 `Live2DCubismCore`/`Live2DCubismCore_MD`；`vendor` 实际提交 Windows DLL/import lib、macOS `.a`、头文件。版本常量 `5-r.5`、Core `0x06000001`（`BC/bongocat-live2d/src/lib.rs:51-64`）。
- `B/vendor/cubism/5-r.5/LICENSE.md`：Cubism Components 用 Live2D Open Software License，而 **Cubism Core 用 Live2D Proprietary Software License**；年营收超 1000 万日元的商业用户还需 Cubism SDK Release License（`B/vendor/cubism/5-r.5/LICENSE.md:11-40`）。
- 项目合规文档把再分发定为阻塞：Rust 源码不能直接复制/翻译 Framework C++ 后按 Apache 发布；**取得 Live2D 书面结论前不得分发含 Cubism Core/Framework 的安装包**；持续导入自定义模型可能构成 Expandable Application（`B/docs/cubism/cubism-sdk-source-and-license.md:58-70`）。
- 因此“BongoCat 开源”只覆盖自有代码；**实际 Live2D 依赖闭源 Core 与许可**。纯 Rust 的 `live2d-playback`/`live2d-render`/`model` 可独立复用，但缺 Core 无法真正求值/渲染 Cubism 模型。

## 5. BongoCat：接进自有宿主的可行性与障碍

### 5.1 交付形态：不是可链接 SDK

- `bongocat-app` 有 `src/main.rs` 入口，是应用二进制；workspace manifest 未声明 `crate-type`/`cdylib`，app/runtime/overlay/input 等公开层源码未发现对外 `#[no_mangle]`/`extern "C"` 导出。对 Cubism 的 FFI 在 `bongocat-live2d` 内部（`B/Cargo.toml:3-32,34-40`；`BC/bongocat-app/Cargo.toml:1-35`）。
- Overlay 的公开 API 是 Rust crate 级 `OverlaySessionOptions`/native session，直接在应用进程内创建顶层 HWND；它不是 WPF/UWP 控件，也没有把纹理交给外部组合器的接口（`BC/bongocat-overlay/src/lib.rs:1-7,119-133`；`BC/bongocat-overlay/src/windows/window.rs:3-5`）。
- 结论：**不存在“引一个 NuGet/库后塞进 WPF 面板”的路径**。只能在“同语言同进程宿主”“伴随进程 + 自建 IPC”“重写/只抽纯 Rust 层”中选。

### 5.2 可复用性分级

| 复用目标 | 可行性 | 依据与代价 |
|---|---|---|
| 输入协议/去抖/卡键恢复 | **高**（需抽平台层） | `bongocat-input` 依赖很少；Windows 捕获在 `BC/bongocat-platform/src/windows.rs`，后者还混有托盘、菜单、启动项、更新。自建 host 可只 fork/搬输入服务与消息窗口，但生命周期、提权校正、手柄仍要自担。 |
| 只读模型包解析/校验 | **高** | `bongocat-model` 仅依赖 serde/serde_json/thiserror（`BC/bongocat-model/Cargo.toml:10-13`），负责 model3/sidecar、路径安全、限制与 `CommittedModel`；`bongocat-model-store` 管导入、原子提交、Mver 转换（`B/docs/adr/0060-model-package-store-boundary.md:18-46`；`BC/bongocat-model-store/src/store/mod.rs:345-400`）。 |
| motion/expression 数值回放 | **中高** | `bongocat-live2d-playback` 是纯 Rust 解析/求值（`BC/bongocat-live2d-playback/Cargo.toml:10-13`；`B/docs/technical-design.md:449`）；但要自接蒙皮、Cubism Core 参数，或只做轻量预览。 |
| Live2D 渲染/完整 runtime | **中低（许可+平台）** | `bongocat-runtime` 直接依赖 `bongocat-live2d`（`BC/bongocat-runtime/Cargo.toml:10-18`），所以复用 runtime 必然拉入 Cubism；Overlay 只实现 Windows D3D11/macOS Metal，无 WPF 组合器。 |
| GPUI 设置 UI | **低（除非整个转 Rust）** | GPUI 只用于设置；与 WPF 是两套 UI 框架。重做设置/模型库/快捷键/权限界面的成本不低于重写业务。 |
| 插件系统 | **低到中** | 独立进程协议，不是进程内扩展；若宿主是 .NET，可借“进程隔离”思想，但要自建协议、安装/更新、权限与崩溃隔离（`B/AGENTS.md:24-28`）。 |

### 5.3 三种接入路径

1. **Rust 原生宿主（最顺）**：直接引 workspace crate；桌宠窗口仍由 `bongocat-overlay` 自建。要保留 runtime/输入/模型/热更新，需接受其 OS/GPU 边界与生命周期。这是“用 BongoCat 做内核”，不是嵌入现有宿主。
2. **自有 host + companion 进程（对 WPF 现实）**：BongoCat 作为伴随程序提供桌宠窗口和输入/模型 runtime，主题包/设置器经自建 IPC 控制模型、主题、显隐。好处是无需把 Rust/D3D11 塞进 WPF 视觉树；代价是窗口不属于主程序，层级/焦点/穿透/多屏/关闭顺序要协调，且 **IPC 不是仓库现成能力**，协议、打包、更新、权限都需新增。
3. **只借输入/模型层，自写运行时**：最可控。用 `bongocat-input` 事件语义 + 自写 Raw Input/校正，用 `bongocat-model` 解析，再按我们的主题包格式做动画。不是复用 BongoCat 内核，但可取其防卡键设计、模型校验、输入映射思想，避免 Cubism 许可与 GPUI 绑定。

### 5.4 性能、权限、资源障碍

- **性能叙事有源码支撑，但证据不完整**：原生 D3D11/Metal、无 WebView、专职 runtime/输入线程、15–240 FPS、隐藏降频、deadline pacing 都是真实设计（`B/docs/technical-design.md:421-454`；`BC/bongocat-runtime/src/pacing.rs:1-23`）。本轮在仓内找到的唯一量化记录是 macOS Metal 单机 30 秒诊断：60 FPS 下 draw p50 1.741ms / p95 3.148ms / p99 4.274ms，1,798 帧、2 次 missed deadline；文档明说未采 CPU/RSS/GPU/功耗/输入延迟，未覆盖 Windows/长跑（`B/docs/benchmark/macos-overlay-frame-timing-90e0aa7.md:5-7,41-62`）。该记录跑在较早的 `90e0aa7` commit，不是当前 `47a73ed`。Windows 文档是功能/回归验证，不是性能对比（`B/docs/benchmark/windows-window-mode-2026-10-08.md:1-18,111-119`）。**不能据此断言整机性能优于 VPet。**
- **平台/权限**：Windows 需 Raw Input 窗口常驻；提权/高完整性前台窗口会影响投递（`B/docs/technical-design.md:755-757`），不是普通用户权限一键可用。macOS 需 Input Monitoring（非 Accessibility）且要做权限状态/恢复（`B/docs/technical-design.md:713-725`）。Overlay 还涉及 DWM/透明度/多屏/DPI/点击穿透/覆盖层兼容，仓内文档仍列多项实机未验证。
- **资源/存储**：模型须满足 `bongocat-model` 的 model3、PNG 尺寸、FLAC 签名、路径安全、大小限制；导入经过 `model-store` staging/原子提交/锁/cover。若主题包直接放 BongoCat 模型，要接受其存储/导入契约，或重写解析与迁移层（`BC/bongocat-model/src/formats.rs:9-33,131-182`；`B/docs/adr/0060-model-package-store-boundary.md:18-46`）。
- **主题衔接**：BongoCat 设置 UI 主题只有 `System/Light/Dark`（`BC/bongocat-config/src/config_schema/appearance.rs:9-24`；`B/shared/config/contract.md:48`）；模型自带背景、键位图、Live2D 纹理，属于“模型包内容”，不是全局桌面换肤系统。

## 6. 与“主题化 + 性能 + 创作者便捷”的适配判断

| 维度 | VPet | BongoCat | 对我们的含义 |
|---|---|---|---|
| 主题化 | **强（但 WPF 绑定）**：LPS 颜色表 + 图片包 + 字体 + MOD 主题 + 角色替换（`W/Function/CoreMOD.cs:209-245`；`W/MainWindow.cs:56-105`） | **弱于主题包，强于模型即内容**：设置 UI 仅 light/dark/system；模型/键位图/背景可整套换（`BC/bongocat-config/src/config_schema/appearance.rs:9-24`；`B/resources/models`） | 若主题包首要是全局换肤，VPet 的模型/资源约定更贴题；若主要是换角色/模型，BongoCat 更完整。 |
| 性能架构 | 全量预载 + WPF 每帧 Dispatcher + `Thread.Sleep` + 每次 GC；有 2GB 护栏/2 分钟缓存清理（§2.3） | 原生 GPU overlay、单 owner runtime、固定 deadline pacing、隐藏降频、Raw Input 边沿/校正（§4.3–5.4） | 长期高频陪屏与输入响应，BongoCat 更现代；但缺同条件基准，需自测。 |
| 创作者便捷 | PNG 序列/APNG 丢目录、命名取时长、LPS 覆盖；MOD Maker 外置、模板/校验体验未知；默认 4204 PNG 全量 | 面向 Live2D 爱好者：模型包导入、Mver 转换、封面/元数据、键位图规范、导入校验；制作端需 Cubism/Live2D 资产，门槛更高 | VPet 更适合“会画序列帧就能做”的轻二创；BongoCat 更适合已有 Live2D 模型/键鼠皮肤生态的作者。无 Live2D 内容供给时，BongoCat 的创作门槛会压过性能优势。 |
| 输入响应 | 鼠标点击/拖动/触区；无全局键盘/手柄语义；动作由 Timer 驱动 | Raw Input 键鼠 + WGI 手柄 + 系统校正 + 多种按下/松开/忽略指针配置 | 若卖点是“按键猫/跟随鼠标”，BongoCat 是现成范本；VPet 要重做输入子系统。 |
| 扩展方式 | 进程内 .NET DLL、`MainPlugin`、`IGraphConvert`、事件/委托，直接改 Main/Theme 路径 | 独立进程插件 + Rust crate 编译期依赖；无进程内 ABI | 创作者扩展若需 UI 级深插，VPet 模型更直接；若需隔离安全，BongoCat 思路更好但要重做适配。 |
| 许可/分发 | Apache-2.0 代码可行；**默认 vup 动画另有版权/商用授权条款，不能当纯 Apache 素材**（`V/README.md:134-159`） | 自有 Rust Apache-2.0；Cubism Core 闭源 + 发布阻塞，自定义模型还可能触 Expandable Application（§4.4） | 若做商业主题包商店，BongoCat 的许可风险先于技术接入；VPet 动画素材也要单独取得/替换。 |

### 6.1 建议（按产品目标二选一）

- **目标 A：现有 WPF 桌面主题包 + 快速上线可换肤的 2D 桌宠**：选 **VPet 源码切片**，不要整包 NuGet。第一阶段只保留 `Graph`+`PetLoader`+`IGraph`+`IController`，把 `Main` 显示状态照抄成可测试状态机；第二阶段接主题资源（重写为命名空间化资源字典，避免全局 `Application.Current.Resources`）；移除经济/工作/聊天/商店，重做输入（至少补贴边/多屏/高 DPI）。这是最低风险的内容复用，但性能优化和架构清理不是小改，应按“显示层需重写相当部分”的工作量立项，不能按拿来即用估。
- **目标 B：把“响应键鼠/手柄的 Live2D 桌宠”作为主题包核心卖点，团队能接受 Rust 原生窗口与许可流程**：以 **BongoCat** 为基座，先用 companion 进程与现有宿主并行验证，再决定是否把主程序迁到 Rust。优先复用 `bongocat-input`、`bongocat-platform` 输入段、`bongocat-model`、`live2d-playback`；若复用完整 `runtime`/`live2d`/`overlay`，须接受 Cubism Core 与 Windows/macOS 原生边界，并先取得 Live2D 发布许可书面确认。不要把 BongoCat 当 WPF 控件接入。
- **不建议**：同时把 VPet 状态/主题系统与 BongoCat runtime/overlay 拼在一起。两套窗口、两套资产（PNG/APNG vs Live2D）、两套 UI 框架与两套生命周期会让“主题包”复杂度失控；除非只把 BongoCat 作为独立的可选“按键 Live2D 挂件”，与主题包管理器松耦合。

## 7. 未验证点与证据边界

- 本轮**未构建、未运行、未做性能测量**；所有性能判断都是源码架构层推断，不代表实测帧率/CPU/内存。VPet 仓内未检出基准；BongoCat 只有上述 macOS 诊断与有限的 Windows 功能验证。
- VPet 的 `VPet-Simulator.Windows` 主程序未在 sparse 工作树；宿主接线/主题/MOD 行号来自同 commit 的 `git show`，可能未覆盖未检出的其他宿主文件，也不代表其分支可编译。
- VPet 的独立 `VPet.ModMaker` 未克隆；本文只能证明它存在外链、仓库内 Tool 能力有限，不能评价 MOD 制作器实际 UI/校验能力。
- BongoCat 的旧 Tauri 分支未拉取，无法回答旧版 Tauri 配置、权限、窗口/模型实现或迁移成本；当前 master 的“非 Tauri”是确定事实。
- BongoCat 的 Cubism 再分发许可、Framework 边界、Expandable Application 认定均未取得 Live2D 书面结论；这不是法律意见。其 Windows 性能、长时 soak、提权输入、真实多屏/DPI 仍需实测（仓内文档也列为未完成）。
- 没有验证把 VPet 裁剪后与现有产品/.NET 版本、WPF 主题资源、SkiaSharp 原生部署、目标机器 Windows 版本的实际兼容性；也没有验证 BongoCat companion-IPC 的实时性、窗口层级与安装包集成。
- “建议取哪些类”是架构判断，不构成对上游代码质量/维护承诺或商业许可的保证。

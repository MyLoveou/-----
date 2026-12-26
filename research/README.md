# 开源项目源码调研（首轮 · 2026-12-26）

> 状态：**源码只读调研，不是实现**。已把候选项目的源码浅克隆到 `research/upstream/`，逐项目读了实际代码、构建脚本和部分文档；**没有构建、运行、安装、改系统设置或改上游文件**。
> 目标：验证「集成成熟开源项目的内核/功能代码，再做我们的集合实现」在各表面到底意味着什么，哪些是库、哪些只能 fork、哪些其实不合门槛。
> 详细逐项目报告在 [reports/](reports/)；快照元数据在 [upstream-sources.json](upstream-sources.json)。

## 0. 先看结论

1. **七个仓库都已拉到本地，准备读代码**——但「有内核可集成」和「有现成库能引用」是两回事：**只有 VPet Core 有明确的 WPF 可控入口，Weasel/librime 有清楚的分层；Lively、Rainmeter 都是完整应用级代码，需要 fork 或抽内核，不能当现成库直接用。**
2. **Lively**：默认分支 `core-separation` 是**进程级**分离——WPF `Lively.exe` 是内核宿主（WorkerW 挂载、播放器调度、gRPC server），WinUI 是壳；没有 `Lively.Core` 类库，核心仍强依赖 WPF/单例。壁纸大多每实例一个独立进程（mpv / WebView2 等）。
3. **Rainmeter**：全部核心都在 `Rainmeter.dll`（整个应用），没有公共引擎 API，约 463 处 `GetRainmeter()`；不能作为可嵌入库。插件/Lua/可执行 bang 可执行任意代码，上游无签名/沙箱；D2D 硬件加速代码默认关闭、走 WARP。要集成基本是 **fork 整个应用**；抽 `Common/Gfx` 当画布则要自己写 Measure/Meter/布局/计时。
4. **VPet**：`Main` 是 WPF `ContentControlX`，能放进 WPF 宿主；但构造即装配三套 UI、依赖 `GameCore`/`IController`、经济/工作/聊天/工具栏深耦合。现实做法是**切片 fork**：保留 Graph/PetLoader/MainDisplay 等动画行为链，重做输入/主题资源并剔除经济系统。并不是 `NuGet 引完即用`。`VPet-Simulator.Tool` 只是动画去重/重命名小工具，不是 MOD 编辑器。
5. **BongoCat 需要纠正前提**：当前 `master` **已经不再是 Tauri + WebView 应用**，而是 Rust 2024 + GPUI 设置 + 原生 D3D11/Metal overlay。它的输入/模型层拆得干净，但**完整 runtime 依赖闭源的 Live2D Cubism Core**（仓库自己把再分发列为发布阻塞）；按「开源」硬门槛，**不能把完整 BongoCat 当默认内核**；纯 Rust 的 input/model 层可参考或单独复用。
6. **Open-Shell 的源码证据不支持它做统一主题内核**：它靠向 explorer.exe 注入 DLL、`SetWindowsHookEx`、子类化/IAT hook 工作；皮肤是编译后的 GDI 资源 DLL（`.skin`/`.skin7`），不是设计令牌系统；且只覆盖开始菜单和有限任务栏外观。按此前「不易碎」门槛，**建议不再作为核心候选**（只留作参考实现/局部实验）。
7. **输入法（Weasel + librime）是分层最清楚的**：`librime` 可独立链接，`WeaselServer`/`WeaselDeployer` 才链接它；**候选窗实际由 TSF 进程里的 `WeaselUI` 绘制**，不是 Server。当前是纯色 D2D + 圆角/阴影/字体/22 色配置；图片/渐变/动效要改 `UIStyle` 传递链与 `WeaselUI`/`WeaselPanel`/`D2D`，**不必改 librime 输入逻辑**。完整输入法最省力的起点是 **fork Weasel 前端**；只有视觉/交互需求远超其范围、且愿承担 TSF 宿主工程时，才考虑 librime + 自研前端。
8. **所有项目都没有「统一主题源 → 五面预览 → 打包」的创作流水线**；它们各自只有 LivelyInfo、Rainmeter `.ini`、Weasel YAML、VPet 资源字典等原生格式。**我们的编译器/作者层仍是必须自建的**，内核对齐只能解决运行时和功能。
9. **这些都是静态源码证据，不是性能/稳定性结论**。没构建没跑过；尤其不能把「原生 D2D/无 WebView」直接当成快或省内存。下一步需要选最小验证点，在隔离 VM 里构建/跑起来并测。

## 1. 已拉取的仓库

浅克隆（`--depth 1 --single-branch`），只有当前快照，不能看完整历史。VPet 为 partial clone，仅检出 Core / Tool / Windows.Interface（约 0.7 MB）；其余仓库为完整工作树（约 7–105 MB）。`weasel/librime`、`weasel/plum`、`librime/deps/*` 是空的子模块目录，未初始化。

| 项目 | 表面 | 分支 / commit | 提交日期 | 许可* | 源码 | 报告 |
| --- | --- | --- | --- | --- | --- | --- |
| **Lively** | 壁纸 | `core-separation` · `bbffe033a85e5b4b6f65e127bd01efef72ffa703` | 2026-12-02 | GPL-3.0 | [upstream/lively](upstream/lively) | [lively.md](reports/lively.md) |
| **Rainmeter** | 组件 | `master` · `35c3c1be5930b5d8daa49cfdf64ced3c17953a40` | 2026-12-24 | GPL-2.0 | [upstream/rainmeter](upstream/rainmeter) | [rainmeter.md](reports/rainmeter.md) |
| **VPet** | 桌宠 | `main` · `dfd3f9f277fdde040f467b147d9f6f6f5e851f41` | 2026-12-26 | Apache-2.0（代码；预置美术资产另有条款） | [upstream/VPet](upstream/VPet) | [pets.md](reports/pets.md) |
| **BongoCat** | 桌宠 | `master` · `47a73ed1765b13fdd674ec356d51b5b16a6b5a5b` | 2026-10-28 | Apache-2.0（自有 Rust 代码；Cubism Core 为闭源专有） | [upstream/BongoCat](upstream/BongoCat) | [pets.md](reports/pets.md) |
| **Weasel** | 输入法前端 | `master` · `3c7b5a5fbd08441d3016fc187559304074ffca2e` | 2026-12-24 | GPL-3.0 | [upstream/weasel](upstream/weasel) | [ime.md](reports/ime.md) |
| **librime** | 输入法内核 | `master` · `d7292702c7177d080fca037bb372146c5fb4df5b` | 2026-12-22 | BSD-3-Clause | [upstream/librime](upstream/librime) | [ime.md](reports/ime.md) |
| **Open-Shell-Menu** | 开始菜单 | `master` · `729c3686d093da88ac70095aff18d09f4f1352cf` | 2026-11-07 | MIT（`Src/LICENSE.txt` 对皮肤/图片/图标另有限制） | [upstream/Open-Shell-Menu](upstream/Open-Shell-Menu) | [shell.md](reports/shell.md) |

\* 许可是源码/License 文件的直接读取，不是法律意见；第三方依赖和资产许可还要逐项核。**Lively 当前 `core-separation` 分支的 LICENSE 是 GPL-3.0**（此前文档写的 Ms-PL 是较旧的 master 信息，已被这次源码快照取代）。
**BongoCat 的源码许可仅为自有 Rust 代码**——完整运行时还要依赖闭源 Cubism Core，不能把「仓库是 Apache-2.0」等同于「整个程序全开源」。

## 2. 逐项目关键发现

### Lively（壁纸）— 进程分拆，不是可引用库

- `src/Lively/Lively` 是 `WinExe`（net9.0-windows，UseWPF），同时装着 `WinDesktopCore`、`Playback`、`IWallpaper` 实现、gRPC 服务端、托盘和设置；`Lively.UI.WinUI` 是另一 WinExe，只通过 gRPC named pipe 访问内核，不引用内核工程。**没有 `Lively.Core` 类库**可以 `ProjectReference`。
- 核心长在 WPF 依赖上：`Application.Current.Dispatcher`、WPF 消息窗口、`MessageBox`、`App.Services`、`IUserSettingsService`；`WinDesktopCore` 构造注入 10 个依赖、直接读约 20+ 设置字段。要抽库，先拆这些依赖与 UI。
- 壁纸是**独立进程 + 重父化窗口**：默认视频/GIF/图片用 mpv、Web 用 WebView2；可选 WMF/LibVLC/CefSharp/外部程序。`per` 模式多屏=多份播放器进程；WorkerW 挂载、Explorer 重启/锁屏/显示器变化会触发重置；暂停策略有 500ms 轮询等。这些是它的核心价值，也是自研最麻烦的部分。
- 没有 tokens/模板/主题注入：只有 `LivelyInfo.json` 元数据与 `Arguments`；`LivelyProperties.json` 9 种控件（video 的 mpv 只支持部分），没有文件热监听的属性更新，属性 schema 实际没被代码引用。要接统一主题必须自建清单→生成属性/参数→IPC 的层。
- 可用小件：`Lively.Models`、`Lively.Common` 的解析/工具、gRPC 协议、播放器 exe 与 stdin/stdout 协议、WorkerW/暂停策略的算法参考。
- **两种集成落点**：① fork 整个应用 + gRPC/CLI sidecar，快但 UI/生命周期不统一，控制面缺 play/pause/seek/volume 专用 RPC；② 抽 Core（去 WPF/壳）改造成库，统一配置/生命周期，但成本高。选题必须明确走哪条。
- 创作者侧：壁纸文件夹=`LivelyInfo.json`+入口+可选 `LivelyProperties.json`/`loc`；没有模板、校验、热重载、属性编辑器等成品创作工具（只有元数据编辑和深度壁纸）。它的“Theme”只是 Lively 自己应用背景，不是桌面主题包规范。

### Rainmeter（组件）— 整应用装进 DLL，不是引擎 SDK

- 真正实现全在 `Rainmeter.dll`（`Library` 工程）；`Rainmeter.exe` 只是启动器。`RainmeterMain` 跑完整初始化和阻塞消息循环，不可重入。
- 应用级强耦合：`GetRainmeter()` 约 463 处/43 个文件；全局 `m_CurrentParser`、静态 D3D/D2D 设备、单例 `ImageCachePool`、`System` 隐藏窗、`WindowOcclusionTracker`、固定窗口类/模块名、消息循环。若把 `Rainmeter.dll` 改名/嵌进宿主 EXE，**既有插件的二进制兼容也会断**。
- 引擎是“每 Skin 一个 `SetTimer` 默认 1000ms，值/尺寸变化才重绘”；重绘整窗后 `UpdateLayeredWindow`；D2D1/D3D11/DirectWrite/WIC；**硬件加速默认 0，走 WARP**；遮挡时 Redraw 暂停但测量默认继续（除非皮肤写 `Update=...|Invisible...`）；全屏自动隐藏只有可选的 GameMode（默认关）。不能把这些当性能结论，但都是后续评测要盯的点。
- 扩展安全边界很弱：原生 DLL 插件 `LoadLibrary` 直接进程内调用、Lua 开全部标准库、bang 可 `ShellExecuteEx`、`RunCommand` 可起进程；未发现插件/皮肤签名或沙箱。若允许第三方 `.rmskin`/插件，**必须自建签名/白名单/沙箱**，或只允许内置受控组件。
- 创作入口是文本 `.ini` + `@Include` + Lua，改完手动刷新；无保存即重载/预览/撤销；有 RainLexer 语法高亮和打包器。上手门槛高于我们想要的“创作者便捷”。
- **可行路线**：A) fork 整个应用（保留插件生态；成本在壳改造/策略/GPL/上游同步）；B) 只取 `Common/Gfx`（30 文件、无单例）自建 Measure/Meter/布局/计时（≈新建引擎）；C) 抽 `Library` 当嵌入库（不建议，改造面过大）；D) 进程级轻集成（宿主生成 ini/layout 或走 bang，低风险但不是统一内核）。*报告建议 A/D 组合最现实，B 只在必须完全自有主题模型时考虑。*

### VPet / BongoCat（桌宠）

- **VPet**：`Main` 是 `ContentControlX`（WPF 控件），没有 Main()；官方宿主用 `new Main(core)`，核心来自 `GameCore`（`Controller`、`TouchEvent`、`Graph`、`Save`）。`IController` 要宿主自己实现（移动窗口、距离、缩放、长按、ShowPanel 等）。**构造 `Main` 即装配 BaseConsole/Touch/Graph/工具栏等三套 UI**，不是无界面内核。
- 只做行为/动画/状态机：建议保留 `Graph` 全链（`GraphCore`/`APNGAnimation`/`IGraph` 等）+ `MainDisplay` 的显示编排 + `PetLoader`；剔除经济/工作/聊天/商店/工具栏，重做主题资源（避免全局 `Application.Current.Resources`）与输入（鼠标/多屏/DPI/点击穿透）。这是一次不小的显示层重写，不能估成“拿来就用”。
- 性能是 WPF `Dispatcher` 逐帧+`Thread.Sleep`+GC 的架构，有 2GB 护栏/2 分钟缓存清理；有 4204 张默认 PNG 资产，加载/内存压力要实测。**主题资源/MOD 成熟，但默认 vup 美术版权另有条款**，产品化要替换/取得授权。
- **BongoCat**：已不是 Tauri；`Cargo.toml` 25 个 workspace crate + 3 个插件；`bongocat-app`/GPUI 设置窗口 + 原生 `bongocat-overlay`。输入层 `bongocat-input`/`bongocat-platform`（Raw Input / WGI；有校正、重连、隐藏降频）、模型层 `bongocat-model`/`bongocat-model-store`/`bongocat-live2d-playback` 拆得很清楚，值得借鉴/复用。
- 但其 runtime/overlay 需 `bongocat-live2d` → vendor 的 `Live2DCubismCore`（闭源专有许可；分级营收还需 Cubism 发布许可；仓库自己的文档列为再分发阻塞）。且 overlay 只有 Windows D3D11/macOS Metal，无 WPF 控件/ABI，**不能嵌入 WPF 视觉树**。只能选择 Rust 原生宿主、伴随进程+自建 IPC、或只用输入/模型层；前两者要面对许可/生命周期；后者等于自写运行时。
- **判断**：若走 WPF 主题包路线，VPet 是更贴题的桌宠内容基础（但要大刀切片）；若产品核心是键鼠响应 Live2D，要另起 Rust native 路线并先解决 Live2D 许可。**不建议把两者整套拼接**。在获得许可或换成纯自有模型前，BongoCat 不适合作为默认内核。

### Weasel + librime（输入法）

- **Weasel 是两进程架构**：`WeaselTSF` 在应用进程内（TSF DLL），负责按键、组字、行内预编辑、语言栏和**候选窗绘制**；`WeaselServer` 是常驻进程，承载 Rime 引擎/配置/部署；`WeaselIPC` 是命名管道协议，Server 用全局 mutex 串行处理；`WeaselDeployer` 用来部署/预览；`WeaselUI` 是 TSF/Server/Deployer 共用的 D2D 渲染库。
- **候选窗不在 Server 里画**：`CCandidateList` 自己持有 `weasel::UI`，组字时 `Show`（`WeaselTSF/CandidateList.cpp:201-219,286-323`）；Server 只在部署/方案提示里显示消息。因此主题渲染改动在 `WeaselTSF`/`WeaselUI`，**成本会落在每个使用输入法的宿主进程**（每个 TSF 实例持有一份 D2D 资源）。
- 现有渲染是 D2D：纯色画刷、手绘圆角、高斯模糊阴影、DWrite 三组字体、四态图标；22 个颜色键、字体/布局/圆角/阴影等。**没有图片/纹理/渐变/逐候选富内容/文本描边/连续动效**（只有点击后 1s 标记条缩放）。默认 D3D11 用 **WARP 软件渲染**（有意避免在任意宿主进程加载硬件驱动）。
- 主题令牌链：`weasel.custom.yaml` 的 patch → `weasel` 配置 → `LoadWeaselUIStyle` → `UIStyle` → Boost 文本经管道 → TSF 的 `_cand->style()` → `_ui->style()` → D2D。改配置要重新部署；新字段要同步改 `WeaselStyleKeys`/加载器/`UIStyle`/序列化/TSF 复制/`WeaselPanel`/D2D；**组字中途换主题是否即时生效存疑**（`UpdateStyle` 查无调用点，需实测）。
- 新能力建议：保留现有 YAML 路径兼容；高级主题用新命名空间/独立文件通道，由 TSF/WeaselUI 读取（不经 librime）；图片/渐变需缓存 bitmap/gradient brush；动效优先 DComp 整窗 transform/opacity，不要每帧重画文字；保留 WARP/硬件渲染取舍的实测。
- **librime**：C API `rime_get_api()` 在 `librime/src/rime_api.h:303-567`；`RimeTraits`、Session、Context、Candidate、Status、Engine 管线。只有 `WeaselServer`/`WeaselDeployer` 链接 rime，TSF 完全不连。可独立链接为输入内核；方案/词库/部署/插件/UI 主题都不属于 librime 二进制。**不要改输入逻辑**。
- **路线**：A) fork Weasel/WeaselUI（推荐起点）：已有 TSF/安装器/输入成熟度；难点是改渲染、WARP/DPI/设备丢失、样式同步与上游同步（Weasel 0.18 已大改 DirectComposition/去 IME，正在维护）。B) librime + 自研前端：视觉自由，但 TSF 宿主（约 7.3k 行 WeaselTSF）+ 候选 UI/安装/更新都要重做，工程量在宿主而非引擎。**以当前“以皮肤/主题为主、输入内核沿用”的目标，先走 A 的局部改造更合理**。
- 现有 [小狼毫皮肤工程](../../小狼毫皮肤/README.md) 已能产生 22 色 + 字体 + 布局 + 图标；可作为低风险入门口。它的 HTML/CSS 预览是近似，新增图片/动效要与真实 D2D 对齐。

### Open-Shell（开始菜单/有限任务栏）

- 组成：`StartMenu`（StartMenu.exe + StartMenuDLL.dll + helper + 16 套 Skins）、`ClassicExplorer`（explorer BHO/工具栏/状态栏/经典复制）、`ClassicIE` 等；Win11 支持有真实代码分支，但依赖 explorer 内部结构。
- 启动：找 Progman/Shell_TrayWnd，`SetWindowsHookEx(WH_GETMESSAGE, ... StartMenuDLL.dll ...)` 注入 explorer 线程；在 explorer 内再装 WH_CBT/WH_MOUSE 及 IAT 钩子（hook `ShellRegisterHotKey`、任务栏绘制、`SetWindowCompositionAttribute` 等），并改注册表（BHO、TreatAs、ACL）。**这落在「不易碎」门槛之外**。
- 皮肤：`.skin`/`.skin7` 是 MSVC 编译资源 DLL，包含位图/颜色/字体/切片/少量选项；布局/控件/交互/动效硬编码在 C++，没有设计令牌/schema/实时换肤/作者工具。`Src/LICENSE.txt` 对预置图标/位图/皮肤另有许可限制。
- 覆盖：开始菜单/开始按钮 + 可选的任务栏外观改写（在 explorer 任务栏上绘制，不是替代任务栏）；**没有**通用窗口边框/标题栏主题、DWM 材质/圆角、通知中心/锁屏、壁纸等。
- 判断：**不把 Open-Shell 当统一主题内核整体 fork**；最多作为经典开始菜单参考或限定范围 fork。若真要「现代动态开始菜单」，应自建可控的替代表面（或先不做壳层）。
- 这与之前「Open-Shell 可进候选」不同：本轮源码证据显示它实际上违反了已经确定的「不易碎」门槛。

## 3. 按我们既定门槛的复核（建议，供用户确认）

| 候选 | 源码后的结论 | 建议 |
| --- | --- | --- |
| **Weasel + librime** | 输入法分层清楚，方向与「用内核再改前端」最吻合；需要 fork Weasel 并扩展样式链 | **保留，作为输入法主路线**；先做小范围样式扩展可行性验证 |
| **VPet** | 可嵌入 WPF 但非 SDK；切片/重写量不小；默认资产授权需处理 | **保留为 WPF 路线的桌宠首选基础**，按切片范围评估 |
| **Lively** | 无库；fork/抽 Core 二选一；playback+WorkerW 是核心价值；GPL-3.0 | **保留但先定集成深度**；若要统一配置则抽 Core，否则 fork+sidecar |
| **Rainmeter** | 不可嵌入；只可 fork 整应用或自建；插件安全需自建；配置创作不便捷 | **作为组件内核的成本很高**；先评估「fork 整应用」是否值得；否则自营组件宿主，借 Gfx 思路 |
| **BongoCat** | 完整 runtime 依赖闭源 Cubism Core；已不是 Tauri，无 WPF ABI | **按开源门槛不建议作为默认内核**；只参考/复用纯 Rust 的输入/模型层，或先解决授权 |
| **Open-Shell** | 注入/hook/IAT + 编译皮肤，无 token 系统，表面覆盖有限 | **建议退出核心候选**；壳层延后/自研可控替代表面 |
| 宿主框架 | 待选；WPF 与 VPet/Lively 更近，Weasel 的 TSF/UI 是 C++ 独立部分 | 仍要基于后续 PoC 定；不是现在拍板 |

> 这些是**源码依据下的建议**，不是用户拍板的最终排除/采用清单；尤其「保留」只表示值得继续验证，不等于通过性能实测。

## 4. 交叉结论与下一步

### 4.1 集成不是「拿来即用」

- 六个候选里，**只有 VPet 的公共入口较接近可嵌入控件，librime 是干净引擎库**；Lively/Rainmeter 本质是完整应用，Weasel 是一个 TSF 宿主前端，Open-Shell 是注入式 shell 扩展。要把它们变成「我们的内核」需要 **fork / 抽库 / 重写 UI 边界**，这本身就是一笔明确的工程投入。
- 任何选型/工作量评估都要以「集成深度」为单位：**库引用 → fork 整应用 → 抽 Core → 只借功能代码自建**，不能笼统说「集成 XX」。
- 我们的 **authoring/compiler 层**仍是所有路线共用、必须自建的部分；上游只提供运行时/内容格式/部分编辑能力。

### 4.2 如果要先做最小验证（建议顺序）

1. **Weasel 前端**：在隔离环境构建 Weasel 0.18 + librime；验证当前 22 色/布局配置 → 设计一个小样式扩展（如一张背景图或渐变）走 IPC 到 TSF 的可行性；此为与现有小狼毫皮肤工程最连续的一步。
2. **VPet 切片**：建一个仅包含 Graph/PetLoader/MainDisplay 的 WPF 测试宿主，验证能否脱离经济系统显示与切换动作；同时测 WPF CPU/内存下限。
3. **Lively 核心**：先确认能否构建 `core-separation`；把单屏视频/网页壁纸从它的界面中隔离，测 gRPC/CLI 控制面与 WorkerW 的稳定性。是否抽 Core 等到确认统一配置需求后。
4. **Rainmeter**：先做 fork 整应用的最小构建/安全策略评估（禁用插件/Lua/可执行 bang），再决定是否值得；不要先按「引库」估。
5. **壳层**：暂缓；先不要把 Open-Shell 的注入接进 VM 作为默认验证，等决定自研/范围后再说。
6. **所有 PoC 只在 VM 做**；当前 VM 是 clean 快照的 Windows 11 26H2（见 [../vm/README.md](../vm/README.md)）。真实性能/反作弊仍不拿 VM 结论代替。

### 4.3 继续要拍板的

- 是否接受「按源码证据，BongoCat 完整 runtime、Open-Shell 退出核心候选」的建议？
- 桌宠是走 WPF + VPet 切片，还是为了 BongoCat 的键鼠 Live2D 能力走 Rust 原生 + 处理 Cubism 授权？
- 壁纸/组件是选择「fork 整个应用作 sidecar」还是「抽 Core/自建薄宿主」？尤其 Rainmeter 是否值得整体 fork？
- 输入法是 fork Weasel 局部改，还是 librime + 自研前端？候选窗第一版要颜色/字体/几何，还是必须图片/渐变/动效？
- 下一步先做哪个 PoC 的构建验证（建议先 Weasel；或 VPet）？

## 5. 证据边界

- 全部为**静态只读**：没有构建、运行、实测性能/内存；报告中的成本/风险多为源码结构推断。
- 浅克隆只有一个提交，看不到历史，不能判断最近改动范围、历史稳定性和“是否已经修过”；报告中的 commit 日期为快照提交时间。
- VPet 只检出了 Core/Tool/Windows.Interface + 根文件，Windows 主程序与 `VPet.ModMaker` 未检出；涉及它们的内容来自同 commit 的 git 对象/README，未全面覆盖。
- Weasel/librime 的子模块与 deps 为空；构建依赖和步骤来自 README/xmake/CMake，**未验证**能在当前环境编译。
- 未做法务/许可审核；GPL、Cubism Core、VPet 默认美术资产等只能提示风险。
- 报告行号与路径相对各自 clone；具体结论以对应报告为准。

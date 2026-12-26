# 小狼毫（Weasel）与 librime 源码调研：输入内核、候选窗渲染与主题化边界

> **阶段**：只读源码调研；未构建、未运行、未改任何配置。
> **快照**：`rime/weasel@3c7b5a5fbd08441d3016fc187559304074ffca2e`（0.18.0）；`rime/librime@d7292702c7177d080fca037bb372146c5fb4df5b`（CMakeLists 版本 1.19.0，`librime/CMakeLists.txt:12`）。
> **引用约定**：下文路径相对 `research/upstream/`；行号只对上述两个快照负责。上下文清楚时 `weasel/` 下的长路径简写为文件名（如 `WeaselPanel.cpp` = `weasel/WeaselUI/WeaselPanel.cpp`，`RimeWithWeasel.cpp` = `weasel/RimeWithWeasel/RimeWithWeasel.cpp`，`CandidateList.cpp` = `weasel/WeaselTSF/CandidateList.cpp`）；librime 路径保持完整。
> **克隆状态**：`weasel/librime`、`weasel/plum`、`librime/deps/*` 目前为空目录；`librime/plugins` 只有框架（`CMakeLists.txt`、`plugin.cc`、`plugins_module.cc`）。所以本文的构建/工具链结论来自仓库脚本与 README，**没有实际构建验证**。

## 0. 结论速览

- **Weasel 是两进程架构**：`WeaselTSF`（`weasel*.dll`，进程内 TSF 文本服务）负责按键、组字、行内预编辑、语言栏和**候选窗**；`WeaselServer`（常驻 exe）在输入运行时承载 `librime`、处理 IPC、托盘与通知提示（`WeaselDeployer` 另载一份用于部署/预览）。`RimeWithWeasel` 是两者之间的 Rime 适配层，`WeaselIPC`/`WeaselIPCServer` 是管道客户端/服务端，`WeaselUI` 是可被 TSF、Server、Deployer 共用的静态渲染库。
- **候选窗实际由 TSF 进程内的 `WeaselUI` 绘制**：`CCandidateList` 自己持有 `weasel::UI`，组字时 `Show`（`weasel/WeaselTSF/CandidateList.cpp:201-219,286-323`）；Server 侧的 `m_ui` 在普通组字时只被 `Hide()+Update()`，只在 `_ShowMessage` 里 `ShowWithTimeout` 显示部署/方案/开关提示（`weasel/RimeWithWeasel/RimeWithWeasel.cpp:525-560,729-735,1462-1467`）。这是 0.18.0 移除 WeaselIME、统一 TSF 并重写 DirectComposition 结果（`weasel/CHANGELOG.md:8,26`）。
- **现有渲染是“纯色 D2D 画刷 + 圆角路径 + 高斯模糊阴影”**：支持 22 个颜色键、三组字体、布局/间距/圆角/阴影/四态图标；没有图片、渐变、逐候选富内容、文本描边/阴影、连续动效。唯一近似动效是点击时 1000ms 的标记条缩放（`weasel/WeaselUI/WeaselPanel.cpp:1188-1201,1268-1274`）。新增图片/渐变是**前端局部改造**，可不动 librime；动效需要新增时钟/重绘生命周期。
- **librime 可独立链接为输入内核**：C API `rime_get_api()`（`librime/src/rime_api.h:303-567`）；Weasel 只让 `WeaselServer`、`WeaselDeployer` 链接 `rime`（`weasel/WeaselServer/xmake.lua:5`、`weasel/WeaselDeployer/xmake.lua:5`），TSF 完全不连 librime（`weasel/WeaselTSF/xmake.lua:5`）。**词库、方案、部署数据、插件、UI/主题都不属于 librime 二进制本身**。
- **主题令牌现有通道**：`weasel.custom.yaml` 的 `patch` → 编译后的 `weasel` 配置 → `LoadWeaselUIStyle()` → `UIStyle` → Boost 序列化文本经命名管道 → TSF 的 `_cand->style()` → `_ui->style()` → D2D。要传图片/渐变/动效，需要扩这条链，或在 TSF/WeaselUI 里新增一条主题文件通道。
- **路线判断（基于源码阅读）**：要完整可用输入法，fork Weasel/WeaselUI 的起点远高于“只链 librime 自研前端”，因为难点不在引擎而在 TSF 宿主兼容、候选窗生命周期、安装注册和升级；纯 librime + 自研前端只在主题视觉明显超出 WeaselUI 可改范围、且愿意承担 TSF 宿主工程时才划算。自研前端可直接重画主题，但必须自己重做 TSF 集成。

## 1. Weasel 项目结构与数据流

### 1.1 模块分工

| 模块 | 产物/角色 | 关键事实与入口 |
| --- | --- | --- |
| `WeaselTSF` | `weasel.dll`/`weaselx64.dll`（TSF 文本服务） | 实现 `ITfTextInputProcessorEx`、`ITfKeyEventSink`、`ITfThreadMgrEventSink`、`ITfCompositionSink`、`ITfTextEditSink`、`ITfTextLayoutSink`、`ITfDisplayAttributeProvider` 等（`WeaselTSF/WeaselTSF.cpp:60-70`）；自己持有 `CCandidateList` 与候选 `UI`（`WeaselTSF/CandidateList.h:80`）。静态依赖仅 `WeaselIPC`、`WeaselUI`（`WeaselTSF/xmake.lua:2-6`）。 |
| `WeaselServer` | 常驻 `WeaselServer.exe` | 创建 `WeaselServerApp`：`RimeWithWeaselHandler(&m_ui)` → `m_ui.Create` → `Initialize` → 托盘 → IPC 消息循环（`WeaselServer/WeaselServerApp.cpp:5-12,16-66`）。链接 `rime`（`WeaselServer/xmake.lua:5`）。 |
| `WeaselIPC` | 客户端静态库 + `include/WeaselIPC.h` 协议 | `Client`/`ClientImpl`、`PipeChannel`、`ResponseParser`、`ContextUpdater`、`Styler`、`Configurator`、`Committer`、`ActionLoader`。解析器按首段动作注册：`action`、`commit`、`ctx`、`status`、`config`、`style`（`WeaselIPC/Deserializer.cpp:13-28`）。 |
| `WeaselIPCServer` | 服务端静态库 | 命名管道监听、每连接工作线程、命令分派；全局 `g_api_mutex` 串行化所有请求（`WeaselIPCServer/WeaselServerImpl.cpp:181-195,393-419,424-454`）。 |
| `RimeWithWeasel` | rime 适配层（静态库，只进 Server/Deployer） | `RimeWithWeaselHandler : weasel::RequestHandler`（`include/RimeWithWeasel.h:42-72`）：`_Setup` 填 `RimeTraits`、`AddSession` 创建 Rime 会话、`ProcessKeyEvent` 调 `process_key`、`_Respond` 把 commit/status/context/style 写成文本响应、`LoadWeaselUIStyle` 读样式。 |
| `WeaselUI` | 静态渲染库（TSF、Server、Deployer 预览共用） | `UI`→`WeaselPanel`→`D2D`/`Layout`；链接 `d2d1/dwrite/dxgi/d3d11/dcomp/windowscodecs`（`WeaselUI/xmake.lua:2-4`）。**无任何 `rime_api` 引用**（grep 结果为空）。 |
| `WeaselDeployer` | 设置/词典工具 + 部署入口 | 通过 `RimeLeversApi` 写 `weasel.custom.yaml`/方案配置；`/deploy` 调用 `rime->deploy()` 与 `deploy_config_file("weasel.yaml","config_version")`（`WeaselDeployer/Configurator.cpp:150-190`）；也内嵌 `weasel::UI` 做样式预览（`WeaselDeployer/UIStyleSettingsDialog.cpp:252-259,463-476`）。 |
| `WeaselSetup` | 安装/语言配置工具 | 修改安装时（`_has_installed`）异步重启 `WeaselServer.exe /q` → 启动 → `WeaselDeployer.exe /deploy`（`WeaselSetup/WeaselSetup.cpp:140-151`）；安装器写 `HKLM\...\Run` 自启并启动 Server（`weasel/output/install.nsi:337-339`）。 |
| `WeaselService` | SCM 服务封装（现存代码） | 当前 `WeaselServer.cpp` 的 `_tWinMain` 没有调用 `WeaselService::Run`；实际常驻方式是用户会话进程 + 安装器自启 + TSF 按需拉起（见 §5）。 |

> 体量参考（仅 `.cpp/.h` 行数，粗略）：`WeaselTSF` 7333、`WeaselUI` 4860、`WeaselDeployer` 3659、`WeaselServer` 2125、`RimeWithWeasel` 1607、`WeaselSetup` 1285、`WeaselIPC` 965、`WeaselIPCServer` 737。

### 1.2 一次按键的完整链路（按键 → 候选）

1. TSF 的 `OnTestKeyDown`/`OnKeyDown` 调 `_ProcessKeyEvent`；`ConvertKeyEvent` 转成 Rime/ibus 风格 `KeyEvent`，`m_client.ProcessKeyEvent(ke)` 返回是否吃掉（`WeaselTSF/KeyEventSink.cpp:11-63,86-115`）。
2. `ClientImpl::ProcessKeyEvent` → `_SendMessage(WEASEL_IPC_PROCESS_KEY_EVENT, keyEvent, session_id)`（`WeaselIPC/WeaselClientImpl.cpp:58-65,193-202`）。消息是 `PipeMessage{Msg,wParam,lParam}` 加可选宽字符 body（`include/WeaselIPC.h:43-47`）；管道名为 `\\.\pipe\<user>\WeaselNamedPipe`（`include/WeaselIPC.h:178-185`），默认 64KB 缓冲（`include/PipeChannel.h:87-90`），一次 `Transact` = 写请求 + 阻塞读响应（`include/PipeChannel.h:120-125`）。
3. 服务端 `HandlePipeMessage` 在 `g_api_mutex` 下分派到 `OnKeyEvent`（`WeaselIPCServer/WeaselServerImpl.cpp:181-195,231-242,393-419`）。`RimeWithWeaselHandler::ProcessKeyEvent` 调 `rime_api->process_key(session_id, keycode, expand_ibus_modifier(mask))`（`RimeWithWeasel/RimeWithWeasel.cpp:266-294`），随后 `_Respond()` 写响应、`_UpdateUI()` 刷新提示状态。
4. `_Respond` 依次取 `get_commit`、`get_status`、`get_context`（`RimeWithWeasel.cpp:748-798`），生成 `action=...` 头行和 `key=value` 行：`ctx.preedit=...`、`ctx.preedit.cursor=...`；候选整体用 `boost::archive::text_woarchive` 序列化为 `ctx.cand=<CandidateInfo>`（`RimeWithWeasel.cpp:894-902`）；`config.inline_preedit=...`；`style=<UIStyle>`（`RimeWithWeasel.cpp:906-921`，**会话内只在 `__synced==false` 时发一次**）。
5. 服务端在 `eat` 回调里把 body 追加到通道缓冲，返回 DWORD 结果后由 `_Send` 一次写出；客户端 `_ReceiveResponse` 读到 `ERROR_MORE_DATA` 时把剩余 body 读入缓冲（`include/PipeChannel.h:151-182`、`WeaselIPC/PipeChannel.cpp:88-102`）。
6. TSF 的 `_UpdateComposition` 请求编辑会话（`WeaselTSF/Composition.cpp:392-400`）；`DoEditSession` 里 `ResponseParser` 解析 `commit/ctx/status/config/style`（`WeaselTSF/EditSession.cpp:6-69`、`WeaselIPC/ResponseParser.cpp:21-69`）。随后：提交文本插入 TSF 组合；`_UpdateUI(*context, _status)` → `CCandidateList::UpdateUI` → `_ui->Update(ctx,status)` → 候选窗 `Show(status.composing)`（`WeaselTSF/CandidateList.cpp:201-219,369-371`）。
7. 鼠标路径反向闭环：`WeaselPanel` 把选择/悬停/翻页经 `UICallbackFunc` 交给 `CCandidateList::StartUI` 设置的回调（`WeaselPanel.cpp:683-697,1036-1048`；`CandidateList.cpp:304-308,448-458`），回调再调 `Client::SelectCandidateOnCurrentPage/HighlightCandidateOnCurrentPage/ChangePage` → 同一条 IPC → `RimeWithWeasel.cpp:314-346` 的 Rime API。`Select` 后 TSF 还发一个合成 `VK_SELECT` 再走一次按键/响应闭环（`CandidateList.cpp:397-408`）。
8. 候选来源：`_GetCandidateInfo` 把 `ctx.menu.candidates[i].text/comment` 与 `ctx.select_labels`（或 `select_keys`，否则数字）填进 `CandidateInfo.candies/comments/labels`（`RimeWithWeasel.cpp:454-477`）；`CandidateInfo` 定义见 `include/WeaselIPCData.h:71-121`，不含图片或富媒体。

### 1.3 候选窗在 TSF 还是 Server？

- **Server 侧**：`WeaselServerApp` 构造 `m_handler(std::make_unique<RimeWithWeaselHandler>(&m_ui))` 并 `m_ui.Create`；`WeaselUI` 链接进 `WeaselServer`（`WeaselServerApp.cpp:5-6,36-39`）。但 `RimeWithWeaselHandler::_UpdateUI` 只调用 `_GetStatus()` 后 `m_ui->Hide(); m_ui->Update(weasel_context, weasel_status);`，而 `weasel_context` 几乎为空；`_ShowMessage()` 是唯一 `ShowWithTimeout` 路径（`RimeWithWeasel.cpp:525-560,677-739`）。`_GetContext()` 在 1474 行有定义，但当前源码没有调用点——像是 0.18 移除 WeaselIME 后的遗留。
- **TSF 侧**：`CCandidateList` 自己 `make_unique<UI>()`（`CandidateList.cpp:11-13`），每个 TSF 实例（即每个宿主进程里）一份；`StartUI()` 建 Topmost 窗口并预热渲染（`CandidateList.cpp:286-323,364-367`），`_StartComposition` 每次组字都调 `StartUI`（`Composition.cpp:62-73`），`UpdateUI` 在 `status.composing` 时 `Show`。`style()` 返回 `_style`，在 `StartUI` 时复制进 `_ui->style()`（`CandidateList.h:66,89`；`CandidateList.cpp:240-243,314`）。
- **后果**：0.18.0 下，候选像素的绘制发生在**使用输入法的任意宿主进程**（`weaselx64.dll` 被加载进 Word、浏览器等），而不在 `WeaselServer`；每个宿主进程各自持有 D2D 设备和面板资源。Server 的 `WeaselUI` 实例只用于提示（部署/方案切换等），也做预热。**这一点是静态阅读结论，运行时未验证**（见 §7）。

## 2. 候选窗渲染（WeaselUI）与主题化改造点

### 2.1 绘制链与已支持的样式

- **对象关系**：`UI` 是 facade（`include/WeaselUI.h:25-67`），`UIImpl` 持 `WeaselPanel`（`WeaselUI/WeaselUI.cpp:6-35`）；`WeaselPanel` 持 `an<D2D> m_pD2D` 与 `the<Layout> m_layout`（`WeaselUI/WeaselPanel.h:107-108`），每窗口一份 D2D。
- **重绘入口**：`UI::Update` 先比较 `Context`/`Status`，相同就提前返回（`WeaselUI.cpp:55-69`）；`Refresh()` 重新 `_CreateLayout()`→`DoLayout()`→`_ResizeWindow()`（尺寸不变时走快速路径）→`_Reposition()`→`InvalidateRect`（`WeaselPanel.cpp:332-363`）。`WM_PAINT` 进 `DoPaint()`（`WeaselPanel.cpp:1232-1233,459-550`）。
- **`DoPaint` 顺序**：`BeginDraw`/透明 `Clear` → 背景 `_HighlightRect(GetContentRect(), round_corner_ex, border, back_color, shadow_color, border_color)` → 预编辑（`_DrawPreedit`）→ 辅助提示 → 候选（`_DrawCandidates`）→ 状态图标 → `EndDraw` → `swapChain->Present(1,0)`（`WeaselPanel.cpp:459-550`）。
- **候选绘制**：`_DrawCandidates`（`WeaselPanel.cpp:659-790`）先从 `m_ctx.cinfo` 取 candies/comments/labels；先一遍只画候选阴影（686-691），再画 hover 半透明（692-697），最后逐个候选画 label/candidate/comment 与高亮底/边框（711-740），再画 `hilited_mark_color` 标记条或 `mark_text`（742-788）。`_GetInflatedCandRect` 用 `hilite_padding_x/y` 加内边距（643-657）。
- **预编辑**：`_DrawPreedit` 把 preedit/aux 拆成 before/hilited/after 三段，高亮段用 `hilited_back_color`/`hilited_shadow_color` 画圆角块，文字用 `text_color`/`hilited_text_color`（`WeaselPanel.cpp:552-641`）。页面箭头由 `prevpage_color`/`nextpage_color` 控制（617-637）。
- **颜色/画刷**：`D2D::SetBrushColor` 只有一个 `ID2D1SolidColorBrush`（`WeaselUI/d2d.h:170`；`d2d.cpp:325-326,565-574`）；`D2D::DrawTextLayout` 也复用此画刷（`d2d.cpp:1061-1068`）。颜色内部是 ABGR；`_HighlightRect` 的 `back_color/shadow_color/border_color` 都是单一值（`WeaselPanel.cpp:840-864`）。
- **圆角**：`D2D::CreateRoundedRectanglePath` 用三次贝塞尔手绘每角，半径钳到短边一半（`d2d.cpp:909-994`）；是否圆角由 `IsToRoundStruct` 的四个布尔决定，`StandardLayout::_PrepareRoundInfo` 根据 `inline_preedit`、候选位置和背景几何计算（`StandardLayout.cpp:244-370`）。高亮圆角用 `round_corner`（别名 `hilited_corner_radius`），背景圆角用 `corner_radius`（回退 `round_corner`）（`RimeWithWeasel.cpp:1287-1292`）。
- **阴影**：`FillGeometry(..., to_blur=true)` 建 `ID2D1BitmapRenderTarget`，画圆角矩形，套 `CLSID_D2D1GaussianBlur`（标准差 = `shadow_radius * dpi`），按 `shadow_offset_x/y` 偏移后 `DrawImage`；`shadow_radius==0` 不画（`d2d.cpp:996-1058`）。`Layout` 为阴影/边框预留 `offsetX/offsetY`（`Layout.cpp:50-60`），`_Reposition` 处理偏移与贴边（`WeaselPanel.cpp:866-934`）。没有 spread、内外阴影、文本阴影或阴影渐变。
- **字体**：三组 `font_face/label_font_face/comment_font_face` 与 `*_point`；文字/序号/注释/预编辑各一个 `IDWriteTextFormat1`（`d2d.cpp:519-551`）。`font_face` 是逗号分隔回退列表，可带 `:medium`/`:bold`/`:italic`/`:expanded` 等权/形/宽标签（`d2d.cpp:612-735`）。`GetOrCreateTextFormat` 用 32 项缓存（`d2d.h:173-181`；`d2d.cpp:423-517`）。字号按 `dpiY/72`、布局按 `dpiY/96` 缩放（`d2d.cpp:576-610`）；`Layout` 构造时把几何字段按布局比例缩放（`Layout.cpp:24-43`）。
- **文本渲染**：`_TextOut` 每次调用都新建 `IDWriteTextLayout`（不缓存），用 `GetOverhangMetrics` 修偏移量，`DrawTextLayout` 带 `ENABLE_COLOR_FONT`（`WeaselPanel.cpp:792-838`；`d2d.cpp:1061-1068`）。测量同理：`D2D::GetTextSize` 每次新建 layout 再 `GetMetrics`（`d2d.cpp:737-792`），`StandardLayout::RecalculateSizes` 在每次 refresh 为所有候选、注释、序号与 preedit 重新测量（`StandardLayout.cpp:58-102`）。
- **图标**：只有四态（中/英/全角/半角），来自 schema 的 `schema/icon|ascii_icon|full_icon|half_icon`（服务端从用户/共享数据目录解析，见 §2.2）或内置资源；`HICON` 经 WIC 转 `ID2D1Bitmap1`，只缓存最近一个（`WeaselPanel.cpp:502-528`；`d2d.cpp:840-907`）。图标尺寸是 `GetSystemMetrics(SM_CXICON)`（`Layout.h:9-10`）。
- **布局**：`_CreateLayout` 按 `layout_type` 选 `HorizontalLayout`/`VerticalLayout`/`VHorizontalLayout`（竖向文字），全屏再由 `FullScreenLayout` 包装（`WeaselPanel.cpp:276-299`）；各布局自己算预编辑、候选、注释、页码、图标、mark 的矩形与内容尺寸（如 `HorizontalLayout.cpp:6-160`、`StandardLayout.cpp:104-166,487-521`）。`GetRoundInfo(i)` 提供给候选/预编辑的圆角规则（`WeaselPanel.cpp:675-681`）。
- **窗口/合成**：`WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST | WS_EX_NOREDIRECTIONBITMAP` 的 popup（`WeaselPanel.cpp:409-415`）；D2D 用 `CreateSwapChainForComposition`（2 缓冲、`DXGI_FORMAT_B8G8R8A8_UNORM`、预乘 alpha）+ `IDCompositionTarget/Visual` 挂到窗口（`d2d.cpp:249-319`）。
- **设备选型（重要）**：`DeviceResources` 默认先用 **WARP 软件光栅化**创建 D3D11 设备，失败才回退硬件（`d2d.cpp:58-86`），注释明确说“避免把宿主进程的硬件图形驱动加载进来”；D2D 工厂是 `SINGLE_THREADED`（`d2d.cpp:95-97`）。设备资源每进程共享（`DeviceResources::Get()`），每窗口各自建 device context/swapchain（`d2d.cpp:221-247`）；设备丢失有重置/恢复路径（`WeaselPanel.cpp:343-351,467-475,531-549`）。

### 2.2 `style` / `preset_color_schemes` 如何加载

1. **配置来源**：用户目录 `WeaselUserDataPath()` 来自 `HKCU\Software\Rime\Weasel\RimeUserDir`，缺省 `%AppData%\Rime`；共享数据是 exe 旁的 `data`（`RimeWithWeasel/WeaselUtility.cpp:6-31`）。`weasel.yaml` 的默认样式在 `weasel/output/data/weasel.yaml:18-62`，颜色方案示例从 64 行起。用户通过 `weasel.custom.yaml` 的顶层 `patch:` 覆盖；部署时 `config_file_update` 把资源与 `.custom` 的 `patch` 自动合并编译（`librime/src/rime/config/auto_patch_config_plugin.cc:18-36`；`librime/src/rime/lever/deployment_tasks.cc:441,479` 的 `ConfigNeedsUpdate`/`ConfigFileUpdate::Run`），产物在 staging（`build/`）后由 `config_open("weasel")` 读取。
2. **启动加载**：`RimeWithWeaselHandler::Initialize` 在 `rime_api->initialize`、`start_maintenance` 之后 `config_open("weasel")`，调 `_UpdateUIStyle(&config, m_ui, true)`（即 `LoadWeaselUIStyle`）并读取 `style/color_scheme_dark`（系统当前暗色时再套暗色方案）；随后 `m_base_style = m_ui->style()`，再 `m_ui->Refresh(); m_ui->Hide()` 预热（`RimeWithWeasel.cpp:103-149`）。`UpdateColorTheme()` 在系统明暗切换时重走同一流程（`RimeWithWeasel.cpp:232-264`，由 `WM_SETTINGCHANGE`/`WM_DWMCOLORIZATIONCOLORCHANGED` 触发，`WeaselIPCServer/WeaselServerImpl.h:28-29`、`cpp:56-65`）。
3. **`LoadWeaselUIStyle`**：读取 `style/font_face`、`label_font_face`、`comment_font_face`、`font_point` 等（`RimeWithWeasel.cpp:1120-1153`）；`style/preedit_type`、`antialias_mode`、`hover_type`、`layout/align_type` 等枚举；`style/inline_preedit`、`horizontal`、`fullscreen`、`vertical_text*` 等布尔；`label_format`/`mark_text`；`layout/min_width|max_width|min_height|max_height|border|margin_x|margin_y|spacing|candidate_spacing|hilite_spacing|hilite_padding_x|hilite_padding_y|shadow_radius|shadow_offset_x|shadow_offset_y|hilited_corner_radius|round_corner|corner_radius|baseline|linespacing`；`layout/type` 最后覆盖 `horizontal` 的结果；并有 `hilite_padding`、`border_width` 等回退别名（`RimeWithWeasel.cpp:1158-1343`）。
4. **颜色**：`_UpdateUIStyleColor` 取 `style/color_scheme`（或显式传入的 `color`），在 `preset_color_schemes/<name>/` 下读 `color_format`（`abgr` 默认 / `argb` / `rgba`），再读 22 个键（`back_color`、`shadow_color`、`prevpage_color`、`nextpage_color`、`text_color`、`candidate_text_color`、`candidate_back_color`、`border_color`、`hilited_text_color`、`hilited_back_color`、`hilited_candidate_*`、`label_color`、`hilited_label_color`、`comment_text_color`、`hilited_comment_text_color`、`hilited_mark_color`），缺省值有继承/混合规则（例如 `candidate_text_color` 回退 `text_color`、`hilited_back_color` 回退 `back_color`、`label_color` 回退候选文字/背景混合）（`RimeWithWeasel.cpp:1357-1416`；键表见 `include/WeaselStyleColor.h:109-134`；解析见同文件 28-106）。完整键表与界面编辑器共用的定义在 `include/WeaselStyleKeys.h:104-301`（`style/color_scheme`、`color_scheme_dark` 等）。
5. **按方案覆盖**：切换方案时 `_GetStatus` 发现 `schema_id` 变化会调 `_LoadSchemaSpecificSettings`：`schema_open(schema_id)`，先 `m_ui->style() = m_base_style`，再 `LoadWeaselUIStyle(&schema_config, m_ui, false)` 叠加方案内 `style/*`；颜色按 `style/color_scheme`（暗色时 `color_scheme_dark`）先在方案配置的 `preset_color_schemes/<name>` 找，找不到再回 `config_open("weasel")` 找；图标也从方案配置的 `schema/*_icon` 解析，优先用户目录、再共享目录（`RimeWithWeasel.cpp:562-625,1449-1468`）。方案级配置因此可以覆盖主题（而不仅 `weasel.custom.yaml`）。
6. **传给 TSF**：`session_status.style` 被 `boost::archive::text_woarchive` 写成 `style=` 行（仅 `__synced==false`；`AddSession`、方案切换、`Initialize`、`UpdateColorTheme` 会把 `__synced=false`）（`RimeWithWeasel.cpp:912-921,204,259,1449-1451`）。TSF `ResponseParser` 的 `Styler` 反序列化到 `_cand->style()`（`WeaselIPC/Styler.cpp:11-21`；`WeaselTSF/EditSession.cpp:11-14`），`StartUI` 时复制给 `_ui->style()`（`CandidateList.cpp:314`）；`WeaselPanel::Refresh` 发现 `m_ostyle != m_style` 就重建 DWrite 格式（`WeaselPanel.cpp:338-341`）。
7. **预览**：Deployer 的样式设置用 `LoadWeaselUIStyle` 加载配置并应用内存内 overrides（`WeaselDeployer/UIStyleSettings.cpp:265-323`），对话框持有一个 `weasel::UI` 做实时预览（`UIStyleSettingsDialog.cpp:252-259,463-476`）。因此改样式加载/渲染会影响这个预览。

### 2.3 要支持图片 / 渐变 / 更复杂动效，改哪里？

| 能力 | 主要改动位置 | 粗略成本 | 说明 |
| --- | --- | --- | --- |
| 只换颜色/字体/现有几何 | 无代码，只写 `weasel.custom.yaml` 或方案配置 | 0 | 现有 22 色 + 字体 + 布局键即可；已验证的皮肤生成器即走此路。 |
| 纯色渐变背景/高亮 | `D2D` 增加渐变画刷（`ID2D1LinearGradientBrush`/`RadialGradientBrush`）；`WeaselPanel::_HighlightRect` / `DoPaint` / `_DrawCandidates` 改用“画刷或纯色”接口；`UIStyle`/加载/序列化增加 stops；生成器与预览同步 | S–M | D2D 支持成熟；需要设计 token 表达（stops、角度/中心）及渐变是否逐候选/仅背景。涉及 IPC 结构改动时两端必须同版本。 |
| 静态背景图/边框图/9-slice | `D2D` 增加 WIC 解码缓存 + `ID2D1Bitmap1`（或 bitmap brush）；`DeviceResources` 已有 `wicFactory`（`d2d.h:77`）；`D2D::FillGeometry` 加图片/圆角裁剪（`PushLayer`+几何或九宫格）；`Layout` 增加内容 inset、底图尺寸对 `offsetX/offsetY`/窗口尺寸的影响；`StandardLayout` 等布局与命中测试（`_GetInflatedCandRect`、`OnLeftClickUp`）跟随 | M | 现有 WIC 只用于 HICON（`d2d.cpp:840-907`）；需处理 DPI、缓存、多状态图、阴影与圆角裁切、背景透明。图片以文件路径传（参照 schema icon 的解析，`RimeWithWeasel.cpp:600-622`）或由 TSF 直接读主题文件。 |
| 每候选/每状态的图片、图标 | 服务端 `_GetCandidateInfo`/`CandidateInfo` 只能给 text/comment/label（`RimeWithWeasel.cpp:454-477`；`WeaselIPCData.h:71-121`）；Rime C API 的 `RimeCandidate` 也只有 text/comment（`librime/src/rime_api.h:131-135`） | M–L | 装饰性背景可纯前端加；**按候选内容贴图**需要扩展 Weasel 数据协议，甚至改 librime 的 Candidate/C API；不建议在主题层硬做。 |
| 标记/高亮/阴影的更多形态 | `_HighlightRect`/`FillGeometry` 的 `IsToRoundStruct`、`round_corner*`、`shadow_radius/offset`、`mark_text` 已支持有限变体；阴影是单个实色圆角矩形高斯模糊（`d2d.cpp:996-1058`）；无 spread、无图片阴影、无文本阴影 | S–M | 可以把“阴影”换成 D2D 阴影效果/位图 alpha 阴影；同时要改 `Layout` 预留的 `offsetX/offsetY` 与 `_Reposition` 的定位（`Layout.cpp:50-60`；`WeaselPanel.cpp:866-934`），否则会被窗口裁掉或贴边错位。 |
| 连续动效（渐变流动、背景呼吸、弹出/切换动画） | `WeaselPanel` 增加帧时钟/Timer + `InvalidateRect`/`DoPaint`；或 DComp 层动画（现成 `IDCompositionTarget/Visual`，`d2d.cpp:296-319`，但未写动画代码）；生命周期需覆盖 `Hide`/`Destroy`/焦点离开/设备丢失/DPI 变化；TSF 线程消息循环 | M–L | 目前只有 `AUTOHIDE_TIMER` 与点击后的 `AUTOREV_TIMER`（`WeaselPanel.cpp:1268-1281`），没有帧循环。`Present(1,0)` 是同步垂直同步（`WeaselPanel.cpp:539`）；D2D 工厂单线程（`d2d.cpp:95-97`）；`Present` 每帧重画时，`_TextOut` 的 `CreateTextLayout` 与每候选的 path geometry 都要重建（`WeaselPanel.cpp:802-832`；`d2d.cpp:909-994,996-1058`）。**整窗 DComp transform/opacity 动画**可能比每帧重画 D2D 便宜；候选内部动效仍需重画。 |
| 更强的主题模型（任意布局/Web 式排版） | 不只是在 `WeaselUI` 加几个字段，而是换渲染器/前端：D2D 当前是硬编码的横向/纵向/竖向文字布局（`WeaselPanel.cpp:276-299`；各 `*Layout.cpp`），没有 CSS 布局、流式富文本或网页视图 | L | 若需要 Web 式主题，优先考虑“librime + 自研前端（可选 WebView2/自绘）”路线；fork WeaselUI 到那一步的代价接近重写。 |

**可行性结论**：静态图片/渐变/9-slice 属于“有限扩展现有 D2D 渲染器”，可行且与输入引擎解耦；连续动效可行但需新增时钟与资源生命周期，并在 WARP 软件渲染前提下评估 CPU/功耗；逐候选富内容与网页式布局不建议在现有 `UIStyle`/`Layout` 上硬加。

### 2.4 是否独立于输入引擎可改？

- **是**：`WeaselUI` 只依赖 `UIStyle/Context/Status`（`include/WeaselIPCData.h`）、`WeaselUtility` 等，不 include `rime_api.h`，也不链接 `rime`（`WeaselUI/xmake.lua` 的链接列表；grep `rime` 无结果）。`WeaselTSF` 同样不链接 rime，只依赖 `WeaselIPC` 与 `WeaselUI`。
- **但有限制**：候选窗的输入数据由服务端从 librime `RimeContext` 抽取，C API 只给 text/comment/label；主题可自由改**外观**，不能凭空获得**更丰富的语义内容**。UI 修改仍需遵守 TSF 的组字/候选窗生命周期与 IPC `style` 同步；若新增 `UIStyle` 字段，`WeaselIPCData.h` 的 `operator!=` 与 Boost `serialize`（`include/WeaselIPCData.h:370-431,433-510`）必须同步改，Server/TSF 必须同版本发布。

## 3. librime：API、关键概念、独立链接与边界

### 3.1 关键概念与 C API

- **C API 头文件**：`librime/src/rime_api.h`（647 行）；`rime_get_api()` 返回版本化函数表 `RimeApi`（`rime_api.h:303-567`）。旧式裸函数（`RimeSetup` 等）在 `rime_api_impl.h`/`rime_api_deprecated.h`，当前 Weasel 全用 `rime_get_api()` 表。头文件按 `data_size`/`RIME_STRUCT`/`RIME_API_AVAILABLE` 做前向兼容（`rime_api.h:60-81,571-572`）。
- **`RimeTraits`**：`shared_data_dir`、`user_data_dir`、`prebuilt_data_dir`、`staging_dir`、`distribution_name/code_name/version`、`app_name`（建议 `rime.x`）、`modules`、日志项（`rime_api.h:90-121`）。本仓库没有另一个 C++ “Traits” 类；`Traits` 就是该 C 结构，`setup()` 必须最先调用（`rime_api.h:306-309`）。Weasel 的 `_Setup` 填的正是它（`RimeWithWeasel.cpp:85-101`）。
- **Session**：C 侧 `RimeSessionId` 是不透明整数（`rime_api.h:57`）；`create_session/destroy_session/find_session/cleanup_*`（349-355）。C++ 侧 `rime::Session` 包住一个 `Engine`，持有 `commit_text_` 与最近活跃时间（`librime/src/rime/service.h:32-55`；`service.cc:17-65`），`Service` 用 map 管理并回收超时会话（`service.cc:128-147`，`kLifeSpan=300s`）。**每个会话有自己的 schema、context、选项/属性**。
- **Engine/管线**：`Engine::Create()` 建 `ConcreteEngine`，按方案配置的 `engine/processors`、`engine/segmentors`、`engine/translators`、`engine/filters` 实例化组件，另有 `Switcher` 与 `shape_formatter/shape_processor`（`librime/src/rime/engine.cc:129-131,559-615`）；所以**方案 YAML 决定输入算法链路**，librime 是通用组件框架。
- **Context**：C++ `rime::Context`（`context.h:19-118`）持 input、caret、`Composition`（含各段候选菜单）、commit_history、options、properties、以及提交/选择/更新等信号。C 的 `RimeContext`（`rime_api.h:159-167`）是某一时刻的快照：`RimeComposition`（长度/光标/选区/preedit 字符串，123-129）、`RimeMenu`（page_size/page_no/is_last_page/highlighted_candidate_index/num_candidates/candidates/select_keys，137-145）、`commit_text_preview`、`select_labels`。`RimeGetContext` 只按当前段的 `selected_index` 和 `schema->page_size()` 取一页候选（`rime_api_impl.h:216-287`）。
- **Candidate**：C++ `rime::Candidate`（`candidate.h:15-50`）核心是 `type/start/end/quality` 与 `text()/comment()/preedit()`；C 的 `RimeCandidate{text, comment, reserved}`（`rime_api.h:131-135`）。没有 image/icon/颜色字段。
- **Status**：C `RimeStatus` 给 `schema_id/schema_name/is_disabled/is_composing/is_ascii_mode/is_full_shape/is_simplified/is_traditional/is_ascii_punct`（`rime_api.h:182-194`）；Weasel 的 `Status` 是另一个前端结构（`WeaselIPCData.h:152-188`），由 `_Respond` 转换而来（`RimeWithWeasel.cpp:764-795`）。
- **输入/输出 API**：`process_key`、`commit_composition`、`clear_composition`（`rime_api.h:357-363`）；`get_commit/get_context/get_status` 及其 `free_*`（364-374）；`select_candidate_on_current_page`、`highlight_candidate_on_current_page`、`change_page`、`candidate_list_begin/next`、`get_candidate_preview`（488-557）；运行选项 `set_option/get_option/set_property/get_property`（375-387）。
- **配置 API**：`schema_open`/`config_open`、`config_get_*`、`config_begin_map/next/end`、`config_get_cstring` 等（`rime_api.h:396-415`）；另有 `rime_levers_api.h` 的 `RimeLeversApi` 用于改设置、选方案、用户词典管理（`librime/src/rime_levers_api.h:25-88`）。Weasel 的样式/图标/方案设置就是通过这两套配置 API 读写的（`RimeWithWeasel.cpp:120,568,582,662`；`WeaselDeployer/UIStyleSettings.cpp:8-12`）。

### 3.2 Weasel 如何调用 librime

- **初始化**：`rime_get_api()` → `_Setup()` 调 `setup(&weasel_traits)`、`set_notification_handler(OnNotify)` → `Initialize()` 调 `initialize(NULL)`、`start_maintenance(False)` + `join_maintenance_thread()`（`RimeWithWeasel.cpp:30-54,85-117`）。`app_name="rime.weasel"`，共享/用户目录来自 `WeaselSharedDataPath()/WeaselUserDataPath()`，`prebuilt_data_dir=shared_data_dir`（`RimeWithWeasel.cpp:87-99`）。
- **会话映射**：Weasel 自己的 `WeaselSessionId`（IPC 层，`DWORD`）→ `SessionStatusMap` 里保存 `RimeSessionId` 与 `UIStyle/Status`（`include/RimeWithWeasel.h:25-35,94-102`）；`AddSession` 调 `rime_api->create_session()`，`RemoveSession` 调 `destroy_session`（`RimeWithWeasel.cpp:168-230`）。
- **按键与结果**：`process_key` 的返回值就是 IPC `ProcessKeyEvent` 的返回值（TSF 据此决定是否吃掉按键）；随后 `_Respond` 用 `get_commit/get_status/get_context` 抽取并序列化；`_GetCandidateInfo` 中 `select_labels` 有 API 可用性判断（`RIME_STRUCT_HAS_MEMBER(ctx, ctx.select_labels)`；`RimeWithWeasel.cpp:465-472`）。`_UpdateUI` 用 `get_status` 刷新状态并触发方案切换/提示。
- **选项/属性**：`set_option` 用于 `ascii_mode`、`inline_preedit`、`soft_cursor`、`vim_mode`、`app_options` 等（`RimeWithWeasel.cpp:276-288,436-451,493-509,627-675`）；`get_property(session,"client_app")` 读客户端名（`RimeWithWeasel.cpp:69-83,627-637`）。
- **部署**：`WeaselDeployer` `Initialize()` 调 `rime_get_api()->setup` + `deployer_initialize(NULL)`（`WeaselDeployer/Configurator.cpp:68-87`）；`UpdateWorkspace()` 调 `rime->deploy()` 和 `deploy_config_file("weasel.yaml","config_version")`（176-181）。`WeaselServer` 在维护开始前 `finalize()`、结束后 `initialize()` 重载（`RimeWithWeasel.cpp:103-149,151-157,479-491`）。
- **通知**：`OnNotify` 接收 `deploy/schema/option` 等消息（`RimeWithWeasel.cpp:387-410`），用于 `_ShowMessage` 提示和托盘刷新。

### 3.3 能不能独立链接？边界在哪里？

- **可以，而且已经是这样用的**：`librime` 产出 `rime.dll`/`rime.lib`（`BUILD_SHARED_LIBS` 默认 ON；`librime/CMakeLists.txt:25`），C 接口可被任意语言/宿主调用（`rime_get_api()` 只依赖 C ABI）。Weasel 构建时把 `dist_<arch>/include/rime_*.h`、`rime.lib`、`rime.dll` 拷进自己的 `include/lib64/output`（`weasel/build.bat:362-366`）；`WeaselServer`/`WeaselDeployer` 链接 `rime`。**WeaselTSF 不链接 rime**。
- **工具链与依赖**：C++17、CMake ≥3.25、Boost ≥1.83；Linux：leveldb、marisa、opencc ≥1.0.2、yaml-cpp ≥0.5；Windows 文档给 VS2022/LLVM16 + Boost ≥1.83 + CMake（`librime/README.md:39-48`；`librime/README-windows.md:5-23`）。Weasel 的 `build.bat` 还会驱动 `librime` 的 `build.bat deps/librime`，并构建 OpenCC 数据（`weasel/build.bat:143-165,299-310`）。运行时依赖 Boost、leveldb、marisa、opencc、yaml-cpp（`librime/README.md:50-56`）。**注意：本克隆的 `librime/deps/*` 为空，`weasel/librime` 子模块为空，`plum` 为空；真正集成要先递归拉子模块/插件并构建依赖。**
- **独立链接时必须自带的东西**：① `RimeTraits` 指定的 shared/user 数据目录与预编译 `build` 数据；② 方案/词库/配置（见下）；③ 调用 `rime->setup` → `initialize` → session/`process_key`/`get_context`；④ 若要部署，还需 `deployer_initialize`/`deploy`/`deploy_config_file` 或自定义部署器；⑤ 方案可能需要的额外插件（如 `librime-lua`、`librime-octagram`、`librime-predict`；`librime/README.md:104-113`、`install-plugins.sh`）。本快照 `plugins/` 只有框架，不是“已内置所有插件”。
- **不属于 librime 的部分**：**方案**（`*.schema.yaml`，定义 `engine/*`、`speller`、`translator`、`filter` 等）、**词库**（`*.dict.yaml` 与部署后 `build/` 里的 LevelDB/Marisa 产物）、`default.yaml` 的 `schema_list`、OpenCC 字典数据、输入法前端（TSF/UI/安装器/托盘/编辑器）、**主题与配色**。`librime/data/minimal` 只有测试用的极少方案/词库；Weasel 构建时用 `plum/rime-install` 把方案数据装到 `output/data`（`weasel/build.bat:288-295`），随产品分发。librime 会读 `weasel` 配置（`RimeConfig`），但“怎么画候选窗”完全由前端决定。**结论：把 librime 当纯输入内核，完全不带 Weasel UI/主题；词库/方案是另一层数据资产，可随主题包分发，但不是 librime 代码。**

## 4. 两条集成路线的对比与主题令牌

### 4.1 对比

| 维度 | A：fork Weasel / WeaselUI 改造 | B：基于 librime 自研前端 |
| --- | --- | --- |
| 输入内核 | 沿用 WeaselServer 内的 librime（`rime.dll`） | 直接链接 `rime.dll`/`rime.lib` + C API；需自己做 `RimeTraits` 生命周期、会话映射 |
| 宿主集成（最大工程量） | 现成 TSF：按键 sink、组字、行内预编辑、显示属性、语言栏、候选 UI 元素、焦点/位置、UWP/特殊应用兼容都有实现（`WeaselTSF` 7.3k 行） | 必须实现自己的 TSF COM DLL：`ITfTextInputProcessorEx`、`ITfKeyEventSink`、`ITfThreadMgrEventSink`、`ITfCompositionSink`、`ITfTextEditSink`、`ITfDisplayAttributeProvider`、语言栏、候选元素/候选窗、`ITfUIElementMgr`、compartment、安装注册；参考 WeaselTSF 的接口清单（`WeaselTSF/WeaselTSF.cpp:60-70`） |
| 候选窗渲染 | 现成 `WeaselUI`（D2D/DComp/DWrite、DPI、Topmost、提示、预览共用）；要图片/渐变/动效需在现有纯色渲染器上扩展 | 完全自由；可用原生 D2D、WPF、WebView2、Qt 等；主题模型/动效没有历史包袱 |
| 主题令牌通道 | YAML→`UIStyle`→IPC→TSF；新字段要改 `WeaselIPCData.h` 的 `operator!=`+Boost serialize、`LoadWeaselUIStyle`、TSF 拷贝与渲染；主题切换需部署/重载 | 主题直接进自己的前端；无需经过 Boost 序列化，可设计成 JSON/HTML/CSS/图片/矢量；方案/样式仍可复用 Weasel 的 YAML，也可另起 |
| 已有主题资产（`weasel.custom.yaml`/`preset_color_schemes`） | 直接复用 22 色、字体、布局、图标、`weasel.custom.yaml` 补丁 | 若想兼容现有皮肤，需要自己实现等价加载器（或直接读编译后的 `weasel.yaml`） |
| 构建工具链 | VS2022 + ATL/WTL + Windows SDK（D2D/DWrite/D3D11/DComp/WIC）+ xmake ≥2.9.4（`weasel/xmake.lua:5`）+ Boost + NSIS（安装器）；`build.bat` 管理 librime/数据/安装包 | librime 构建链同上（CMake/Boost/leveldb/marisa/opencc/yaml-cpp），前端另选（TSF 必需原生 COM DLL，UI 可另选）；需自己解决打包、安装、升级 |
| 主要难点 | 现有渲染器改造；TSF 进程内渲染的稳定性/性能（WARP、DPI、设备丢失）；两进程样式同步；上游 0.18 大改（DirectComposition、去 IME）带来的 fork 维护成本；GPLv3 | TSF 宿主兼容性是硬骨头（不同应用、管理员进程、UWP、游戏/反作弊、Office、浏览器）；候选窗生命周期/输入焦点/位置；安装与更新；要达到 Weasel 现有成熟度需要大量回归；librime 本身反而最简单 |
| 许可 | Weasel `README.md:12` 为 GPLv3；librime 为 BSD-3（`librime/README.md:7,17`）；fork/分发 Weasel 代码需遵守 GPLv3 | librime 仅 BSD-3；自研前端不受 Weasel GPL 约束（但若复制 Weasel 代码/TSF 实现则仍按 GPLv3） |
| 适用判断 | 目标“完整输入法 + 主题皮肤（颜色、字体、几何、图标，加有限图片/渐变）”；想复用现有 TSF 与安装器 | 视觉需求明显超出 `UIStyle` 能扩的范围（网页式排版、复杂动效、任意布局），且愿意长期投入 TSF 宿主工程；或只需要引擎给别的宿主用 |

> 说明：以上“A 更省 / B 更自由”的判断来自代码体量与接口清单，不是工期实测；librime 的 BSD 与 Weasel 的 GPLv3 是仓库自述，正式发布前应做法律确认。

### 4.2 `weasel.custom.yaml` / `preset_color_schemes` 的适用范围与上限

- **能表达**：22 个颜色键（可带 alpha，支持 `#RGB/#ARGB/#RRGGBB/#AARRGGBB`、`0x...`、十进制，`color_format` 可设 `abgr`/`argb`/`rgba`）（`include/WeaselStyleColor.h:28-106`；`RimeWithWeasel.cpp:1373-1412`）；三组字体与字号、字重/斜体/字宽（`font_face` `:medium` 等；`d2d.cpp:668-735`）；`preedit_type`（composition/preview/preview_all）、`inline_preedit`、`hover_type`、`antialias_mode`、`mark_text`、`label_format`、`candidate_abbreviate_length`；布局方向（竖/横/竖排文字/全屏）、对齐、最大最小宽高、border、margin、spacing、candidate_spacing、hilite padding/spacing、corner_radius/round_corner、shadow_radius/offset、baseline/linespacing；四态 schema 图标；每方案可覆盖 `style/*`（`RimeWithWeasel.cpp:562-625`）。
- **不能表达**：图片/纹理/渐变/矢量图形/模糊背景（如亚克力）/逐候选图标/每候选不同布局/文本描边与阴影/独立动效曲线/状态机/声音；颜色只能是单一 ARGB 值；阴影只能是单个高斯模糊圆角矩形；border 只有单色单宽（没有逐边/虚线/渐变）；圆角只有四角布尔+半径；图标固定四态、固定系统尺寸；不能对每个候选区分更多视觉状态（只有普通、高亮、hover 半透明）。
- **生效边界**：`weasel.custom.yaml` 是编译期合并的 `patch`（`auto_patch_config_plugin.cc:18-36`），改完必须重新部署（WeaselDeployer `/deploy` 或设置窗口保存），不会热加载；`style/color_scheme_dark` 只在系统暗色时选用；方案级 `style/*`/`preset_color_schemes` 会在切换方案时覆盖 `weasel` 基础值（`RimeWithWeasel.cpp:562-597`）。`WeaselStyleKeys.h:104-301` 是“设置对话框可编辑键”的单一清单，并不等于加载器支持的全部键（字体在独立字体对话框，图标在 schema 配置，`color_format` 等也不在清单里）。
- **现有 WeaselDeployer 的能力**：样式/字体/配色设置（预览使用同一 `WeaselUI`）、词典管理；通过 `RimeLeversApi::customize_*` 写回 `weasel.custom.yaml`（`UIStyleSettings.cpp:8-12,140-184`；`UIStyleSettingsDialog.cpp:252-259,463-476`）。它是“编辑器/预览”，不是生成器。

### 4.3 主题令牌如何进入前端

- **保持现有通道**：统一主题的 tokens 先由生成器映射为 `style/*` 扁平键与 `preset_color_schemes/<id>/*` 色值，写成 `weasel.custom.yaml` 的 `patch`；部署后由 `LoadWeaselUIStyle` 读成 `UIStyle`；`style=` 经管道到 TSF；TSF 渲染。这条通道天然支持：颜色、字体、大小、间距、圆角、阴影、四态图标；**每新增一种主题能力，需要在 `WeaselStyleKeys`/`LoadWeaselUIStyle`/`UIStyle`/序列化/TSF 复制/`WeaselPanel`+`D2D` 全链同步**。
- **新增图片/渐变主题（推荐的最小设计）**：保留上述 YAML 路径的兼容；为高级 token 增加一个新命名空间（例如 `weasel_theme:` 下的主题文件路径/内联 JSON），由服务端读取并校验后通过新增的 `style` 字段或独立 `theme=` 行传到 TSF；TSF 在 `StartUI` 时加载/解码，`D2D` 缓存 bitmap/gradient brush；布局用 inset 扩展；`WeaselPanel` 负责绘制。若不想改 C API 层：**TSF/WeaselUI 直接读用户目录下的主题文件**也可行（TSF 不依赖 librime），但必须自己处理路径、热更新、校验、与 `UIStyle` 的优先级；并且 Deployer 预览（同进程 `weasel::UI`）也要能加载同一文件。
- **自研前端**：可以完全绕过 `weasel.custom.yaml`，让主题令牌直接变成前端主题模型的输入。若要兼容现有皮肤，只实现 22 色 + 字体 + 布局键 + 图标四个子集即可覆盖现有生成器输出（见 §6）。

## 5. 性能相关事实（静态阅读，无实测数字）

- **常驻方式**：安装器把 `WeaselServer.exe` 写入 `HKLM\Software\Microsoft\Windows\CurrentVersion\Run` 并立即启动（`weasel/output/install.nsi:337-339`）；TSF 在 `Echo` 失败且重试达到 6 次时，若服务未运行则异步执行 `start_service.bat` 拉起（`WeaselTSF/WeaselTSF.cpp:238-283`；`output/start_service.bat:1-2`）。`WeaselServerImpl::Start` 用含用户名的 mutex 保证单实例（`WeaselServerImpl.cpp:155-172`）。当前入口未走 SCM 服务，属于用户会话常驻进程。
- **每键成本**：一次同步命名管道往返（写请求 + 读响应），服务端用 `g_api_mutex` 把来自所有客户端的命令串行化（`WeaselServerImpl.cpp:181-195`），管道监听线程每连接一个 `boost::thread`（424-454）。服务端一次处理要 `process_key` + `get_commit`/`get_status`/`get_context`，再构造候选列表并用 Boost 文本归档序列化（`RimeWithWeasel.cpp:266-294,748-945`）；响应受 64KB 通道缓冲限制（`include/PipeChannel.h:87-90`）。TSF 在按键后还要走一次异步 edit session 才能消费响应（`Composition.cpp:392-400`；`EditSession.cpp:6-69`）。
- **部署/重载**：`WeaselDeployer` 启动时 `deployer_initialize`，随后 `UpdateWorkspace` 先让 Server 进入维护（`StartMaintenance` → Server `Finalize()` 调 `rime_api->finalize()`、`m_disabled=true`），再 `rime->deploy()` + `deploy_config_file("weasel.yaml","config_version")`，最后 `EndMaintenance` → Server `Initialize()` 重新 `initialize`、读 `weasel` 配置与样式（`WeaselDeployer/Configurator.cpp:150-190`；`RimeWithWeasel.cpp:103-157,479-491`）。维护期间 `ProcessKeyEvent` 直接返回 FALSE（`RimeWithWeasel.cpp:271-272`），输入会穿透；部署耗时=方案/词库编译+配置重建+样式/会话重建，期间不适合打字。Server 启动时 `start_maintenance(False)` + `join_maintenance_thread()` 也可能阻塞（`RimeWithWeasel.cpp:111-117`）；`_IsDeployerRunning` 通过同名 mutex 让 Server 启动时进入 disabled（104-107,516-523）。
- **样式生效时机**：`style` 响应仅在 `__synced==false` 时发送（`RimeWithWeasel.cpp:912-921`）；TSF 在 `StartUI` 才把 `_cand->style()` 复制给 `_ui->style()`（`CandidateList.cpp:314`），`Refresh` 再比较 `m_ostyle != m_style` 重建文字格式（`WeaselPanel.cpp:338-341`）。因此**组字中途改主题/切换暗色**很可能要到下一次组字才反映（`UpdateStyle` 定义了但未找到调用点，`CandidateList.cpp:221-223`）——需运行时确认。
- **重绘成本**：每次 `Refresh` 重新创建 `Layout`，`RecalculateSizes` 用 DWrite `CreateTextLayout` 测量所有候选文字/注释/序号/preedit（`StandardLayout.cpp:58-102`；`d2d.cpp:737-792`）；`_ResizeWindow` 仅在尺寸变化时 `SetWindowPos` + `D2D::OnResize`（ResizeBuffers、重建 target bitmap，`WeaselPanel.cpp:238-274`；`d2d.cpp:333-378`）。`DoPaint` 时：每个候选/高亮/背景至少一次 path geometry 创建+填充；每个 label/text/comment 文本各一次 `CreateTextLayout`（不缓存）；有阴影时再走 `CreateCompatibleRenderTarget` + GaussianBlur + `DrawImage`（每帧/每次暴露都重做）；最后 `Present(1,0)` 同步垂直同步（`WeaselPanel.cpp:459-550,659-790,792-838`；`d2d.cpp:909-1058`）。`GetOrCreateTextFormat` 有 32 项 LRU（`d2d.cpp:423-517`）；图标只缓存最近一个（`d2d.cpp:896-907`）。
- **渲染在哪个进程**：候选窗在 TSF 宿主进程内绘制（§1.3）。所以候选窗的 CPU/内存成本摊在每个用过输入法的应用进程，而非常驻 Server；每个 TSF 实例首次使用后保留 `D2D` 对象（`CandidateList.cpp:346-367`；`WeaselUI/WeaselUI.cpp:95-105`）。Server 侧 `WeaselUI` 还会在初始化时 `Refresh()` 预热并 `Hide()`（`RimeWithWeasel.cpp:135-137`）；TSF 侧 `StartUI` 也会预热（`CandidateList.cpp:316-321`）。
- **WARP 软件渲染**：默认 D3D11 WARP（`d2d.cpp:58-86`），避免在宿主进程加载硬件驱动；动画/大图/模糊的成本主要在 CPU（且每个宿主进程各自一份）。要“切硬件加速”不能只看性能，还要评估在任意宿主进程中加载显卡驱动的稳定性；源码当前有意选择 WARP。
- **设备/DPI**：`D2D` 工厂单线程；`InitDpiInfo` 在 DPI 变化时清空文字格式缓存并重置四个 format（`d2d.cpp:576-610`）；`WM_DPICHANGED` 重设窗口并 `Refresh`（`WeaselPanel.cpp:1252-1267`）；设备丢失/重置有恢复（`WeaselPanel.cpp:343-351,467-475,531-549`）。`DeviceResources` 每进程共享，`DeviceResources::Reset` 后重建（`d2d.cpp:58-129,221-236`）。
- **加渲染可能新增的成本**：位图解码（WIC）与多 DPI/多状态位图缓存（内存）；渐变画刷/图层/裁剪的 draw call；阴影若换成更大的模糊或位图阴影，会放大离屏渲染；连续动画意味着 Timer 唤醒 + 每帧 `InvalidateRect` + D2D 重画 + 同步 `Present`，且与按键在同一 TSF 线程（D2D 单线程）竞争；频繁动画可能反复重建 text layout/path geometry；窗口尺寸变化会触发 `ResizeBuffers`；更大的“阴影+装饰”区域扩大 `offsetX/offsetY` 与 swapchain 尺寸，增加每帧像素数；在 WARP 下 CPU 占用上升；每宿主进程各一份。建议优先用 DComp 的整窗 transform/opacity 动画（现有 visual 可直接扩展），避免每帧重画文字；必要时缓存 `IDWriteTextLayout`/bitmap brush。
- **建议实测（未做）**：按键到候选窗出现延迟、连续打字每键耗时、首帧延迟（预热是否足够）、空载/组字时各宿主进程 CPU 与内存、200%/多屏 DPI、长候选列表（上限 `MAX_CANDIDATES_COUNT=100`，`WeaselUI/Layout.h:9`）、阴影/大图/动画开启后的每帧成本、部署耗时、WARP 与硬件渲染对比。VM 只适合功能/回滚验证，真实性能需物理机。

## 6. 现有「小狼毫皮肤」生成器相关的接口/文件

- **Weasel 上游本身没有“皮肤生成器”**：`weasel/render.js` 是 NSIS/构建期文本模板替换脚本（`render.js:1-14,39-52`），与配色/皮肤无关。最接近的编辑/预览能力是 `WeaselDeployer` 的样式对话框（`WeaselDeployer/UIStyleSettings.cpp:265-323`、`UIStyleSettingsDialog.cpp:252-259,463-476`），它复用 `WeaselUI` 做实时预览、用 `RimeLeversApi::customize_*` 写回 `weasel.custom.yaml`。
- **现有本地生成器（`小狼毫皮肤/`）**：单源 `skin/songyan.json`（样式子集 + 22 色 + 图标映射 + 示例候选）→ `tools/build_skin.py` 扁平化为 `style/*` 与 `preset_color_schemes/<id>/*`，写出 `dist/weasel.custom.yaml`（`patch:` 根，`skin/songyan.json:17-100`；`tools/build_skin.py:36-65`）；`tools/install_skin.py`/`install_native_upgrade.py` 复制补丁/图标并调用 Deployer；四态图标通过 schema 的 `schema/icon|ascii_icon|full_icon|half_icon` 注入（`install_native_upgrade.py:48-51,102-108`）；`tools/render_preview.py` 用本地 Chrome 按相同 token 生成 HTML/CSS 近似预览（不是 Weasel 实际渲染）；`tools/validate_skin.py` 做静态校验（README 记 126 checks）。
- **生成器真正依赖的 Weasel 侧契约**：
  1. 用户目录与 `weasel.custom.yaml` 的 `patch:` 自动合并；改后必须 `WeaselDeployer /deploy`（或设置窗口保存）编译进 `build/weasel.yaml` 才生效（§2.2、§4.2）。
  2. `style/*` 键名与值域以 `RimeWithWeasel.cpp:1120-1343` 为准；设置界面可编辑清单另见 `WeaselStyleKeys.h:104-301`；颜色键固定 22 个且与 `GetColorKeys()` 对齐（`WeaselStyleColor.h:109-134`）；颜色格式 `color_format` 可在方案内指定（当前生成器用 `rgba` 与 `#RRGGBB(AA)`）。
  3. 方案级覆盖：可在 `*.custom.yaml`（方案补丁）里写 `style/*` 与 `preset_color_schemes`；切换方案时 `_LoadSchemaSpecificSettings` 会叠加（`RimeWithWeasel.cpp:562-625`）。现有生成器把 `style/color_scheme`、`style/color_scheme_dark` 写到 `weasel.custom.yaml`，因此暗色由系统明暗决定。
  4. 图标：`schema/icon` 等 4 个键只从方案配置读，路径相对用户/共享数据目录（`RimeWithWeasel.cpp:600-622`）；不是 `weasel.custom.yaml` 的 `style/*`，也不是按主题全局切换。生成器要沿用这一约定或另设计。
  5. 预览一致性：Deployer 用真实 `WeaselUI` 预览（`UIStyleSettingsDialog.cpp:463-476`），而现有生成器用 HTML/CSS 近似（`tools/render_preview.py`），字体度量、阴影模糊、圆角贝塞尔与 D2D 实际可能不同；若新增图片/渐变/动效，生成器的预览器也要同步实现，否则“设计源”与实际会漂移。
- **要扩展到图片/渐变主题时的生成器接口建议（未实现）**：在 `skin/*.json` 增加主题资源字段，`build_skin.py` 继续输出向后兼容的 22 色 + `style/*`，再附加新命名空间（如图片路径/九宫格 inset/渐变停靠点/动效参数）；同时为新字段写 schema/校验；安装脚本把资源复制到用户目录；Deployer 或新前端的加载器读取。若走 fork Weasel 路线，这些新键需要在 Server 的 `LoadWeaselUIStyle` 和 TSF/WeaselUI 同时落地；若走自研前端，只需自研前端与生成器共享同一份主题 JSON schema，现有 YAML 作为兼容导出。

## 7. 未验证点与需要实测/核实的事项

- **全部为静态阅读**：未构建、未运行 Weasel/librime、未验证任何界面效果或性能数字；涉及“成本/收益/更省”的判断是源码体量与结构推断，不是实测工期。
- **候选窗归属**：`WeaselTSF` 自持候选 `UI`、Server 仅显示提示，是根据当前源码调用关系（`RimeWithWeasel.cpp:525-560,729-735`；`CandidateList.cpp:201-219,286-323`）得出的；没有运行时抓窗口/进程验证。0.18 之前或某些客户端/旧文档可能描述不同（`_GetContext` 已无调用点即是遗留迹象）。
- **TSF 样式同步时机**：`style=` 只在 `__synced==false` 时发送；TSF 只在 `StartUI` 复制 `_cand->style()` 到 `_ui->style()`，`UpdateStyle()` 无调用点。因此“组字中切换主题/暗色是否即时生效”未验证；需要实测（可能需重新组字才生效）。`UpdateColorTheme` 只更新 Server 侧 style 和 `__synced`，TSF 无反向推送通道。
- **暗色切换**：`WM_SETTINGCHANGE`/`WM_DWMCOLORIZATIONCOLORCHANGED` 由 Server 捕获（`WeaselServerImpl.h:28-29`）；TSF 何时收到新 style 未实测。
- **`ITfIntegratableCandidateListUIElement`/`ITfCandidateListUIElement` 行为**：Weasel 的 `CCandidateList` 实现了这些接口并在 `StartUI` 注册 UI Element（`CandidateList.cpp:7-8,286-323`）；不同应用可能使用/抑制候选列表（UWP 等），未做应用矩阵验证。
- **DPI/设备丢失/多屏**：代码有相应路径（`WeaselPanel.cpp:343-351,1252-1267`；`d2d.cpp:333-378`），未在 VM/真机验证；图片/动画加入后这些路径更易出问题，需回归。
- **构建**：子模块与 `librime/deps/*` 为空；`README-windows.md` 要求 VS2022/Boost≥1.83/CMake≥3.25，而 `INSTALL.md` 仍写 VS2017/Boost≥1.60（文档不一致）；`xmake.lua` 声明 xmake ≥2.9.4。未确认当前环境能否按文档成功构建，也未确认各架构（x64/x86/ARM64）产物。
- **librime 的插件**：本快照 `plugins/` 只有框架，`README` 列出的 lua/octagram/predict 等需另行拉取；未验证某个具体方案（如雾凇拼音）的插件依赖与部署产物。
- **协议与版本**：`UIStyle` 的 Boost 文本归档与 `CandidateInfo` 的归档没有显式版本协商；只靠 TSF/Server 同版本配套。若在主题包里扩展字段，升级/回滚时必须保证 `weaselx64.dll`（TSF）与 `WeaselServer.exe` 同步；未验证混用旧/新组件的后果。
- **现有生成器的真实落地**：项目 README 称 0.18.0 实机已验证松烟主题；本报告未重复验证，且未验证新主题/新字段在 `WeaselDeployer` 设置对话框里的显示与校验（`WeaselStyleKeys.h` 的清单需要同步扩展）。

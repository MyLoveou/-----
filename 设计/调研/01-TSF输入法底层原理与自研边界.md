# TSF 输入法底层原理与自研边界调研

> 2026-12-26 · 只读调研稿，面向技术审查；本轮未构建、未运行、未改系统或配置。
> 源码快照：`weasel` @ `3c7b5a5fbd08441d3016fc187559304074ffca2e`（0.18.0）；`librime` @ `d7292702c7177d080fca037bb372146c5fb4df5b`（CMake 1.19.0）。
> 源码路径采用仓库相对路径（`weasel/` 或 `librime/` 仓库根）；带 `weasel/`、`librime/` 前缀的路径相对 `桌面主题包/research/upstream/`。行号只对该快照有效；外部资料见文末参考链接。
> 证据标记：**[官方]** Microsoft Learn / Win32 文档（含微软存档博客，后者非规范性文档）；**[源码]** 上述快照；**[推断]** 由接口/源码推导、尚无运行验证；**[未证]** 证据不足或不同来源有冲突。
> 路径简写：`CandidateList.cpp`、`Composition.cpp`、`KeyEventSink.cpp`、`WeaselTSF.cpp/.h`、`Register.cpp`、`Server.cpp`、`DisplayAttribute*.cpp` 等 `WeaselTSF/` 下文件指 `weasel/WeaselTSF/<文件名>`；`WeaselPanel.cpp`、`d2d.cpp/.h`、`WeaselUI.cpp` 指 `weasel/WeaselUI/<文件名>`；`RimeWithWeasel.cpp`、`WeaselUtility.cpp` 指 `weasel/RimeWithWeasel/<文件名>`，`RimeWithWeasel.h` 在 `weasel/include/`。
> 续上：`WeaselServerApp.cpp` 在 `weasel/WeaselServer/`；`WeaselServerImpl.cpp` 在 `weasel/WeaselIPCServer/`；`WeaselClientImpl.cpp`、`PipeChannel.cpp` 在 `weasel/WeaselIPC/`；`Configurator.cpp`、`WeaselDeployer.cpp` 在 `weasel/WeaselDeployer/`；`imesetup.cpp` 在 `weasel/WeaselSetup/`；`WeaselIPCData.h`、`WeaselIPC.h`、`PipeChannel.h` 在 `weasel/include/`；`rime_api*.h` 在 `librime/src/`，`service.h`、`engine.cc` 在 `librime/src/rime/`，`auto_patch_config_plugin.cc` 在 `librime/src/rime/config/`；`output/install.nsi` 在 `weasel/output/`。未列出的用完整相对路径。以 `WeaselTSF/`、`WeaselSetup/`、`WeaselServer/`、`WeaselUI/`、`WeaselDeployer/`、`include/`、`output/` 开头的路径按 `weasel/` 仓库根理解（如 `include/WeaselUI.h` = `weasel/include/WeaselUI.h`）；`SecurityAttribute.cpp` 在 `weasel/WeaselIPCServer/`。

## 0. 一页摘要

- **TSF 是 OS 提供的文本输入框架，不是可替换的常驻“输入法服务进程”。** 应用在自己的线程上通过 COM 使用线程/文档/编辑上下文；TIP 是 TSF 加载到各宿主进程里的 in-proc COM DLL；TSF 管理器由 OS 提供、不可替换（[架构][ms-arch]）。
- **候选窗不是 TSF 画的。** TSF 提供按键 sink、编辑会话、composition 与 UIElement 协商；候选列表通常由 TIP 自己建 owned window 绘制；UILess 模式下应用可取得候选数据并自绘（[UILess][ms-uiless]、[IME 要求][ms-ime-req]）。系统提供的是 TSF 机制、语言栏/输入指示器，不是自定义候选皮肤。
- **Weasel 0.18 是“两进程 + 候选窗在宿主进程”。** `WeaselServer.exe` 常驻并承载 librime；`WeaselTSF` 加载进 Word/浏览器等宿主，`CCandidateList` 在宿主内持有并显示 `WeaselUI`。Server 侧的 `UI` 主要只显示部署/切换提示（`weasel/WeaselTSF/CandidateList.cpp:11-13,286-323`；`weasel/RimeWithWeasel/RimeWithWeasel.cpp:525-560,677-739`）。
- **TSF DLL 不可能被纯外部进程替代。** 按键裁决、`ITfContext`、`edit cookie`、composition 和候选 owned window 都绑定在宿主进程/线程；至少必须有 in-proc TSF 桥。候选窗外置只有在保留桥之后才可能，但会引入窗口归属、焦点、DPI、AppContainer/UIPI 与 UILess 等多套问题，v1 不值得做。
- **librime 只是输入引擎，不是输入法。** 它给 C ABI、会话、`process_key`/context/commit、配置/部署与引擎管线；不包含 TSF、候选窗、主题、方案/词库数据、安装器。WeaselTSF 完全不链接 rime。
- **v1 推荐 C：受控复用 WeaselTSF/CandidateList/WeaselServer/IPC（锁版本），替换 `WeaselUI` 与其主题通道，做自己的候选 UI/主题。** 这是把 GPLv3 与 TSF 兼容风险留在受控边界内、把自研投入产品差异化的最小可行路线；A 是最低风险基线，B 只在必须闭源或长期要拥有完整 TSF 时启动。详见 §5。
- **必须先做 PoC 的，不是“输入法能不能写”，而是：** 宿主矩阵下 TSF 外壳是否稳定、候选 UI 接缝是否成立、AppContainer/管理员/多 DPI/多线程是否翻车。本轮这些都是待测项。

## 1. Windows 文本输入栈全貌

### 1.1 三个角色与逻辑架构

[官方] TSF 包含三类角色：**应用**（文本存储、显示、编辑）、**文本服务/TIP**（以 COM in-proc server 形式注册，向应用提供文本）、**TSF 管理器**（OS 实现、不可替换的中介；文本服务从不直接和应用交互）。应用通过 `CoCreateInstance(CLSID_TF_ThreadMgr)` 创建线程管理器；TIP 在 `Activate`/`ActivateEx` 得到该线程的 `ITfThreadMgr` 与 client id（[架构][ms-arch]、[Thread Manager][ms-thread]、[Text Stores][ms-text-store]）。

**图 1：TSF 与 Weasel 的逻辑架构（不是完整进程/模块清单）**

```mermaid
flowchart LR
  subgraph HOST["宿主进程（宿主 UI 线程；TIP 与候选窗在此）"]
    APP["应用/控件<br/>ITextStoreACP 或 Anchor"]
    TM["TSF Manager 对象<br/>Msctf.dll：线程/文档/上下文"]
    TIP["TIP：WeaselTSF<br/>weasel*.dll（in-proc COM）"]
    CAND["候选窗：WeaselPanel<br/>WeaselUI / D2D / DComp"]
    APP <--> TM
    TM <--> TIP
    TIP --> CAND
  end
  subgraph SERVER["WeaselServer.exe（每用户常驻）"]
    IPC["WeaselIPC server + RimeWithWeasel"]
    RIME["librime / rime.dll<br/>Session / Engine"]
    IPC --> RIME
  end
  TIP <-->|"命名管道：按键、候选、样式"| IPC
  DATA["方案/词典/weasel.yaml<br/>shared + user data"] --> RIME
  OS["TSF Manager 系统侧 / 会话协调<br/>OS 提供，不可替换"] -.-> TM
```

> 图示口径：`Msctf.dll` 在宿主内提供线程/文档/上下文等 COM 对象；TSF 管理器的系统侧由 OS 负责。`WeaselServer` 是 Weasel 自有进程，不是 TSF 的组成部分。

### 1.2 进程、线程、COM 归属

| 实体 | 实际位置 | 创建/生命周期 | 依据 |
| --- | --- | --- | --- |
| TSF 线程管理器、文档管理器、编辑上下文 | 使用 TSF 的应用进程；通常绑定一个 UI 线程 | 应用 `CoCreateInstance` + `Activate`；线程/文档切换由应用和 TSF 管理 | [Thread Manager][ms-thread]、[Text Stores][ms-text-store]、[Edit Contexts][ms-edit-context] |
| TSF 管理器 | OS 组件，应用不能替换；其客户端对象由 `Msctf.dll` 提供 | 随 TSF 激活存在；跨窗口会话还有 OS 的 CTF 协调 | [架构][ms-arch]；API Requirements 的 `DLL: Msctf.dll` |
| TIP（如 WeaselTSF） | **宿主进程内**；TSF 为激活线程通过 `CoCreateInstance` 创建 | TSF 调用 `ITfTextInputProcessorEx::ActivateEx`；`Deactivate` 释放 sink/UI | [ITfTextInputProcessorEx][ms-tip]；`weasel/WeaselTSF/WeaselTSF.cpp:124-171`；`weasel/WeaselTSF/Globals.h:18`（`ThreadingModel=Apartment`） |
| 候选窗 | **TIP 所在宿主进程/线程**；Weasel 0.18 由 `WeaselPanel` 创建 | 首次组字 `StartUI`；组合结束 `EndUI`；宿主退出/停用时销毁 | [IME 要求：owned window][ms-ime-req]；`weasel/WeaselUI/WeaselPanel.cpp:382-427`；`weasel/WeaselTSF/CandidateList.cpp:286-340` |
| WeaselServer | 独立的每用户常驻 exe；不是 TSF 实体 | 安装器/Run 键或 TSF 重试拉起；单实例 mutex；所有 IPC 请求串行 | `weasel/WeaselServer/WeaselServerApp.cpp:5-7,35-45`；`weasel/WeaselIPCServer/WeaselServerImpl.cpp:155-165,181-195` |

[未证/背景] Windows 会话里还有 CTF 监视器/系统协调组件（公开资料常称 CTF Loader/`ctfmon`）；其内部线程、ALPC/IPC 与崩溃恢复不属于 TSF 公开契约，本文不据此设计，也不作为兼容性结论。

### 1.3 TSF 与 IMM32、TSF-aware、TSF-unaware、UILess

| 宿主/体系 | 接入方式 | 对 TIP 的含义 |
| --- | --- | --- |
| **TSF-aware 应用** | 实现 `ITextStoreACP`/`ITextStoreAnchor` 文本存储，使用 `ITfThreadMgr`/`ITfDocumentMgr`/`ITfContext`；TIP 是同一线程上的 COM 服务 | 有完整文档/编辑上下文；TIP 通过编辑会话和 `ITfRange` 读写文本；应用可自行绘制内联预编辑与候选（UILess） |
| **TSF-unaware 应用/控件** | 不实现 TSF 文本存储；TSF 为其提供**转瞬（transitory）文档/上下文**；Vista 起对部分控件（plain Edit、未启用 TSF 的 RichEdit、Trident）提供虚拟文档支持；TSF 与这些应用之间有 CUAS 兼容层 | 真实文档是 transitory，另有可选的 virtual document；完整文本读写语义受限，焦点/提交时机可能与 TSF-aware 应用不同；不能把 TSF-aware 的假设直接套用 |
| **UILess 线程** | 应用用 `ITfThreadMgrEx::ActivateEx` + `TF_TMAE_UIELEMENTENABLEDONLY` 激活；只激活 `GUID_TFCAT_TIPCAP_UIELEMENTENABLED` 的 TIP；应用实现 `ITfUIElementSink` | **UILess ≠ TSF-unaware**。它是应用主动选择的“由应用裁决/绘制 UI”模式；TIP 仍须实现 `ITfTextInputProcessorEx`，并在显示可见 UI 前调用 `ITfUIElementMgr::BeginUIElement`；应用可在 `pbShow` 返回 FALSE 并自绘候选 |
| **旧 IMM32 IME** | 旧式 `Imm*`/IMM32 路径 | 微软当前 IME 要求称系统阻止以 IMM32 实现的 IME；历史兼容文档则称旧 IME 只能在桌面应用运行。Weasel 0.18 已删除 `.ime`、只做 TSF；参考 TSF-unaware/CUAS 兼容，不再实现 IMM32 |

依据：TSF-unaware 的转瞬/虚拟文档见 [微软 TSF 博客（存档）][ms-transitory]；CUAS 及 Win10 FCU 在焦点切换时提交未定文本、向旧窗口发 `WM_IME_ENDCOMPOSITION` 的变化见 [微软平台 SDK 博客（存档）][ms-cuas]；IMM32 的现状与历史见 [IME 要求][ms-ime-req]、[第三方 IME 兼容性][ms-thirdparty]；Weasel 的 TSF-only 见 `weasel/CHANGELOG.md:8`、`weasel/WeaselSetup/imesetup.cpp:362-363`。这些博客是微软存档说明，具体应用仍须以实测为准。两者不是同一套 API 的换名：IMM32 是旧式 IME/HIMC 路径，TSF 是 TIP/线程上下文/编辑会话路径；Weasel 0.18 已不含 `.ime`，其旧控件兼容依赖系统的 TSF/CUAS 桥，而不是自有 IMM32 IME。

[官方] TSF 默认会处理键盘输入并传给文本服务；应用可调用 `ITfConfigureSystemKeystrokeFeed::DisableSystemKeystrokeFeed` 停止（如菜单打开时）。所以在 TSF 接管的线程里，管理器会对 Win32 键盘输入先行处理并送给文本服务；TIP 拿到的是 `WM_KEYDOWN` 形态的 `wParam/lParam`，不是原始 HID 报告（[DisableSystemKeystrokeFeed][ms-key-feed]、[OnKeyDown][ms-keydown]）。

### 1.4 文档、上下文与文本存储

- **文本存储（text store）**：应用实现 `ITextStoreACP` 或 `ITextStoreAnchor`；ACP 用从文本流起点计数的字符位置，Anchor 用范围锚点。文档锁、文本修改和通知都沿该存储进行（[Text Stores][ms-text-store]、[Document Locks][ms-document-lock]）。
- **文档管理器与上下文**：应用创建 `ITfDocumentMgr`，在其栈上压入 `ITfContext`；当前活动上下文是“当前文档管理器栈顶”。TIP 一般用 `ITfThreadMgr::GetFocus` → `ITfDocumentMgr::GetTop` 取得它，或使用 TSF 传入的 `pic`（[Edit Contexts][ms-edit-context]）。
- **编辑会话与锁**：TIP 不直接拿文档锁；调用 `ITfContext::RequestEditSession`，由 TSF 与上下文所有者协商，`DoEditSession(TfEditCookie ec)` 得到只读/读写 cookie；所有 `ITfRange::SetText`、属性设置等都用该 cookie（[Edit Sessions][ms-edit-session]、[Document Locks][ms-document-lock]）。
- **composition**：临时输入状态，应用据此延迟拼写检查等；由 `ITfContextComposition::StartComposition` 开始，`ITfComposition::EndComposition` 结束；应用可通过 `ITfContextOwnerCompositionSink` 观察（[Compositions][ms-composition]）。
- **显示属性**：TIP 可提供 `ITfDisplayAttributeProvider`，应用读取 `TF_DISPLAYATTRIBUTE` 来绘制 composition 文本；这与“候选窗”是两套可独立的 UI（[提供显示属性][ms-display-attr]）。

### 1.5 候选 UI 到底由谁提供

1. **TSF 管理器提供的是“机制”**：`ITfUIElementMgr`（`BeginUIElement`/`UpdateUIElement`/`EndUIElement`）、`ITfUIElementSink`（应用侧）、`ITfCandidateListUIElement`/`ITfIntegratableCandidateListUIElement`（候选数据契约）。它不提供一套可被任意 TIP 直接复用的候选皮。
2. **默认桌面路径由 TIP 自绘**：TIP 创建自己的 owned window；微软 IME 要求明确说“要显示候选 UI，IME 必须把窗口设为 owned window”，并给出 `ITfContextView::GetWnd` 失败时回退 `GetFocus` 的写法（[IME 要求][ms-ime-req]、[GetWnd][ms-getwnd]）。
3. **UILess/搜索等特殊路径可由应用自绘**：应用在 `BeginUIElement` 决定 `pbShow`；返回 FALSE 时 TIP 不应显示自己的 UI，应用通过候选 UIElement 取数据绘制（[UILess][ms-uiless]、[BeginUIElement][ms-begin-ui]）。
4. **系统还提供输入指示器/语言栏**：Weasel 自己也实现 `ITfLangBarItemButton` 来更新模式图标（`weasel/WeaselTSF/LanguageBar.cpp:102-118,367-429`），但候选窗像素与语言栏是不同层。

## 2. TSF 文本服务（TIP）的实现机制

### 2.1 注册、激活与生命周期

- **标准 COM in-proc server**：Weasel 导出 `DllGetClassObject`/`DllCanUnloadNow`/`DllRegisterServer`/`DllUnregisterServer`，由 `IClassFactory::CreateInstance` 创建 `WeaselTSF`；注册项包括 `CLSID\{...}\InprocServer32` 与 `ThreadingModel=Apartment`（`weasel/WeaselTSF/WeaselTSF.def:1-7`、`Server.cpp:16-108`、`Register.cpp:162-211`、`Globals.h:18`）。
- **注册 TSF profile 与类别**：安装时 `ITfInputProcessorProfileMgr::RegisterProfile` 注册多个中文 LangID（简/繁/港/澳/新），并可 `EnableLanguageProfile`；`ITfCategoryMgr::RegisterCategory` 注册 Keyboard TIP、UIElement、SecureMode、Immersive、SysTray、DisplayAttributeProvider 等类别（`Register.cpp:13-59,78-100`；`WeaselSetup/imesetup.cpp:365-387,389-450`）。这是“输入法出现在语言列表、可被 TSF 激活”的前提，不是写几个注册表值就够。
- **安装位置**：Weasel 把 TSF DLL 复制到系统目录（`%SystemRoot%\System32\weasel.dll`，WOW64/ARM64 另有副本），再由 `regsvr32` 注册；安装器 `RequestExecutionLevel admin`（`WeaselSetup/imesetup.cpp:205-232,233-303`；`output/install.nsi:43`）。原因是 TSF 会把 TIP 加载进包括管理员/UWP 在内的各类宿主，不应做成仅当前用户可写目录里的普通 DLL；正式分发还要考虑代码签名（[TSF 注册][ms-registration]）。
- **激活顺序**：TSF `CoCreateInstance` → `ITfTextInputProcessorEx::ActivateEx(ptim, tid, flags)`（实现该接口时不会再调用旧 `Activate`）→ TIP 保存 `ITfThreadMgr`/client id，注册 sinks。Weasel 的 `ActivateEx` 依次初始化 ThreadMgrEventSink、TextEdit/Layout sink、KeyEventSink、显示属性、语言栏、compartment、ThreadFocusSink，并连接 Server；失败则 `Deactivate`（`weasel/WeaselTSF/WeaselTSF.cpp:94-171`）。`Deactivate` 取消 sinks、结束 IPC session、销毁候选 UI（同文件 `99-122`）。
- **生命周期**：TIP 随宿主线程的 TSF 激活而创建；宿主退出、线程结束或被停用时 `Deactivate`。Weasel 的 `m_client.EndSession()` 最终使 Server 销毁对应 Rime 会话（`RimeWithWeasel.cpp:219-230`）；其中 TODO 明确写着“不强制提交则当前 composition 会丢”（同文件 `225-226`）。

### 2.2 关键接口与各自职责

| 接口/对象 | 职责（官方语义） | Weasel 的实际用法/证据 |
| --- | --- | --- |
| `ITfTextInputProcessorEx` | TSF 激活/停用 TIP；`ActivateEx` 收到线程管理器和 client id；`TF_TMAE_*` 标志含 secure/comless/console 等 | `WeaselTSF::ActivateEx`；保存 `_pThreadMgr`、`_tfClientId`、`_activateFlags`；`WeaselTSF.h:11-20,203-231`、`WeaselTSF.cpp:124-171` |
| `ITfThreadMgrEventSink` | 文档管理器初始化/销毁、文档焦点切换、上下文 push/pop；用于获知“哪个文档当前有焦点” | `OnSetFocus` 重新挂 TextEdit/Layout sink，并按文档管理器决定隐藏/显示候选；`ThreadMgrEventSink.cpp:12-50` |
| `ITfKeyEventSink` | 接收按键测试/按下/抬起及 preserved key；`OnTestKeyDown` 只测试“是否会处理”，`OnKeyDown` 是实际按键 | `AdviseKeyEventSink(..., TRUE)` 成为前景 sink；`OnTestKeyDown` 已实际调用引擎并用 pending 标志防重；`KeyEventSink.cpp:76-115,156-166` |
| `ITfKeystrokeMgr` | 注册 `ITfKeyEventSink`；前景 sink 接所有按键，非前景仅接 preserved/已拥有文本 | Weasel 注册为前景；`KeyEventSink.cpp:156-166`；[AdviseKeyEventSink][ms-advise-key] |
| `ITfContext` / `ITfEditSession` | 通过 `RequestEditSession` 获得编辑会话；cookie 只在 `DoEditSession` 有效 | `WeaselTSF::_UpdateComposition` 用 `TF_ES_ASYNCDONTCARE` 与 `TF_ES_READWRITE` 请求自身 `ITfEditSession`；`Composition.cpp:392-400`、`EditSession.cpp:6-69` |
| `ITfTextEditSink` | 读写编辑会话结束时 `OnEndEdit`，可查选区/文本变化 | Weasel 在选区移出 composition 时结束 composition；`TextEditSink.cpp:20-57` |
| `ITfTextLayoutSink` | 应用文本布局变化 `OnLayoutChange`；可选实现 | Weasel 在 `TF_LC_CHANGE` 时重新取文字范围位置；`TextEditSink.cpp:59-70` |
| `ITfCompositionSink` | 由 `StartComposition` 安装；composition 被终止时回调 | Weasel 处理宿主终止空 composition 的情况，识别是否为当前 composition；`Composition.cpp:403-424` |
| `ITfDisplayAttributeProvider` | 提供 `ITfDisplayAttributeInfo`，应用据此绘制 composition 文本 | Weasel 定义一个点状下划线、`TF_ATTR_INPUT` 的输入属性；`DisplayAttributeInfo.cpp:10-17`、`DisplayAttribute.cpp:24-52` |
| `ITfThreadFocusSink` | 整个线程获得/失去前台焦点（不是单个文档） | 失焦 `_AbortComposition`；获焦时发零按键/回读刷新语言栏；`WeaselTSF.cpp:174-191` |
| `ITfActiveLanguageProfileNotifySink` | 当前语言 profile 被激活/停用 | 显隐语言栏、销毁候选；`WeaselTSF.cpp:210-225` |
| `ITfUIElementMgr`、`ITfCandidateListUIElement`、`ITfCandidateListUIElementBehavior`、`ITfIntegratableCandidateListUIElement` | 应用/TSF 协商候选 UI 的显示与数据；后者给搜索等集成提供键盘/数字显示/精确提交 | `CCandidateList` 实现候选数据接口，`StartUI` 调 `BeginUIElement`，更新时 `UpdateUIElement`；`CandidateList.h:7-47`、`CandidateList.cpp:269-340` |
| `ITfCompartmentEventSink` / `ITfSource::AdviseSink` | 监听输入模式/键盘开关 compartment；向 thread manager/文档上下文安装 sinks | Weasel 监听 `KEYBOARD_OPENCLOSE` 与转换模式；`Compartment.cpp:215-232`；各 sink 的 `AdviseSink` 见上 |

> 关键区分：`ITfTextEditSink::OnEndEdit` 是“编辑完成通知”，不是“提交文本 API”；`ITfDisplayAttributeProvider` 服务的是**应用文本里的 composition 显示**，不负责画候选窗；`ITfUIElementSink` 通常由**应用**实现，不是 Weasel TSF 要实现的东西。

### 2.3 编辑会话、锁与重入：真正的难点

[官方] `RequestEditSession` 的规则（[RequestEditSession][ms-request-edit]）：

- `TF_ES_ASYNCDONTCARE` 允许 TSF 自行决定同步/异步；`TF_ES_SYNC` 要求同步，失败返回 `TF_E_SYNCHRONOUS`；`TF_ES_ASYNC` 要求异步。`phrSession` 可返回 `TF_S_ASYNC`、`TF_E_SYNCHRONOUS`、`TS_E_READONLY`，或同步会话的 `DoEditSession` 返回值。
- **待处理异步会话按到达顺序处理；同步会话优先于待处理异步会话**。
- 在已有编辑会话里可以再请求会话，但**不能在只读会话里请求写会话**；在另一个文本服务已经持有锁的上下文中请求会得到 `TF_E_LOCKED`。
- 在 `OnEndEdit`、`OnLayoutChange`、`OnStatusChange` 通知中请求**同步读写**会失败；这是 Weasel 在 `OnLayoutChange` 只异步请求只读定位、在 `OnEndEdit` 中只异步结束 composition 的原因（`TextEditSink.cpp:20-70`、`Composition.cpp:159-227`）。
- Weasel 用 `ASYNCDONTCARE` 并在 `_UpdateComposition` 记录 `_async_edit = (hr == TF_S_ASYNC)`；`OnKeyUp` 在异步时跳过重复的 `_UpdateComposition`，把编辑/UI 留给 `DoEditSession`（`Composition.cpp:392-400`、`KeyEventSink.cpp:133-147`）。

**锁的本质**是“编辑 cookie + 应用文档锁协议”，不是 TIP 自己的互斥锁。Weasel 的 `DoEditSession` 中拿到的 `ec` 才可用于 `ITfRange::SetText`、`StartComposition`、`EndComposition`、`SetSelection`；离开会话后不能再拿旧 cookie 写（[Edit Contexts][ms-edit-context]、[Document Locks][ms-document-lock]）。

[源码] Weasel 的几个“反常规”处理，是 TSF 宿主差异带来的：

1. **在 `OnTestKeyDown` 就推进引擎**：源码注释列出 QQ2012 只发 `OnKeyDown`、Word 2010 x64 多次发 `OnTestKeyDown` 等怪组合，于是假定每个键最终会有 `OnKeyDown`；第一次 `OnTestKeyDown` 就送 Server，后续 `OnKeyDown` 只确认。这是宿主兼容的补丁，但意味着“测试”不是无副作用的（`KeyEventSink.cpp:76-115`）。
2. **在按键回调里做同步管道往返**：`_ProcessKeyEvent` 直接 `m_client.ProcessKeyEvent(ke)`（`KeyEventSink.cpp:37-38`、`WeaselClientImpl.cpp:58-65,193-202`）；管道读写是阻塞的，没有请求超时（`PipeChannel.cpp:41-49,71-77,88-100`）。Server 卡住会连带卡住宿主 UI 线程。
3. **鼠标选词合成 `VK_SELECT`**：候选窗点击后先发 IPC `SelectCandidateOnCurrentPage`，再 `SendInput` 发 `VK_SELECT` 让 TSF 走一次按键/响应/编辑会话；注释自问是否有更好办法（`CandidateList.cpp:397-408`）。这是需要在宿主矩阵里重点观察的重入路径。
4. **`OnCompositionTerminated` 的“空 composition”语义**：源码注释说即使正常关闭，TSF 也可能在结束空 composition 时回调；Weasel 用 `_IsCurrentComposition` 和 `_status.composing` 区分“宿主外部终止”与“被新 composition 替换”，避免误清 Rime 状态（`Composition.cpp:403-424`）。

### 2.4 按键 → 引擎 → composition/candidate → 上屏

**图 2：Weasel 正常按键与提交主路径（简化；鼠标选词另走一轮）**

```mermaid
sequenceDiagram
    autonumber
    actor U as 用户
    participant H as 宿主 UI 线程
    participant T as WeaselTSF + CCandidateList
    participant S as WeaselServer / RimeWithWeasel
    participant R as librime
    participant P as WeaselPanel
    U->>H: 按键
    H->>T: OnTestKeyDown / OnKeyDown(pic, wParam, lParam, pfEaten)
    T->>T: _ProcessKeyEvent → ConvertKeyEvent
    T->>S: 管道 ProcessKeyEvent(ke, session)
    S->>R: process_key(session, keycode, mask)
    R-->>S: handled
    S->>R: get_commit / get_status / get_context
    R-->>S: 提交文本、状态、当前页候选
    S-->>T: action/commit/ctx 文本；首次或变更时含 style
    T-->>H: pfEaten = handled
    T->>H: RequestEditSession(ASYNCDONTCARE | READWRITE)
    H->>T: DoEditSession(ec)
    T->>H: StartComposition / SetText(preedit 或 commit) / EndComposition
    T->>P: UpdateUI → Show；WM_PAINT → D2D/DComp
    opt 用户点击候选
        U->>P: WM_LBUTTONUP
        P->>T: UICallback(selection)
        T->>S: SelectCandidateOnCurrentPage + SendInput(VK_SELECT)
        S->>R: select_candidate_on_current_page
        R-->>S: 提交文本与新上下文
        S-->>T: 下一轮响应
        T->>H: 将提交文本写入 composition 并结束
    end
```

（`OnTestKeyDown` 吞键后，Weasel 的 `OnKeyDown` 只确认而不重复送 Server；见 `KeyEventSink.cpp:86-115`。）

**composition 与提交细节（Weasel 0.18）**：

- **开始**：`CStartCompositionEditSession` 用 `ITfInsertAtSelection::InsertTextAtSelection(TF_IAS_QUERYONLY)` 取空 range，再 `ITfContextComposition::StartComposition`，把 selection 收到末尾并更新位置（`Composition.cpp:24-72`）。`_StartComposition` 同时 `_cand->StartUI()`（`Composition.cpp:62-72`）。
- **非 inline 预编辑**：TSF composition 只作为“占位/提交锚”，候选窗自己显示 `ctx.preedit`；`_ShowInlinePreedit` 仅在 `config.inline_preedit` 时调用（`EditSession.cpp:52-53`、`Composition.cpp:318-330`）。候选窗通过 `UpdateUI` 的 `status.composing` 决定显隐（`CandidateList.cpp:201-219`）。
- **inline 预编辑**：`CInlinePreeditEditSession` 把 Rime `preedit` 写入 composition range，套 `GUID_PROP_ATTRIBUTE` 的显示属性，按 `TextAttribute` 设置 caret（`Composition.cpp:276-315`、`DisplayAttribute.cpp:24-52`）。此时文本由宿主绘制，候选窗只负责候选列表。
- **提交**：`DoEditSession` 先读 Server 响应；若有 `commit`，`_InsertText` 把 `commit` 写入当前 composition range（`SetText`），再 `_EndComposition(..., clear=false, endUI=!status.composing)` 结束 composition；`SetText` 已替换 range 内容，随后 `EndComposition` 使文本“定稿”，所以 `clear=false` 不会把提交文本清掉（`EditSession.cpp:19-55`、`Composition.cpp:351-390,94-134`）。若 Rime 同时进入新的 composing（如自动上屏后继续），则不结束 UI 并重新 `StartComposition`（同文件）。
- **位置与 UI 的顺序**：正常更新时先 `_UpdateCompositionWindow`（异步只读取 `GetTextExt`），等位置会话返回后才通过 `_FlushPendingUI` 发布候选，避免候选先画在旧光标处；这是 0.18 对“候选窗跟随光标”的重要修补（`EditSession.cpp:57-67`、`Composition.cpp:213-255`、`WeaselTSF.cpp:248-255`）。

### 2.5 候选窗的归属、位置、焦点、DPI

**归属与激活**（Weasel 源码，待运行时复核）：

- 候选 `UI` 由 `CCandidateList` 持有（`CandidateList.cpp:11-13`），`_MakeUIWindow()` 用当前活动视图的窗口作为父/所有者：`ITfThreadMgr::GetFocus` → `ITfDocumentMgr::GetTop` → `ITfContext::GetActiveView` → `ITfContextView::GetWnd`，失败回退 `GetFocus`（`CandidateList.cpp:245-267,364-367`）。
- `WeaselPanel` 用 `CreateWindowEx(WS_POPUP | WS_CLIPSIBLINGS, ..., parent, ...)` 创建；对 `WS_POPUP`，`hWndParent` 就是 owner。扩展风格含 `WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST | WS_EX_NOREDIRECTIONBITMAP`（非预览模式）；`WM_MOUSEACTIVATE` 返回 `MA_NOACTIVATE`，显示用 `SW_SHOWNA`（`WeaselPanel.cpp:382-427,1056-1058,149-163`）。因此点击候选不会把焦点从宿主抢走，鼠标事件由候选窗自己接收并回调。
- 注释明确提到 UWP 候选窗必须由 active view 窗口拥有（`CandidateList.cpp:208-210`）；这正对应微软 IME 要求的 owned-window 约束（[IME 要求][ms-ime-req]）。
- 候选窗在 TSF 回调线程上创建，WeaselTSF/WeaselUI 没有自建 UI 线程；D2D 工厂是 `SINGLE_THREADED`，设备资源为进程级共享（`d2d.cpp:96-97,52-53`；`WeaselTSF.cpp:265-272` 仅用于拉起 Server 的后台线程）。

**定位与多屏/DPI**：

- TSF 侧：`CGetTextExtentEditSession` 在只读编辑会话中取 composition range（或选区）的 `ITfContextView::GetTextExt`，单位是屏幕坐标；若 `enhanced_position` 且返回矩形在宿主前台窗口外，用 `GetCaretPos` 做偏移补偿；若首次 rect 高度为 0 则开启 CUAS workaround 标记（`Composition.cpp:159-209,230-245`）。这不是公开 TSF 保证，而是针对异常宿主的补丁。
- `WeaselPanel::_Reposition` 用 `MonitorFromRect` 选显示器，在 `rcWork` 内夹取 x，底部不够时翻到光标上方，并处理阴影/竖排偏移；位置会写回 `m_inputPos`（`WeaselPanel.cpp:866-933`）。`WM_DPICHANGED` 重设窗口、重算 DPI 与 DirectWrite 资源（`WeaselPanel.cpp:1252-1266`、`d2d.cpp:576-603`）。
- 源码把创建窗口的线程切到 `PER_MONITOR_AWARE_V2`，再恢复旧 context（`WeaselPanel.cpp:26-50,409`）；微软 IME 指南反而建议 IME 不要自己声明 DPI 级别，要跟随宿主进程的 DPI awareness（[IME 要求][ms-ime-req]）。两者不必然冲突（线程/窗口级 vs 进程级），但在混合 DPI 多屏、宿主为 system-aware/unaware 时是重点验证点，不能仅凭 0.18 的修复记录认定所有宿主正确。
- 候选皮肤若引入更大的阴影/装饰，Weasel `Layout` 的 `offsetX/offsetY` 与 `_ResizeWindow`/`_Reposition` 的剪裁假设要同步改，否则会被窗口边界裁掉（`WeaselPanel.cpp:238-274,840-933`）。

### 2.6 UILess、搜索集成、触屏与可访问性

- Weasel 注册了 `GUID_TFCAT_TIPCAP_UIELEMENTENABLED`、`IMMERSIVESUPPORT` 等类别；`CCandidateList::StartUI` 调 `BeginUIElement(this, &_pbShow, &uiid)`，仅当 `_pbShow` 为真才复制样式、建窗；`UpdateUI` 始终 `Show(_pbShow)`，所以应用拒绝显示时不会强行弹窗（`Register.cpp:78-88`、`CandidateList.cpp:286-323,201-219`）。
- `CCandidateList` 还实现 `ITfCandidateListUIElementBehavior` 与 `ITfIntegratableCandidateListUIElement`，提供候选字符串、当前选择、页信息、`OnKeyDown` 等；这使搜索等集成控件可以取候选数据（`CandidateList.h:7-47`；[Integratable][ms-integratable]、[CandidateListUIElement][ms-candidate-ui]）。但实现较薄（如 `GetPageIndex` 固定 1 页），搜索/Start 菜单的真实表现未验证。
- [官方] 微软 IME 要求还包括：避免候选窗被触屏键盘遮挡（用 `InputPane`）、参与 light-dismiss（`NotifyWinEvent` 发 `EVENT_OBJECT_IME_SHOW/HIDE/CHANGE`）、候选列表要有 UIA 约定（`IME_Candidate_Window` 等）（[IME 要求][ms-ime-req]）。
- **[源码检索]** 在 `WeaselTSF/` 与 `WeaselUI/` 的该快照中未检索到 `InputPane`、`NotifyWinEvent`、`EVENT_OBJECT_IME_*`、UIA provider 等实现。不能据此断言系统绝不提供任何辅助，但这些是 Weasel 目前未显式覆盖的兼容/无障碍缺口；自研候选 UI 若要达到产品级，应补上或明确测试范围。另：宿主可用 `ITfThreadMgrEx::GetActiveFlags` 的 `TF_TMF_IMMERSIVEMODE` 区分 Store app；Weasel 的 `isImmersive()` 有定义但未见调用（`WeaselTSF.h:199-201`；[GetActiveFlags][ms-activeflags]）。

## 3. Weasel 0.18 的实际架构映射

> 本节除注明外均为 **[源码]** 静态阅读结论；运行时行为由 P0/P1 复核。

### 3.1 模块与进程职责

| 模块 | 产物/位置 | 职责 | 关键依据 |
| --- | --- | --- | --- |
| `WeaselTSF` | `weasel.dll`/`weaselx64.dll` 等；**宿主进程内** | TSF TIP：接口 sinks、按键、composition、inline preedit、语言栏、候选窗生命周期；**不链接 rime** | `WeaselTSF/xmake.lua:1-6`；`WeaselTSF.h:11-20`；`WeaselTSF.cpp:124-171` |
| `WeaselServer` | `WeaselServer.exe`；每用户常驻 | IPC 服务、Rime 会话/引擎、样式/配置加载、维护模式、托盘/提示；创建一个 `UI` 仅用于通知提示 | `WeaselServerApp.cpp:5-7,35-65`；`WeaselServer/xmake.lua:5` |
| `RimeWithWeasel` | 静态库；只进 Server/Deployer | `RimeTraits`/初始化/部署适配、IPC session→Rime session、`process_key`、响应序列化、样式/应用选项 | `RimeWithWeasel.cpp:85-149,266-294,748-921,1120-1350`；`RimeWithWeasel.h:25-34` |
| `WeaselIPC` | 静态库；所有客户端/服务端共享 | 协议命令枚举、`PipeMessage`+文本 body、请求/响应、会话、样式/候选反序列化 | `include/WeaselIPC.h:18-88,178-185`；`WeaselClientImpl.cpp:58-65,145-156,193-202`；`include/PipeChannel.h:87-90,120-125,151-182` |
| `WeaselIPCServer` | 静态库 | 命名管道监听、每连接线程、全局 `g_api_mutex` 串行、命令分派、维护/托盘 | `WeaselServerImpl.cpp:155-165,181-195,231-242,394-454` |
| `WeaselDeployer` | `WeaselDeployer.exe` | 设置/词典界面、`/deploy` 编排、样式预览（内嵌 `UI`）、调用 librime 部署 | `WeaselDeployer/Configurator.cpp:68-87,150-188`；`WeaselDeployer.cpp:100-107,129-150` |
| `WeaselUI` | 静态库；TSF、Server、Deployer 共用 | `UI` facade → `WeaselPanel` → D2D/DComp/DWrite 布局与绘制；无 rime 依赖 | `WeaselUI/xmake.lua:1-4`；`WeaselUI.cpp:6-35,55-116`；`WeaselPanel.cpp:382-550` |
| `WeaselSetup`/安装器 | `WeaselSetup.exe` + NSIS | 复制 DLL 到系统目录、注册 TSF、写语言 profile、部署、启动 Server、自启 Run 键 | `WeaselSetup/imesetup.cpp:205-232,389-450,452-519`；`output/install.nsi:43,337-339` |

> 构建与测试说明：`weasel/librime`、`weasel/plum` 子模块在该浅快照中为空；`librime/plugins` 只有框架，完整方案/插件需另取。本轮未构建，因此“哪套工具链能在 26H2 上出包”未验证。

### 3.2 候选窗究竟在哪个进程/线程

**结论（源码静态结论，待运行时复核）**：Weasel 0.18 的候选窗不在 `WeaselServer.exe`，而在每个使用输入法的宿主进程里。

- `CCandidateList` 是 `WeaselTSF` 的成员，自己 `make_unique<UI>()`（`CandidateList.cpp:11-13`；`WeaselTSF.cpp:35`、`WeaselTSF.h:222`）。
- `_StartComposition` 调 `_cand->StartUI()`；`StartUI` 调 `BeginUIElement`，然后 `_MakeUIWindow` → `UI::Create` → `WeaselPanel::Create` → `CreateWindowEx`。窗口类的 `hInstance` 是 `GetModuleHandle(nullptr)`，即宿主模块（`CandidateList.cpp:286-323,364-367`；`WeaselPanel.cpp:399-415`）。
- Server 侧 `m_ui` 也创建窗口（`WeaselServerApp.cpp:35-39`），但正常组字路径 `_UpdateUI` 只 `Hide()` + `Update(weasel_context, status)`，其中 `weasel_context` 基本为空；只有 `_ShowMessage`（部署/方案/开关提示）会 `ShowWithTimeout`（`RimeWithWeasel.cpp:525-560,677-739`）。所以 Server 的 UI 是“提示层”，不是候选层。
- 进程内成本：D2D 设备为每个宿主进程共享一份，每个候选窗另有 device context/swapchain；`WeaselPanel` 也在每宿主各有一份。0.18 默认用 **WARP** 软件设备（失败才硬件），以避免在任意宿主里加载显卡驱动（`d2d.cpp:58-96`）；DComp swapchain 为 `B8G8R8A8_UNORM`、预乘 alpha（`d2d.cpp:249-319`）。这意味着主题越重，CPU/内存成本越分散到每个使用过输入法的宿主进程（无性能数字，需实测）。

### 3.3 一次按键的 Weasel 调用链（带定位）

1. TSF 调用 `WeaselTSF::OnTestKeyDown`/`OnKeyDown`；`_ProcessKeyEvent` 先检查键盘开关/禁用、`_EnsureServerConnected()`，再 `ConvertKeyEvent`（`KeyEventSink.cpp:11-63,86-145`）。
2. `m_client.ProcessKeyEvent(ke)` → `ClientImpl::_SendMessage(WEASEL_IPC_PROCESS_KEY_EVENT, ke, session_id)` → `PipeChannel::Transact`（写请求、阻塞读响应）；Server 端 `g_api_mutex` 下 `OnKeyEvent` → `RimeWithWeaselHandler::ProcessKeyEvent` → `rime_api->process_key`（`WeaselClientImpl.cpp:58-65,193-202`；`WeaselServerImpl.cpp:181-195,231-242`；`RimeWithWeasel.cpp:266-294`）。
3. Server 在 `_Respond` 里依次 `get_commit` → `get_status` → `get_context`；候选由 `_GetCandidateInfo` 从当前页的 `text`/`comment`/`select_labels` 构造 `CandidateInfo`，用 Boost 文本归档写入 `ctx.cand=...`；预编辑写入 `ctx.preedit`/`ctx.preedit.cursor`；样式只在 `!__synced` 时写入 `style=...`（`RimeWithWeasel.cpp:454-477,748-921`；`WeaselIPCData.h:71-121,436-523`）。
4. TSF `_UpdateComposition` 调 `RequestEditSession(... this ..., ASYNCDONTCARE | READWRITE)`；稍后 `DoEditSession(ec)` 调 `m_client.GetResponseData(ResponseParser)` 读取并解析响应（`Composition.cpp:392-400`；`EditSession.cpp:6-69`）。
5. `DoEditSession` 按响应写 composition/提交文本，并调 `_UpdateUI`；`_UpdateUI` → `CCandidateList::UpdateUI` → `_ui->Update(ctx,status)` → `WeaselPanel::Refresh` → `WM_PAINT`/`DoPaint` → DComp `Present`（`CandidateList.cpp:201-219`；`WeaselUI.cpp:55-69`；`WeaselPanel.cpp:332-362,459-550`）。
6. 用户鼠标选择：`WeaselPanel::OnLeftClickUp` → `UICallback` → `CCandidateList` 开始注册的回调 → `WeaselTSF::HandleUICallback` → `SelectCandidateOnCurrentPage` + `SendInput(VK_SELECT)`；Server 的 `select_candidate_on_current_page` 只改变选中项，随后合成的 `VK_SELECT` 触发下一次 `ProcessKeyEvent` 响应，TSF 再走一轮编辑会话完成提交（`WeaselPanel.cpp:1060-1105`；`CandidateList.cpp:304-308,397-408,448-458`；`RimeWithWeasel.cpp:314-322`）。
7. 连续按键时，`_ProcessKeyEvent` 每次都是一次同步管道往返；所有宿主共享 Server 的单个 `g_api_mutex`。这条“TSF 在宿主内、引擎在 Server”的边界是 Weasel 性能/故障隔离的核心，也是其同步阻塞风险的来源（源码事实；无实测数据）。

### 3.4 主题/样式从配置到像素

1. 主题的当前写法是 `weasel.custom.yaml` 的 `patch` / 方案内 `style/*` / `preset_color_schemes`；`.custom` 的补丁在配置编译时通过 `AutoPatchConfigPlugin` 合入（`librime/src/rime/config/auto_patch_config_plugin.cc:18-36`）。改 YAML 后不是热加载，需要部署或重启/重载路径让 `config_open("weasel")` 读到新编译结果。
2. Server `Initialize` 调 `config_open("weasel")` → `LoadWeaselUIStyle`（字体、字号、`inline_preedit`、布局/间距/圆角/阴影、颜色方案等）→ `m_ui->style()`；并读取 `style/color_scheme_dark` 等，`m_base_style` 留存（`RimeWithWeasel.cpp:103-149,1120-1350`）。颜色方案解析在 `_UpdateUIStyleColor`（同文件 `1357-1416`）。
3. 切换方案时 `_LoadSchemaSpecificSettings` 先 `m_base_style`，再叠加方案 `style/*` 与方案颜色/图标；图标路径在用户/共享数据目录查找（`RimeWithWeasel.cpp:562-625`）。
4. 每个 IPC 会话的 `SessionStatus` 保存 `UIStyle`/状态/`__synced`（`RimeWithWeasel.h:25-34`）。`_Respond` 在 `!__synced` 时把 `UIStyle` 用 `boost::archive::text_woarchive` 序列化为 `style=` 行；TSF `ResponseParser`/`Styler` 解到 `_cand->style()`（`RimeWithWeasel.cpp:912-921`；`EditSession.cpp:11-14`；`CandidateList.h:89`）。
5. `CandidateList::StartUI` 才把 `_style` 赋给 `_ui->style()`；`WeaselPanel::Refresh` 发现 `m_ostyle != m_style` 才重建 DirectWrite 格式资源（`CandidateList.cpp:313-314`；`WeaselPanel.cpp:332-341`）。所以“组字中途改主题/暗色”很可能要等下一次 composition/会话同步才完全生效；Server 的 `WM_SETTINGCHANGE`/`WM_DWMCOLORIZATIONCOLORCHANGED` → `UpdateColorTheme` 只更新 Server 侧样式并把会话 `__synced=false`，没有反向通知 TSF 的通道（`WeaselServerImpl.cpp:56-65,232-260`；`RimeWithWeasel.cpp:232-262`）。此为待测项。
6. 绘制端：`UIStyle` 目前是固定的颜色/字体/几何字段集（`WeaselIPCData.h:197-297`）；D2D 只有 `ID2D1SolidColorBrush`（`d2d.h:170`、`d2d.cpp:324-326,565-574`），图标是四态 `HICON` 位图；没有图片/渐变/连续动画字段。自研主题若要做图片、渐变、逐候选富内容、动画，应在自己的 UI/协议里设计，而不是继续往 Boost 文本归档里堆字段（无版本协商，见下）。

### 3.5 部署、重载与“输入穿透”

- 部署入口：`WeaselDeployer /deploy` → `Configurator::UpdateWorkspace`：拿 `WeaselDeployerMutex`，向 Server 发 `StartMaintenance`，`rime->deploy()` + `deploy_config_file("weasel.yaml","config_version")`，再 `EndMaintenance`（`Configurator.cpp:150-188`）。Server `StartMaintenance` → `Finalize()`（`rime_api->finalize()`、`m_disabled=true`、清会话）→ `_UpdateUI`；`EndMaintenance` → 重新 `Initialize`（`RimeWithWeasel.cpp:103-157,479-490`）。
- `RimeWithWeaselHandler::ProcessKeyEvent` 在 `m_disabled` 时直接返回 FALSE，键继续交给宿主；因此**部署/维护期间输入穿透**（字母可能直接进入应用）。服务未连接时 `_ProcessKeyEvent` 也不吃键；`_EnsureServerConnected` 会重试并异步拉起 `start_service.bat`（`RimeWithWeasel.cpp:271-275`；`KeyEventSink.cpp:19-23`；`WeaselTSF.cpp:238-283`）。
- **组字过程中进入维护/Server 重启**的状态没有事务保证：`StartMaintenance` 清空 `SessionStatus`/Rime sessions（`RimeWithWeasel.cpp:479-483`），TSF 侧可能仍持有 composition；需实测是否需要 abort/清空。`RemoveSession` 的 TODO 也说明销毁 Rime 会话前不会强制提交（`225-226`）。
- 协议耦合：`CandidateInfo`/`UIStyle` 的 Boost 文本归档没有显式版本号/协商；TSF 与 Server 必须同版本配套，扩展主题字段时升级/回滚风险高（`WeaselIPCData.h:436-523`、`RimeWithWeasel.cpp:912-921`）。

### 3.6 为什么 TSF 不能被纯外部进程替代；候选窗外置的可行性

**纯外部进程不可能替代 TSF DLL**，原因不是性能，而是职责位置：

1. **加载契约**：TSF 文本服务是 in-proc COM server，通过 `InprocServer32` 被加载进宿主；`ActivateEx` 直接收到宿主的 `ITfThreadMgr*` 与 `TfClientId`（[架构][ms-arch]、[ITfTextInputProcessorEx][ms-tip]）。
2. **按键裁决**：`ITfKeyEventSink` 在宿主线程被同步调用，TIP 必须当次填 `pfEaten`；外部进程无法替代这个“吃掉/放行”的同步决定。
3. **文档访问**：`ITfContext`、`ITfRange`、`edit cookie`、composition 都属于宿主线程的 TSF 对象；`DoEditSession` 只在宿主线程的文档锁内有效，外部进程不能持有/使用该 cookie。
4. **隔离边界**：TIP 被加载进应用容器后受与 AppContainer 应用相同限制；UIPI 会阻止低完整性进程向高完整性进程发窗口消息/hook/注入（[IME 要求][ms-ime-req]、[UIPI][ms-uipi]）。想靠一个中完整性外部进程去操作管理员/UWP 宿主，方向本身就与这些边界冲突。

**候选窗外置**（保留一个 in-proc TSF 桥，把候选窗/渲染放到独立进程）是“可能但要付代价”的 D1，不是 v1：

- 收益：候选渲染和动画集中在一个进程，避免每个宿主进程各建 D2D/WARP 资源；便于和桌宠/组件共用自研渲染引擎；UI 崩溃不必拖垮宿主（但桥仍可能拖垮）。这些是架构推断，尚无测量。
- 代价：内核 TSF 桥仍需在宿主进程；候选窗变成跨进程窗口，无法自然满足“owned by active view”的部署约束；UWP/AppContainer 下外部进程无法像 in-proc TIP 那样取得其 view 的 owner 关系；高完整性宿主下 UIPI、桌面/会话切换、焦点、触摸键盘层级、多显示器/混合 DPI 都多一层不确定性；UILess 下应用要自绘候选，外部窗必须被抑制；还要额外传输候选数据、锚点、选择结果与生命周期；多一个进程的崩溃恢复/安全面。
- **结论**：先做 C（候选窗留在宿主、只替换渲染实现），不要先做 D1。若以后确实需要统一渲染进程，先证明桌面模式下“外部候选窗 + in-proc fallback”能在管理员、UWP、多 DPI、全屏游戏矩阵中成立；否则它会变成双 UI 路径的维护负担。

## 4. librime 引擎边界

> 本节接口语义为 **[官方]** C API 文档，映射为 **[源码]**；未做运行验证。

### 4.1 C API 与生命周期

[源码] `librime/src/rime_api.h` 的 `rime_get_api()` 返回带 `data_size` 的版本化函数表（`rime_api.h:300-374,567`）；调用方用 `RIME_STRUCT`/`RIME_STRUCT_HAS_MEMBER`/`RIME_API_AVAILABLE` 做结构体与可选函数兼容（`rime_api.h:59-81,569-572`）。`RimeTraits` 包含 shared/user/prebuilt/staging 数据目录、distribution 名称/版本、`app_name`（必须 `rime.x` 形式）、模块列表、日志级别/目录（`rime_api.h:90-121`）。**`setup` 必须在任何其他 API 之前调用**（`rime_api.h:306-309`）。

| 阶段 | 调用 | 作用/要点 |
| --- | --- | --- |
| 配置 | `setup(RimeTraits*)` | 设置数据目录、部署者、日志；Weasel 在 Server/Deployer 构造函数/Initialize 中调用 | 
| 初始化 | `initialize(traits)` → `start_maintenance(false)` → `join_maintenance_thread()` | 启动 Service/加载模块；检测改动并跑维护；可阻塞 | 
| 部署 | `deployer_initialize` → `deploy()` / `deploy_config_file()` | 在 Deployer 进程内编译方案/配置；Server 走维护模式交接 | 
| 运行 | `create_session`、`process_key`、`get_context`/`get_status`/`get_commit`、`select_candidate_on_current_page`、`highlight_candidate_on_current_page`、`change_page` | 每个 session 一个 `Engine`/`Context`；当前页由 C API 生成快照 | 
| 退出 | `finalize()` | join 维护线程、停 Service、清 Registry/模块；Weasel `Finalize` 调用（`RimeWithWeasel.cpp:151-157`） | 

（Weasel 的实现：`RimeWithWeasel.cpp:85-149,168-230,266-294,314-345,454-490`；`rime_api.h:330-374,488-557`；`rime_api_impl.h:58-143,156-184,216-286`。）

### 4.2 Session、Context、Candidate、Status、Commit

- **Session**：C 侧 `RimeSessionId` 是不透明整数（`rime_api.h:57`）；C++ `Service` 用 map 管理 `Session`，`Session` 持有 `Engine`、`commit_text_`、最近活跃时间；默认会话 5 分钟无活动可清理（`service.h:32-55`；`service.cc:85-147`）。每个 session 有独立 schema/context/选项。
- **Engine**：`Session` 构造时 `Engine::Create()`；`ConcreteEngine` 按 schema 的 `engine/processors`、`engine/segmentors`、`engine/translators`、`engine/filters` 建立管线，另有 `Switcher`（`engine.cc:129-131,559-590`）。**输入算法由方案 YAML 配置决定，不是写死在 librime 里。**
- **Context**：C API 的 `RimeContext` 是当前页快照，包含 `RimeComposition`（preedit/光标/选区）、`RimeMenu`（page_size/page_no/高亮/候选数/候选数组/select_keys）、`commit_text_preview`、`select_labels`（`rime_api.h:123-167`）；`get_context` 按 schema 的 page_size 取当前页候选（`rime_api_impl.h:216-286`）。
- **Candidate**：C 侧只有 `text`、`comment`、`reserved` 三个字段（`rime_api.h:131-135`）；没有图标、颜色、富媒体。C++ `Candidate` 也只有类型/范围/质量/文本接口。
- **Status**：C 侧 `is_composing`、`is_ascii_mode`、`schema_id` 等（`rime_api.h:182-194`）。Weasel 自己的 `Status`（含 disabled/full_shape/type）是 IPC 前端结构，不是 Rime C 结构（`WeaselIPCData.h:152-188`、`RimeWithWeasel.cpp:764-795`）。
- **Commit**：`process_key` 后由 `get_commit` 取未读提交文本；`commit_composition`/`clear_composition` 控制 composition（`rime_api.h:357-374`；`RimeWithWeasel.cpp:748-761`）。

### 4.3 Weasel 怎么调用 librime

- `RimeWithWeaselHandler` 只存在于 Server/Deployer；TSF 与 WeaselUI **不链接 rime**（`WeaselServer/xmake.lua:5`、`WeaselDeployer/xmake.lua:5`、`WeaselTSF/xmake.lua:5`；对 `WeaselTSF/`、`WeaselUI/` 源码检索无 `rime_api` 引用）。
- Weasel 的 IPC `WeaselSessionId` 与 `RimeSessionId` 是不同的数；`SessionStatusMap` 保存映射、样式与状态（`RimeWithWeasel.cpp:168-230`；`RimeWithWeasel.h:25-34`）。
- `RimeTraits` 的 shared/user 目录来自 `WeaselSharedDataPath`/`WeaselUserDataPath`：共享目录是 exe 旁 `data`，用户目录默认 `%AppData%\Rime`（可由注册表覆盖）（`WeaselUtility.cpp:6-31`；`RimeWithWeasel.cpp:85-101`）。`prebuilt_data_dir=shared_data_dir`。
- 部署：`WeaselDeployer` 初始化 `deployer_initialize`，`UpdateWorkspace` 调 `deploy()`/`deploy_config_file`；Server 维护结束重新 `initialize`（`Configurator.cpp:68-87,150-188`；`RimeWithWeasel.cpp:103-149,479-490`）。
- 数据：方案 YAML、词典、OpenCC 数据、部署后 `build/` 由 Weasel 构建脚本/plum 安装，不属于 librime 二进制（`weasel/build.bat:288-295`、`weasel/README.md`、`librime/data/minimal` 仅小样例）。`rime_api.h` 的 `modules` 允许加载插件；`librime/README.md:104-112` 明确列出 `librime-lua`、`librime-octagram`、`librime-predict` 等插件，其中 **librime-lua 标注为 GPL**。选方案前要盘插件及其许可，不能把“librime 是 BSD”推导成“整套输入法数据/插件都无 GPL”。

### 4.4 属于 / 不属于 librime

| 属于 librime（库/API） | 不属于 librime（需别人/数据提供） |
| --- | --- |
| C ABI、`RimeApi`、Setup/Initialize/Finalize、session/service、配置读取、部署任务编排、引擎管线、候选生成与当前页快照 | TSF/COM/TIP、按键 sink、composition、inline preedit、候选窗/主题、焦点/DPI/owned window |
| 方案/词库的**加载与编译机制** | 具体方案 `*.schema.yaml`、词典 `*.dict.yaml`、`default.yaml`、OpenCC 字典、`build/` 部署产物 |
| 可选插件框架；插件 API | `librime-lua`/octagram/predict 等插件本体及数据；插件许可各自不同 |
| 部署 API（`deploy` 等） | 安装器、托盘、设置 UI、皮肤编辑器、部署 UI、自动更新、Server/IPC、日志路径策略 |

[源码/许可] Weasel 为 GPLv3（`weasel/README.md:12`、`weasel/LICENSE.txt:1-4`）；librime 为 BSD-3-Clause（`librime/README.md:7,15-17`、`librime/LICENSE:1-12`）。**复制/改写 WeaselTSF、WeaselUI、WeaselServer、WeaselIPC 都是 GPLv3 代码，不是“只借鉴想法”**；法务上是否构成组合作品需单独判断。纯自研 TSF + librime 则不受 Weasel GPL 约束，但仍需遵守 librime/Boost 等声明与插件许可。

## 5. 自研选项比较与 v1 建议

> 本节是 **[推断]**（基于前述源码/官方证据的路线评估），不构成工期或性能承诺。

### 5.1 四个选项（相对工作量用 S/M/L，不是工期）

| 维度 | A：fork 整套 Weasel 改主题 | B：自写最小 TSF + librime | C：复用 WeaselTSF（含窗口/会话骨架）+ 自研候选 UI/主题 | D1：in-proc TSF 桥 + 外部候选窗 |
| --- | --- | --- | --- | --- |
| COM/TSF 工作量 | 最小（现成） | 最大：注册、sinks、编辑会话、composition、UIElement、语言栏、UILess、安装/签名 | 小：沿用 WeaselTSF；主要改 `UI` 接缝/数据协议 | 中：in-proc 桥 + 跨进程 UI 协议 + fallback |
| 宿主兼容风险 | 低（Weasel 已踩坑；但 fork 后仍需回归） | 高，几乎全部重新踩 | 低-中（TSF 外壳沿用；自研 UI 是新风险） | 高（窗口 owner/焦点/AppContainer/UIPI/DPI/UILess） |
| 候选/主题可控性 | 当前 `UIStyle`+硬编码 D2D 布局；做图片/动效要改渲染器 | 完全自由 | **高**：渲染器/主题 token 自己拥有 | 高，但双路径/兼容成本 |
| 字体与焦点 | 现成 DWrite/布局/owned 窗口，受现有实现约束 | 自己决定；需自己处理所有宿主 | 自己实现/复用 DWrite；焦点骨架可用 Weasel | 跨进程焦点/owned 窗口问题多 |
| 注册/安装 | 现成；但仍需 GPL 合规与签名 | 自己实现 profile/categories、系统目录安装、ARM/WOW64 | 沿用 Weasel 安装/注册 | 同 C，另加 UI 进程安装/生命周期 |
| 调试难度 | 低-中（在宿主内调试） | 高 | 中（TSF 调试仍难，但有现成骨架） | 最高（跨进程/多宿主/多 DPI） |
| 许可证 | GPLv3（整包及修改） | librime BSD + 自有代码（插件另算） | GPLv3（复用 WeaselTSF/CandidateList/Server 时）；自研 UI 也难切割 | 同 C + 外部 UI 的 GPL/自有组合判断 |
| 维护/升级 | 需跟随上游 0.18 的 DComp/TSF-only 改动；冲突面大 | 完全自有；要自己追 Windows TSF 变化 | 锁定 TSF 外壳；主题/UI 可独立迭代；仍需跟进上游 TSF 安全/兼容修复 | 跨进程协议和两套 UI 生命周期，维护最大 |
| 主题资产/统一性 | 低-中；与桌宠/组件主题模型割裂 | 高，但周期长 | **高**；可把主题编译器输出接到自研候选 UI | 高但为两套路径付出复杂度 |

### 5.2 推荐：v1 走 C，而不是直接 A/B/D1

**推荐路线（明确版）**：

> **C1（v1）**：以 Weasel 0.18 为固定基线，保留 `WeaselTSF`/`CCandidateList`/`WeaselIPC`/`WeaselServer`/`RimeWithWeasel` 的 TSF 外壳、组字/提交和引擎会话管理；**替换 `WeaselUI` 的实现与主题输入通道**，做自研候选窗/主题渲染器（先实现一个最小可用的自有外观，保持 `weasel::UI` facade 与 `Context/Status/CandidateInfo` 契约，必要时加版本化扩展）。v1 不重写 TSF，不重写 librime，不把候选窗搬到外部进程。

为什么是它：

1. **把最难、最不差异化的部分留在已验证代码里。** TSF 的痛点不是“调哪个接口”，而是 `OnTestKeyDown` 副作用、异步编辑会话、空 composition、CUAS 宿主、owned window、UIPI/AppContainer、32/64 位等一连串宿主差异（§2、§6）。WeaselTSF 已围绕这些宿主差异积累了实现与修补；v1 重写它不会让主题产品更好，只会把团队变成 TSF 兼容性维护者。
2. **把真正的产品差异化放在可拥有边界内。** 候选 UI/主题是桌面主题包五面统一的一部分，必须能吃我们自己的 tokens/图片/动效/布局，而不是被 `UIStyle` 的固定颜色集与硬编码 D2D 布局锁死。C 把自研力气集中在 `WeaselUI` 背后的渲染/布局/主题协议；TSF 外壳只当“宿主适配层”。
3. **它比 A 更符合长期方向。** 若只是 A，主题能力仍受上游 `UIStyle`/layout 限制，做到图片/渐变/动效仍要重写渲染器，但还要背整包 server/deployer/设置 UI 的 fork 冲突；C 可以逐步把 `WeaselServer`/`WeaselDeployer` 换成自有引擎宿主和主题编译器，而不先动 TSF 外壳。v1 的输入法表面可以暂时是 GPLv3 的受控子部件，产品其余部分继续自研。
4. **它比 B 的风险/周期匹配 v1。** B 的“最小 TSF 客户端”实际至少还要：COM 注册与安装器、`ITfTextInputProcessorEx`/KeyEventSink/ThreadMgrEventSink/TextEditSink/CompositionSink/DisplayAttributeProvider、异步编辑会话、composition/commit、UIElement/UILess、语言栏、focus/DPI、AppContainer、32/64 位、签名。没有矩阵证据前，v1 直接押 B 等于把输入法面从“主题问题”变成“平台兼容项目”。如果 B 是长期目标，先把 B 当 **PoC 研究项**（§7），不要当 v1 交付路径。
5. **A 仍保留为 fallback 与对照。** 如果 C 的 `UI` 接缝在某一宿主/某类 UILess 应用上证明无法保持行为，可用 A 作为保底（先用上游 UI 上线，主题先做颜色/字体/几何）；但这不是终局。**D1 不作为 v1，只作为通过 C 接缝后的 2 期选项。** 若产品发布必须闭源、不能接受 GPLv3，C/A 都不成立，需把 B 作为独立路线（或至少把复用限定到法务确认的边界）；这个许可决策应前置，不能等 v1 做完再发现。

### 5.3 C 的“接缝”具体在哪

- **保留**：`WeaselTSF` 的 sinks、`ActivateEx`/`Deactivate`、`KeyEventSink`、`ThreadMgrEventSink`、`TextEditSink`、Composition/EditSession、`CCandidateList` 的 window owner/UIElement/生命周期逻辑（`WeaselTSF.cpp`、`Composition.cpp`、`CandidateList.cpp`）。
- **替换**：`WeaselUI` 的 `UI` facade 实现（`include/WeaselUI.h:25-67`）或其 `WeaselPanel`/`d2d` 内部；`UIStyle` 继续作为兼容输入，另加自主题数据；`style=` 通道可保留/并行，但新增 rich 字段应走版本化协议/独立消息，不直接依赖 Boost 文本归档的隐式布局。主题资产若含图片/自定义字体，要处理 TSF 所在宿主（尤其 AppContainer）的读取权限与字体授权：优先放安装目录或随 IPC 下发，而不是默认只放 `%AppData%`；自定义字体需在宿主内做私有字体加载。
- **v1 暂留**：`WeaselServer`/`RimeWithWeasel`/`WeaselIPC`/`WeaselDeployer` 以复用引擎、会话和部署；但需加 IPC 超时/看门狗/故障降级（当前阻塞式管道无请求超时，Server 卡住会阻塞宿主）。之后可把 Server 换成自研宿主/主题服务，分阶段替换。
- **不改的边界**：不尝试让 TSF 进程外化；不让候选窗成为无序 overlay；不把 UI 线程派到独立线程/进程（D2D/DComp/TSF 回调均在宿主线程，`WeaselPanel` 的 D2D 工厂是单线程）。

## 6. 关键失败模式与兼容硬点

| 失败模式/硬点 | 机制（证据） | 必须如何测试/规避 |
| --- | --- | --- |
| **TIP 崩溃拖垮宿主** | TIP 是宿主进程内代码；Weasel 安装 `_UnhandledExceptionFilter` 写 dump，但并不能阻止进程终止（`weasel/WeaselTSF/dllmain.cpp:11-58`）。候选窗与 TSF 同进程，D2D 设备丢失虽可重建（`WeaselPanel.cpp:343-351,467-475,531-549`），但更多代码在宿主内 | 用带 dump 的宿主矩阵；UI 渲染器加资源失败降级；不要引入未验证的硬件驱动/重依赖；避免在 `DllMain`/loader lock 下建 D2D（源码已有 `IsLoaderLockHeld` 检查） |
| **同步 IPC 阻塞/挂死** | TSF 按键回调内同步 `Transact`；管道 `PIPE_WAIT`、`WriteFile`/`ReadFile` 无超时；Server 全局 `g_api_mutex` 串行所有客户端（`KeyEventSink.cpp:37-38`；`PipeChannel.cpp:71-77,88-100`；`WeaselServerImpl.cpp:181-195`） | 杀/挂 Server、长部署、并发多宿主长打字；加超时、非阻塞/重试上限与降级；测“Server 慢时宿主 UI 是否仍可交互” |
| **主机差异导致按键重复/丢失** | Weasel 注释的 QQ2012/Word 2010 怪组合；`OnTestKeyDown` 实际推进引擎；仅按“最终会有 OnKeyDown”假设（`KeyEventSink.cpp:76-115`） | 测 Office、Chrome/Edge、Firefox、Notepad、Electron、终端、输入框/富文本/控件；检查是否重复送 Server、粘键、漏键、Esc/回车/退格 |
| **composition 被宿主终止/焦点切换** | 空 composition 的 `OnCompositionTerminated` 语义；CUAS 在焦点切换时提交未定文本并发 `WM_IME_ENDCOMPOSITION`；Weasel 的 abort/`EndUI` 处理（`Composition.cpp:403-437`；[CUAS][ms-cuas]） | 组字中切窗口/切文档、点别的控件、Alt+Tab、锁屏、最小化、宿主崩溃；核对待提交文本是保留、提交还是丢失 |
| **32/64/ARM 与安装** | TSF 必须加载与宿主同 bitness 的 DLL；Weasel 构建 x86/x64/ARM/ARM64 产物并安装 WOW64/ARM 副本（`WeaselTSF/xmake.lua:9-17`；`imesetup.cpp:233-303`）；安装需管理员、写入 System32 | x86 宿主、x64 宿主、ARM64 宿主（若出货）；安装/升级/卸载/语言 profile 恢复；检查 DLL 是否被加载进错误位宽 |
| **管理员/UIPI/安全桌面** | TIP 继承宿主完整性；UIPI 阻止低完整性发消息/hook/注入，但不阻止绘制；Weasel 安装到 System32 并注册 SecureMode 类别（`Register.cpp:78-88`；[UIPI][ms-uipi]）。Weasel **没有**显式的 secure-mode 分支 | 管理员 cmd/PowerShell、Task Manager、regedit、UAC 同意界面、锁屏/登录；检查候选窗是否出现/可点击/可提交；记录真实进程完整性（构造推断，非已证） |
| **Server 权限/跨会话 IPC** | 管道名只含用户名，不含 session id；DACL 允许 SYSTEM/Everyone/ALL_APP_PACKAGES，SACL 为低完整性（`weasel/include/WeaselIPC.h:178-185`；`weasel/WeaselIPCServer/SecurityAttribute.cpp:61-72`）；单实例 mutex 默认会话内；安装器以管理员启动 Server 的可能性（`weasel/output/install.nsi:43,339`），源码未见显式降权；未验证 | 标准用户、管理员安装后首次运行 vs 重启后、RDP/多会话、快速用户切换；用 Process Explorer 核对 Server/TIP 完整性；若自研 IPC，加入会话绑定与更小权限，不要照抄“Everyone + ALL_APP_PACKAGES” |
| **UWP/AppContainer** | TSF 在应用进程加载 TIP，受应用容器限制（[IME 要求][ms-ime-req]）；Weasel 用管道 ACL 放行 AppContainer，Server 桌面进程负责引擎；schema 图标在用户/共享目录查找，候选窗用 `LoadImage(LR_LOADFROMFILE)`（`RimeWithWeasel.cpp:600-621`；`WeaselPanel.cpp:59-76`） | Search、Settings、Store 等 UWP/AppContainer 应用，以及 Win11 记事本等打包应用（是否 AppContainer 需逐一看）；检查 TIP 是否加载、Server 管道是否可连、`ITfContextView::GetWnd` 是否有效、图标/主题文件能否读；**用户目录图标/主题资产在 AppContainer 中可能不可读**（[推断]）→ 资产放安装目录或走 IPC |
| **多 DPI/多屏/候选窗错位** | `GetTextExt` + `GetWnd`/`GetFocus`；Weasel 用 PMv2 线程上下文、MonitorFromRect、work area 夹取、`WM_DPICHANGED` 重算；`enhanced_position`/CUAS 特判（`Composition.cpp:159-245`；`WeaselPanel.cpp:866-933,1252-1266`） | 100/125/150/200%、混合 DPI 双屏、横竖屏、窗口跨屏、缩放改变、RDP 缩放；候选窗必须跟光标且不出屏；测试 `GetTextExt` 为 {0,0,0,0}/负坐标的宿主 |
| **触屏键盘/UILess/可访问性** | 官方要求避免被 touch keyboard 遮挡、light-dismiss 事件、UIA 约定；Weasel 该快照未检索到这些显式实现；UILess 走 BeginUIElement，应用可自绘（[IME 要求][ms-ime-req]；[UILess][ms-uiless]） | Windows 触摸键盘、Search UILess、Narrator/UIA 检查；确认 `_pbShow=false` 时无自有窗口、应用侧候选文本完整；触屏键盘不遮候选 |
| **游戏/反作弊** | Weasel 只靠 TSF key sink，不装全局键盘钩子（`WeaselTSF` 中未见 `SetWindowsHookEx`/Raw Input；仅合成 `SendInput`）；不接入 TSF 的游戏收不到输入法；反作弊/保护进程可能阻止第三方 TIP/注入（[推断]） | 全屏/无边框、DirectInput/Raw Input、Unity 游戏、反作弊场景（按用户实际目标游戏）；验证 UILess 行为、候选可见性、崩溃/封禁风险；不要承诺通用游戏兼容 |
| **部署/重载** | 部署期间 `m_disabled` 吃掉所有键的路径关闭，键穿透；会话清空/重建；样式变化要下一次同步；协议无版本协商（§3.5） | 组字中触发部署、快速连续部署、服务重启、旧/新 TSF/Server 混用、主题改后不重启是否生效；检查不丢字/不残留 composition/候选不悬挂 |

**最低兼容矩阵（P0）**：标准用户/管理员/提权安装；x64 与 x86 宿主（若支持 ARM64 则加）；Win11 26H2 `26300.9457` + 至少一个相邻 build，并做 Windows 更新回归（CHANGELOG 中 0.18 的 DComp/TSF-only 变更说明平台仍在演进）；100/125/150/200% 与混合 DPI 多屏；记事本（含 Win11 打包版）、Word/Office、Edge/Chrome、Firefox、VS Code/终端、UWP Search/Settings/Store、一个管理员应用、RDP、UAC/锁屏、触屏键盘、一个目标游戏/反作弊环境。每项至少做：普通输入、切换中英文、长词、翻页、候选窗 owned/不抢焦点/鼠标选词、组字中切焦点、部署中打字、杀 Server、锁屏恢复。

## 7. 自研需先验证的实验/调研清单

> 本节全部是后续 **[实验]** 计划；本轮未执行。

### 7.1 先做三个 PoC，而不是直接写产品

1. **P0-基线（小规模、先于实现；不承诺工期）**：在隔离 VM 快照里用固定源码构建 Weasel 0.18 + librime（含所需方案/插件），跑通“记事本/Word 可打字、候选可点、部署可切换”；记录宿主模块、候选窗 PID/TID/owner、配置目录、日志。目的：验证工具链与基线可复现；**不要动本机已安装的 Weasel/配置**（遵循工作区 AGENTS 约定，用隔离 VM/副本/独立 pipe/环境变量）。
2. **P1-接缝（C 的核心风险）**：不改 TSF 外壳，只把 `WeaselUI`/候选绘制换成一个最小自研窗口（纯色背景、文本候选、点击选择、候选窗 owned 且不抢焦点）；先不接复杂主题/动画。用固定候选数据或 librime；验证 `WeaselTSF` 是否能无修改/小改地驱动它。
3. **P2-最小 TSF（B 的可行性，可选但建议早做）**：写一个独立的最小 TIP（不接 librime，返回固定组合/提交），只实现 `ITfTextInputProcessorEx`、KeyEventSink、ThreadMgrEventSink、EditSession、CompositionSink、显示属性；在 3–5 个宿主上验证注册、按键、组字、提交、失焦。目的：得出“B 的真实工作量/风险”，不把 B 当 v1 承诺。若 P2 卡在 Word/Chrome/UWP/管理员任一项，记录具体卡点。

### 7.2 最小 TSF 客户端 PoC 范围（若做 P2）

- **必须**：COM in-proc 注册（InprocServer32/ThreadingModel/Categories/profile）、`ActivateEx`/`Deactivate`、`ITfThreadMgrEventSink`（至少 OnSetFocus）、`ITfKeyEventSink`（OnTestKeyDown/OnKeyDown/OnKeyUp/OnSetFocus）、`ITfEditSession` + `RequestEditSession`、`ITfContextComposition::StartComposition`/`EndComposition`、`ITfRange::SetText`、`ITfCompositionSink::OnCompositionTerminated`、一个 owned candidate window（先纯文本）。
- **下一轮**：inline preedit + `ITfDisplayAttributeProvider`、`ITfTextLayoutSink`、UIElement/UILess、语言栏、compartment、`ITfInputProcessorProfiles`/安装器、DPI、AppContainer、32/64 构建。
- **明确不做**：完整 librime 集成、复杂主题、外部 UI、搜索/触屏/游戏全兼容。每轮只验证一个高风险假设。

### 7.3 要观察的日志/结果（每次 PoC 记录）

- 宿主进程名/位宽/完整性/OS build；模块列表（`weasel*.dll`、`msctf.dll`、`rime.dll` 是否在预期进程）。
- 候选窗 PID/TID；owner HWND/active view；窗口样式（`NOACTIVATE`/`TOPMOST`/owned）；是否进入 UILess；`BeginUIElement` 的 `pbShow`。
- 按键调用序列：`OnTestKeyDown`/`OnKeyDown`/`OnKeyUp` 次数与 `pfEaten`；`RequestEditSession` 的 flags 与 `phrSession`（同步/异步/失败码）；`DoEditSession` 中 `ec` 是否有效。
- 文本结果：composition 内容/提交文本/光标；焦点切换/空 composition/自动上屏后是否丢字或残留；是否发生输入穿透。
- 稳定性：宿主崩溃 dump（谁触发）、候选窗残留、Server 重启、部署中打字、长打/连续翻页、锁屏恢复；性能只记录相对观察（按键到候选可见、宿主 UI 卡顿、各宿主内存/CPU），**不设未经测量的数字**。
- 可访问性/触屏：UIA tree 是否有候选、Narrator 是否可读、触摸键盘是否遮挡、light-dismiss 是否生效。

### 7.4 工具与真机/VM 分工

- **工具链**：VS2022 + Windows SDK（C++/ATL/Win32/D2D/DWrite/DComp）、xmake（Weasel 快照声明 ≥2.9.4）、CMake ≥3.25、Boost ≥1.83、NSIS；librime 的 Windows 依赖（见 `librime/README-windows.md`、`README.md`）。注意本快照 `weasel/librime`、`weasel/plum` 子模块为空、`librime/plugins` 只有框架，需先补齐再谈构建。
- **观测工具**：Process Explorer（完整性/模块/窗口）、Process Monitor（文件/注册表/管道）、Spy++（HWND owner/样式/线程）、WinDbg 或 Visual Studio 调试器（宿主内 TIP）、DbgView/Weasel 日志、Accessibility Insights（UIA）、性能记录器（WPR/ETW 可选）。这些是后续 PoC 工具，**本轮不运行**。
- **VM 适合**：安装/注册/profile、UAC/安全桌面、UWP/AppContainer、多用户/RDP、部署/回滚、崩溃 dump、功能矩阵、32/64 位兼容；用干净快照，每个实验可回滚。
- **真机适合**：真实 GPU/D2D/DComp 帧成本、混合 DPI 物理多屏、真实触屏键盘、真实游戏/反作弊、真实输入延迟与手感、长时稳定性；VM 不能替代这些结论。PoC 不得触碰用户已安装的 Weasel/真实输入法配置（隔离 VM/副本/独立实例名）。

## 8. 不确定点、审查问题与建议

**未证点（不应写进对外承诺）**：

1. “候选窗在宿主进程”是源码调用关系 + 既有报告的静态结论；本轮没有用 Spy++/Process Explorer 抓窗口线程/归属，0.18 在目标 26H2 的实际行为待 P0/P1 验证。
2. `msctf.dll`/CTF 监视器的具体会话线程、ALPC/IPC 与 TSF 崩溃恢复策略未研究；本文只使用公开的线程管理器/编辑会话行为。
3. 微软当前 IME 要求（2026-10-02 更新）与旧兼容文档对 legacy IMM32 的表述存在代际差异；在目标 build 上“旧控件到底走 TSF 还是 CUAS/其他”需按应用实测，不能由文档推断。
4. Weasel 的 UWP/Search UILess、AppContainer 下图标/主题文件访问、安全桌面、RDP、触屏键盘、UIA 均没有运行验证；源码里 `isImmersive()` 有定义但未见分支使用，安全模式只看到类别注册，不能据此宣称支持。
5. Weasel 的 `OnTestKeyDown` 副效应、空 composition 处理、合成 `VK_SELECT` 选词、CUAS workaround 是补丁式实现；它们在 Word/Chrome/Firefox/UWP 等具体版本的行为未逐一验证。
6. 同步 IPC 无超时、Server 单 `g_api_mutex`、管道 ACL `Everyone/ALL_APP_PACKAGES`、管道名不含 session id、安装器可能以管理员启动 Server 等是源码事实/静态推断；是否造成实际卡死、越权或 RDP 冲突，需实验确认。
7. 许可证：Weasel GPLv3 与 librime BSD-3 的源码声明清楚；但“哪些文件/哪些组合构成衍生作品、内部复用能否隔离”必须由法务判断，不是本调研能定的。librime 插件许可需逐项核对。
8. 性能/资源：没有测量，不能写“自研更轻/更快”。只能先确认 WARP 在每宿主进程的成本结构、同步 IPC 的阻塞属性，再用统一场景比较。

**审查者最该追问的 8 个问题**：

1. C 的“只换 `WeaselUI`”是否真的能保持 `WeaselTSF`/`CCandidateList` 的 window owner、UIElement、焦点/生命周期不变？请先看 P1 的接缝结果。
2. 主题是否必须闭源？若是，C/A 的 GPLv3 是否可接受？不能接受则 B 是另一条路线，不能用“只借鉴”掩盖复制。
3. 自研候选 UI 需要哪些 Weasel 当前没有的能力（图片、渐变、逐候选内容、动效、UIA/触屏）？哪些应由主题协议扩展，哪些应改 `CandidateInfo`/Rime 数据？
4. UWP/AppContainer 下主题资产/图标走文件还是 IPC？管理员宿主下 Server/TIP 的完整性、IPC 权限如何设计，是否要替代“Everyone + ALL_APP_PACKAGES”？
5. 是否接受 v1 输入法面维持 GPLv3 子部件、之后再换 Server/Deployer？升级/回滚时 TSF/Server 协议是否锁版本？
6. 候选窗外置的收益（统一渲染/资源集中）是否足以抵消 owner/焦点/DPI/UILess 双路径风险？若要做，是否愿意长期维护 in-proc fallback？
7. 32/64/ARM64、签名、系统目录安装、语言 profile 的维护预算是否落实？这些不是“UI 主题”工作量。
8. 失败兜底：Server 卡死/退出、部署、宿主崩溃时，用户看到的是候选消失、按键穿透还是宿主卡死？必须先定义可接受降级。

**给决策的一句话**：**v1 选 C，但把 C 当作“受控复用 Weasel 的 TSF 外壳 + 自研候选 UI/主题”的阶段性路线；用 P0/P1 验证接缝，用 P2 评估 B；在宿主矩阵证明之前，不要把“全部自研 TSF”或“外置候选窗”写成承诺。** 主题产品的核心资产应是主题模型/编译器/渲染与一致性，而不是重写 TSF；TSF 的底层原理和失败模式应成为团队的知识资产，而不是一次性的 PoC。

---

### 参考链接（外部资料）

- [TSF Architecture][ms-arch] · [Thread Manager][ms-thread] · [Text Stores][ms-text-store] · [Edit Contexts][ms-edit-context] · [Edit Sessions][ms-edit-session] · [Document Locks][ms-document-lock] · [Compositions][ms-composition] · [Text Service Registration][ms-registration]
- [ITfTextInputProcessorEx][ms-tip] · [ITfKeyEventSink][ms-key-sink] · [ITfKeystrokeMgr::AdviseKeyEventSink][ms-advise-key] · [ITfContext::RequestEditSession][ms-request-edit] · [ITfConfigureSystemKeystrokeFeed::DisableSystemKeystrokeFeed][ms-key-feed] · [ITfContextView::GetTextExt][ms-gettextext] · [ITfContextView::GetWnd][ms-getwnd]
- [ITfUIElementMgr][ms-uielement-mgr] · [BeginUIElement][ms-begin-ui] · [ITfCandidateListUIElement][ms-candidate-ui] · [ITfIntegratableCandidateListUIElement][ms-integratable] · [UILess Mode Overview][ms-uiless] · [ITfThreadMgrEx::GetActiveFlags][ms-activeflags]
- [Custom IME requirements][ms-ime-req] · [Third-party IMEs (compatibility cookbook)][ms-thirdparty] · [Transitory Extensions (archived TSF blog)][ms-transitory] · [CUAS / WM_IME_ENDCOMPOSITION (archived Microsoft Japan blog)][ms-cuas] · [Windows Integrity Mechanism Design / UIPI][ms-uipi]

[ms-arch]: https://learn.microsoft.com/en-us/windows/win32/tsf/architecture
[ms-thread]: https://learn.microsoft.com/en-us/windows/win32/tsf/thread-manager
[ms-text-store]: https://learn.microsoft.com/en-us/windows/win32/tsf/text-stores
[ms-edit-context]: https://learn.microsoft.com/en-us/windows/win32/tsf/edit-contexts
[ms-edit-session]: https://learn.microsoft.com/en-us/windows/win32/tsf/edit-sessions
[ms-document-lock]: https://learn.microsoft.com/en-us/windows/win32/tsf/document-locks
[ms-composition]: https://learn.microsoft.com/en-us/windows/win32/tsf/compositions
[ms-registration]: https://learn.microsoft.com/en-us/windows/win32/tsf/text-service-registration
[ms-tip]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nn-msctf-itftextinputprocessorex
[ms-key-sink]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nn-msctf-itfkeyeventsink
[ms-advise-key]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nf-msctf-itfkeystrokemgr-advisekeyeventsink
[ms-request-edit]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nf-msctf-itfcontext-requesteditsession
[ms-key-feed]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nf-msctf-itfconfiguresystemkeystrokefeed-disablesystemkeystrokefeed
[ms-gettextext]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nf-msctf-itfcontextview-gettextext
[ms-getwnd]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nf-msctf-itfcontextview-getwnd
[ms-uielement-mgr]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nn-msctf-itfuielementmgr
[ms-begin-ui]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nf-msctf-itfuielementmgr-beginuielement
[ms-candidate-ui]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nn-msctf-itfcandidatelistuielement
[ms-integratable]: https://learn.microsoft.com/en-us/windows/win32/api/ctffunc/nn-ctffunc-itfintegratablecandidatelistuielement
[ms-uiless]: https://learn.microsoft.com/en-us/windows/win32/tsf/uiless-mode-overview
[ms-activeflags]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nf-msctf-itfthreadmgrex-getactiveflags
[ms-ime-req]: https://learn.microsoft.com/en-us/windows/apps/develop/input/input-method-editor-requirements
[ms-thirdparty]: https://learn.microsoft.com/en-us/windows/compatibility/third-party-input-method-editors
[ms-transitory]: https://learn.microsoft.com/en-us/archive/blogs/tsfaware/transitory-extensions-or-how-to-get-full-text-store-support-in-tsf-unaware-controls
[ms-cuas]: https://learn.microsoft.com/ja-jp/archive/blogs/japan_platform_sdkwindows_sdk_support_team_blog/wmimeendcomposition
[ms-uipi]: <https://learn.microsoft.com/en-us/previous-versions/dotnet/articles/bb625963(v=msdn.10)>
[ms-display-attr]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nn-msctf-itfdisplayattributeprovider
[ms-keydown]: https://learn.microsoft.com/en-us/windows/win32/api/msctf/nf-msctf-itfkeyeventsink-onkeydown

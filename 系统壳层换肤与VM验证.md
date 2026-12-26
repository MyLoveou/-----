# 系统壳层换肤、视频动效与 VM 验证（思考稿 v0.2）

> **历史文档（v0.3 前）**：本文记录早期调研/思考；当前设计以 [设计/00-设计基线与索引](设计/00-设计基线与索引.md) 与已确认的 [设计/11-技术路线与技术栈提案](设计/11-技术路线与技术栈提案.md) 为准。本文中与 v0.3 冲突的候选、fork、壳层、跨平台等内容仅作历史参考，不再作为当前路线/承诺。

> 2026-12-26 · **仍在思考阶段，不进入实现，也不在本机做危险验证。**
> 这份补丁改掉 v0.1 的两个过早收窄：①「动态效果只做轻叠加、不碰 Explorer/开始菜单/窗口边框」；②「只在桌面画自己的窗口」。用户已明确：**视频等也算动态效果，资源管理器/开始菜单/窗口边框应该纳入考虑；这些测试必须在虚拟机里做，不在本机直接做。**
> **v0.2 新前提（优先于下文）**：第三方组件必须**开源、成熟、性能好、不易碎**；**闭源不用，易碎不用，不合格就自己实现**。所以本文里的 WindowBlinds、Start11、StartAllBack 等闭源工具即日起**退出候选，只保留为能力参照**；Windhawk 等注入/hook 方案因「易碎」降为研究参考。重排表见 [选型门槛.md](选型门槛.md)。壳层表面仍在范围内，但可选的开源路线变少了。

## 0. 先说结论

1. **收回「不做系统壳层深度换肤」的范围限制。** Explorer、任务栏、开始菜单、窗口边框/标题栏都属于要研究的表面。它们按**风险与实现方式分档**，不是一刀切排除。
2. **但「考虑」不等于「用同一套叠加层就能做」。** 一个表面上的动效/视频，通常得由**拥有那个表面的程序**来画或被它接受的内容替换。桌面上的透明叠加层画不了开始在 XAML 里的按钮，也不能可靠地在所有第三方窗口边框内放视频。
3. **成熟壳层方案确实存在，但用户新前提淘汰了其中大部分**：StartAllBack、Start11、WindowBlinds 11（+ SkinStudio）都是闭源商用，**现在不采用**（他们的官网日志/产品页仍只作能力参照）；Windhawk 呢，平台是 GPLv3 开源、成熟，但靠按进程注入/钩子，**易碎 → 不作为底座**；UltraUXThemePatcher 一类修改系统文件、作者自己警告可能黑屏/登录失败，**在「不易碎」处被淘汰**。仍可考虑的壳层开源候选主要是 **Open-Shell**（MIT，替换开始菜单）及可能的开源小工具；都不行就自己实现替代表面。
4. **视频能力要按表面列矩阵，不能许愿。** 壁纸/小组件/自己的窗口/被替换的开始菜单可能可以放视频；系统原生 Explorer、原生开始菜单、DWM 窗口边框没有公开的「自定义整窗视频皮肤」接口。**是否支持视频必须逐个实测**，不能预设。闭源皮肤工具的视频能力已与我们无关（不用它）。
5. **验证从今天起是硬门禁：所有壳层换肤、注入、系统文件修改、视频合成的试验，都只在一次性/可回滚的 Windows 虚拟机里做。** 宿主本机只保留只读盘点与文档；不在本机装测试组件、不改本机壳层、不靠「改完再恢复」。还要记录快照/回滚与测试矩阵。
6. **VM 能证明功能/安全/可回滚，不能证明真实性能与反作弊兼容。** 虚拟 GPU 与虚拟化环境不代表真机。VM 只作筛选与功能验证；最终性能与反作弊要另用可重装的独立测试设备/物理机来测——不是日常本机。

---

## 1. 把「动态效果」重新分类

之前的「动态效果」只剩指针拖尾、涟漪、浮动粒子，确实太窄。新的分类：

| 类别 | 例子 | 由谁绘制 | 候选承载 |
| --- | --- | --- | --- |
| A 轻量叠加反馈 | 指针拖尾、点击涟漪、悬浮光晕、环境粒子 | 我们自己的透明叠加层 | 自研渲染器（原生或 WebView，视上一份选型） |
| B 动态壁纸 / 长时动态背景 | 视频壁纸、GIF、WebGL/GLSL 场景、音频响应壁纸 | Wallpaper Engine / Lively / 另一个壁纸宿主 | WE/Lively 的 provider |
| C 动态/视频组件 | 小组件里的视频预览、GIF、驱动动画的场景、会呼吸的卡片 | 组件宿主或组件自己的内容 | 自营小组件宿主；或 WebView/原生视频层 |
| D 表面自身的动效 | 开始菜单打开、任务栏悬停、窗口最小化/缩放、Explorer 切换页面、右键菜单展开 | 拥有该表面的 shell 程序；要改就得换/改/挂接它 | 壳层工具 / mod / 替换开始菜单；或官方支持的动效设置 |
| E 壳层中的视频/动画皮肤 | 开始菜单背景视频、Explorer 窗口内的动态背景、窗口边框流光 | 需要壳层 provider 真的提供视频/动画接口 | 目前多属「待验证」；不能仅凭桌面叠加层实现 |
| F 系统全局的视觉滤镜/氛围 | 屏幕调色、胶片颗粒、天气覆盖等 | 合成层/叠加层/GPU shader | 需评估全屏叠加的 GPU 成本 |
| G 原生可组合的动效元素 | `.ani` 动画光标、`.wav` 事件音效、窗口强调色/明暗模式切换 | Windows 原生 | 官方主题伴生 |

**范围扩大之后的原则不变：不是所有效果都适合一个进程/一个渲染器。** 每一类先在对应表面要它自己的实现路径；不能为「统一」而把整个系统换成重宿主。

---

## 2. 壳层表面：官方能到哪，第三方能到哪

> 下表「第三方深度方案」列里出现的 WindowBlinds、StartAllBack、Start11、Windhawk 等只用于画出**能力地图与风险**。按 [选型门槛.md](选型门槛.md) 的新前提，闭源工具（WindowBlinds/StartAllBack/Start11）与注入/系统补丁类方案已被排除出候选；现行开源候选见门槛文档。

| 表面 | 谁在画 / 组成 | 官方可改（较安全） | 第三方深度方案的候选 | 视频/复杂动效的判断 |
| --- | --- | --- | --- | --- |
| **窗口边框 / 标题栏** | DWM 主绘；应用可定制自己的非客户区 | 强调色、深/浅色、圆角、背板材质（Mica/Acrylic）等；每个应用是否遵循由它自己决定 | WindowBlinds 11（全局窗口框架皮肤、SkinStudio）；`.msstyles` + UltraUXThemePatcher/SecureUxTheme | 原生 DWM 没有「第三方给所有窗口换边框视频」的公开 API。全局 shell skin engine 是否支持动画/视频，需实测 |
| **任务栏 / 通知区域 / 弹出面板** | explorer.exe 等（XAML/WinUI 组件） | 对齐、显示哪些图标、颜色/模式等有限选项 | StartAllBack、Start11、WindowBlinds（Stardock 系）、Windhawk mods | 非官方；视频任务栏要看具体 provider 是否支持 |
| **开始菜单** | Windows 11 的 `StartMenuExperienceHost`（XAML 应用） | 布局、固定项、颜色/模式等 | StartAllBack、Start11；WindowBlinds 的 Start menu skin 需配套 Start11；Open-Shell 这类替换开始菜单 | 原生开始菜单无公开视频背景 API。替换/重写开始菜单才较可能自由控制动画；仍需 provider 支持 |
| **资源管理器窗口（标签、命令栏、导航、右键菜单）** | explorer.exe 的 WinUI/XAML 与 Win32 混合 | 明暗、颜色、显示选项、文件预览等；文件夹可放 `desktop.ini` 背景图（不是可播视频） | StartAllBack、Start11、WindowBlinds、Windhawk mods、ExplorerPatcher 等 | 在文件列表后铺视频不是公开能力；可能需要替换文件管理器或侵入式皮肤引擎 |
| **上下文菜单 / 对话框 / 公共控件** | 各程序 + 系统主题 | 主题颜色/字体等，各应用自己负责 | WindowBlinds per-application skinning；`.msstyles` 主题；Windhawk mods | 同样受各程序是否用标准控件影响 |
| **锁屏 / 登录 / UAC 安全桌面** | 独立安全桌面/系统进程 | 背景、锁屏小组件等有限设置 | 不建议用普通 shell 工具碰；未纳入首轮 | 高风险，特别是改动登录/安全桌面 |

**关键结构事实：**

- 你画在桌面透明窗口上的任何东西，**不会成为** Explorer 内部某个 XAML 元素的一部分。它可以盖上去（还要对抗 z-order、点击、缩放、DWM 重绘），但那不是「真正换了壳层皮肤」，而且在 UAC/安全桌面、全屏应用、不同 DPI 下很容易坏。
- 原生 Explorer/开始菜单/边框没有发现公开的「任意主题皮肤/视频」扩展接口。[Windows 主题](https://support.microsoft.com/en-us/windows/experience/personalization/personalize-your-windows-experience-with-themes) 官方描述的可共享主题主要是背景、窗口颜色、声音、光标等；[`.theme` 文件格式](https://learn.microsoft.com/en-us/windows/win32/controls/themesfileformat-overview) 也不包含开始菜单/窗口边框的整套外观工程。
- 因此壳层深度换肤的「可集成候选」主要是**替代/重绘这些表面的成熟项目 + 注入式 mod 平台 + 系统视觉样式补丁**。它们不是普通 `ThemePack` 字段能表达的，契约、兼容性和风险都要单独一层。

---

## 3. 旧候选的能力地图与风险（闭源/易碎项已不作候选）

> 按新前提：**StartAllBack、Start11、WindowBlinds 闭源 → 不采用；Windhawk 注入易碎 → 不作为底座；UltraUXThemePatcher/SecureUxTheme 系统文件补丁 → 不采用；ExplorerPatcher 含闭源组件 → 不采用。** 此表留下是为了记住他们各能做什么、风险在哪里。真正进入候选的是 Open-Shell、自研等开源路线。

| 候选 | 能覆盖的表面 | 接入方式（设想） | 主要风险/代价 |
| --- | --- | --- | --- |
| **StartAllBack** 3.9.30（官网 2026-12-20） | 任务栏、开始菜单、Explorer 窗口、右键菜单、系统托盘等；含第三方开始菜单/任务栏样式与 UI 重着色 | 独立闭源工具；通过它的配置/可能的重启 explorer 生效；主题包可以带它的配置预设；引擎可能只能适配，不能做事务回滚 | Admin/系统级改动；每次 Windows 更新要追版本（官网页 changelog 显示 2026 年多次修复/支持 26H2）；不能只靠快照来回滚，需 VM 快照 |
| **Start11 v3** | 开始菜单布局/颜色/透明度/图标，任务栏样式与组织（Taskbar Islands 等） | 独立商业工具；主题包可提供样式/预设 | 不是任意视频背景；对 Explorer 窗口框架/全局窗口皮肤不如 WindowBlinds；需配合/测试 |
| **WindowBlinds 11 + SkinStudio** | 窗口框架、标题栏按钮、任务栏、控制按钮、开始菜单（官网注明需 Start11）、可设计皮肤、按应用皮肤 | 成熟整套皮肤系统；如果要用，应该按 provider 集成其皮肤/预设；其自定义皮肤格式与主题包格式需要映射 | 商业闭源、系统级重绘、Windows 更新兼容；是否支持视频/动态边框待核实；可能降低稳定性/增加 GPU 合成 |
| **Windhawk** | 社区 mods：任务栏、开始菜单、Explorer、顶栏等；开放、可读/mod 源码 | 以独立 mod 平台的身份做 provider；或提取某个 mod 的思路/源码做自有 provider | **按进程注入 + 函数钩子**：Windows 更新易碎；和反作弊/安全软件冲突风险高；mod 质量参差；杀软误报；要在 VM 逐版本验证 |
| **UltraUXThemePatcher / SecureUxTheme** | 解锁 `.msstyles`（第三方视觉样式）：窗口框架、按钮、部分控件 | theme pack 里带 `.msstyles`，由这个 provider 启用 | 高：作者自己警告会改 `uxtheme.dll` 等系统文件，可能黑屏/登录失败/更新失效；4.6.1 才刚支持 26H2/Insider；VM-only、必须有快照 |
| **Open-Shell / ExplorerPatcher**（开源） | 替换开始菜单 / 调整 Explorer 行为与界面 | 可作为「替换开始菜单 / 行为恢复」provider 的候选；开源可改造 | 能力与维护活跃度需核查；不保证支持任意动态主题；系统更新适配 |
| **Rainmeter / Lively / WE / 自营透明层** | 只拥有自己的区域，**不能变成**原生开始菜单/Explorer 内部皮肤 | 仍作桌面效果/壁纸 provider | 不要用它们假装「换了开始菜单」；透明覆盖层在壳层上不可靠 |

> 官方页面没有承诺这些工具支持视频开始菜单/视频边框；它们描述的是皮肤/颜色/材质/透明度/布局等。**视频壳层效果在找到具体 provider 的公开能力之前只是假设。**

### 由此产生的分层（建议）

- **安全层（基础）**：官方个人化颜色/明暗/材质、`.ani` 光标、`.wav` 音效、壁纸、自己的组件/桌宠/叠加动效。不需要注入，不走 VM 之外的风险实验。
- **深度壳层（可选高级层）**：**只有同时过「开源、成熟、性能、不易碎」门槛的实现才进入**。旧候选（WindowBlinds/Start11/StartAllBack/Windhawk/msstyles 补丁）已被门槛排除；开源路线先看 Open-Shell 这类替换，或者自研可控替代表面。任何进入的壳层 provider 都要标 Windows build、版本、是否管理员/重启；不满足就不做，不降格用闭源/易碎工具。
- **替换层**：如果要完全控制开始菜单/文件管理器的视频背景，可能得走「替换该表面」的路线（例如替换开始菜单的 provider / 自研文件管理器）——自由更大，但等于做另一个产品；在思考阶段先作为候选，不承诺。
- **核心原则**：主题包描述「想要的壳层风格/效果」+ provider 提供可实际支持的映射；没有 provider 或 build 不匹配，就降级到安全层并明说，而不是静默失败/硬套。

---

## 4. 视频能力按表面看

| 表面 | 视频/动态内容的可能性（目前判断） | 备注 |
| --- | --- | --- |
| 动态壁纸 | **成熟**：Lively 等开源壁纸宿主支持视频/GIF/Web 等 | 是视频动效最自然的落点；WE 已因闭源退出 |
| 自己的小组件、场景、桌宠、叠加层 | **可以**：原生媒体/WebView/Canvas 都能做 | 成本是视频解码/GPU/内存；默认要静音、暂停不可见、限帧 |
| 被第三方替换的开始菜单 | **可能**，取决于该 provider 是否支持背景动画；Open-Shell 或自研替换可以自己实现 | 需要验证，不按现有工具广告预设 |
| 原生开始菜单 | 未发现官方视频接口 | 除非替换或注入；不排除通过 mod 做 |
| 原生 Explorer 窗口内 | 未发现公开接口 | 替换文件管理器最自由；对标准窗口做覆盖层不可靠 |
| 全局窗口边框 | 原生没有公开的第三方视频皮肤 API；没有找到合格的开源完整皮肤候选 | 若要自研，进入 DWM/壳层 hook 高风险、可能易碎；可能先只做官方 DWM 材质，或把完整换肤留后 |
| 窗口切换/最小化/开始菜单过渡等系统动画 | 官方只有开/关「动画效果」等；跨应用自定义需要壳层改动 | 无障碍的「减少动效」应始终优先 |

结论：**「动态效果包括视频」被纳入范围，但视频的落点应按表面定；不能把所有壳层都假设成可播视频的画布。**

---

## 5. 虚拟机验证（硬门禁）

用户已明确：这些测试不在本机直接进行，要安装虚拟机来测。这一节把它变成可执行前的规则。

### 5.1 规则

- **宿主不碰**：不在本机安装壳层工具/补丁、不注入 explorer、不改开始菜单、不替换系统文件、不把「改完再恢复」当验证。本机只读研究和写文档。
- **一个干净基线**：干净的 Windows 11 虚拟机；在装任何东西前建快照 `clean`。每个测试从快照分叉/回滚，永远不在 base 上直接做破坏性试验。
- **快照命名与记录**：`clean` → `pre-<provider>-<ver>-<build>` → `after-*`；每次记录 Windows build、工具版本、配置、操作、截图、结果、恢复情况。
- **隔离**：不共享宿主目录/剪贴板/账号；用独立测试账号；需要网络时只下必要安装包。
- **测试终点**：能回滚、能卸载、能重启进入桌面；卸载/更新后不残留 explorer 崩溃、登录失败、黑屏。

### 5.2 VM 候选与要求

- **Hyper-V（Windows 11 Pro/Enterprise/Education）**：需要 SLAT 等；Windows 11 guest 建议 Gen2、Secure Boot、vTPM、≥2 vCPU、≥4 GB 内存、≥64 GB 磁盘（微软的 Windows 11 VM 要求）。[Windows 11 requirements · Virtual machine support](https://learn.microsoft.com/en-us/windows/whats-new/windows-11-requirements)
- 其他虚拟化产品（VirtualBox/VMware 等）也可作为同等候选；选择主要看快照效率、快照/链接克隆、显存/显示、网络隔离等。
- **映像**：用干净的 Windows 11 Enterprise evaluation（Microsoft Eval Center 提供 90 天评估；当前为 26H2，x64/ARM64）或自备的干净安装介质。[Windows 11 Enterprise Evaluation](https://www.microsoft.com/en-us/evalcenter/evaluate-windows-11-enterprise)
- **测试矩阵**：至少覆盖两个 Windows 11 目标 build/更新水平（一个当前目标版本，一个最近一次更新后），以及受影响的第三方 provider 版本；不要只测本机当前的版本，因为它不代表目标设备。
- **能力限制**：VM 的 GPU/显示是虚拟化的，**性能数值不可直接代表裸机**；GPU 加速的壳层特效在 VM 中可能不同。VM 适合证明功能、风险、回滚、兼容与更新破坏；最终性能与反作弊兼容要在未来可重装的独立物理测试设备上另测（不是本机）。

### 5.3 测试清单（进入验证阶段后按此执行，不是本轮）

1. **壳层基础**：资源管理器打开/导航/搜索/复制、右键菜单、任务栏、开始菜单/搜索、窗口最小化/最大化/吸附、设置/文件对话框、UAC。
2. **视觉**：多分辨率/缩放（100%、150%）、高对比度/减少动效、多显示器；检查文字可读、没有丢控件/黑块/边界闪。
3. **安装与切换**：应用主题 → 注销/重启 → 切换主题 → 卸载 → 重启；验证用户文件无损坏、配置能恢复。
4. **更新与恢复**：安装一次 Windows 累积更新后再看是否坏；强制重启；回到快照。
5. **稳定性**：explorer/StartMenuExperienceHost 是否崩溃/重启循环；`sfc /scannow` 是否一致；卸载后的残留。
6. **资源**：VM 内可做相对比较（进程数、CPU/内存趋势）；**真实 GPU/电池/延迟在物理测试设备上测**。
7. **安全冲突**：先仅做风险清单，不在本机跑；反作弊/安全软件冲突需要真实设备或官方说明，不能拿 VM 通过当结论。

### 5.4 当前状态

**VM 已按此门禁配置完成（2026-12-26 16:02 +08:00）**：Hyper-V `ThemePack-Win11-26H2`，Windows 11 专业版 26H2 build 26300.9457，4 vCPU / 8GB 静态内存 / 128GB VHDX / 1920×1080，Gen2、Secure Boot On、vTPM On，自动检查点关闭，基线检查点 **`clean`** 创建于 16:01:48。PowerShell Direct 已验证可用。

配置经过、复现脚本、已知限制（Windows 尚未激活、虚拟 GPU 不代表实机性能）与使用方法见 [vm/README.md](vm/README.md)。主机上没有做任何壳层改装试验；**还没有开始任何主题/壳层测试**。

---

## 6. 对模型与验收的影响

- `surface kind` 需要加入壳层表面：`shell.explorer`、`shell.start`、`shell.taskbar`、`shell.windowframe`、`shell.controls`（这些不是桌面浮层）。原有的 `effects` 也要能承载视频/GIF/长时动效的 `motion` 参数。
- 每个壳层组件要声明：适用 Windows build/provider 版本、是否要管理员/重启/explorer 重启、权限与恢复方式、是否仅 VM 验证。
- 验收新增：不使用本机；在 VM 快照中完成；卸载/更新/回滚后系统仍可登录；还原后 host 哈希/设置未变（可检查）。
- 「一键部署」在深度壳层上可能无法做到无感：管理员/重启/注销是正常代价；高风险的可行方案应作为可选层而非默认。

---

## 7. 仍未决

- 壳层深度路线先评估哪个？在开源且不易碎的前提下，先看 Open-Shell 这类开始菜单替换，还是自研替代表面？WindowBlinds/StartAllBack/Windhawk 等已经退出候选。
- 哪些壳层表面值得纳入第一版范围，哪些留到高级包？（资源管理器/开始菜单/窗口边框都「考虑」，不等于一次全做。）
- 这些成熟工具是否有我们需要的**配置/自动化/回滚接口**？如果没有，主题包如何与它们集成（预设导入、服务化、只读建议）？
- 视频在哪些表面真的可行（需要验证每个 provider 的能力），以及视频对 GPU/解码的代价。
- 目标 Windows build 矩阵（当前基线 26300.9457，后续测一个更新后的 build）、以及未来物理测试设备的归属。

---

## 8. 来源

- StartAllBack 官网（功能与 2026-12-20 v3.9.30 更新日志；提到 26H2 支持）— <https://www.startallback.com/>
- Stardock WindowBlinds 11（窗口框架/任务栏/控制按钮皮肤；Start menu skinning requires Start11；SkinStudio）— <https://www.stardock.com/products/windowblinds/>
- Stardock Start11（开始菜单/任务栏样式、透明度、布局）— <https://www.stardock.com/products/start11/>
- Windhawk（按进程 mod 平台，可改开始菜单/任务栏/Explorer；社区 mod）— <https://windhawk.net/>
- UltraUXThemePatcher 4.6.1（支持 26H2/Insider；明确警告系统文件改动/黑屏风险）— <https://mhoefs.eu/software_uxtheme.php>
- Microsoft：Windows 11 requirements（VM：Gen2、Secure Boot+TPM、≥4GB、≥2 vCPU、≥64GB；Client Hyper-V 需要 SLAT，Pro 及以上）— <https://learn.microsoft.com/en-us/windows/whats-new/windows-11-requirements>
- Microsoft Evaluation Center：Windows 11 Enterprise（26H2、90 天评估、x64/ARM64）— <https://www.microsoft.com/en-us/evalcenter/evaluate-windows-11-enterprise>
- Microsoft：Windows 主题包含什么、`.theme` 格式（对比壳层无公开皮肤接口）— 见 [研究分析.md](研究分析.md) §3 / §8
- Microsoft：DWM 性能注意（大面积模糊/合成成本）— <https://learn.microsoft.com/en-us/windows/win32/dwm/bestpractices-ovw>

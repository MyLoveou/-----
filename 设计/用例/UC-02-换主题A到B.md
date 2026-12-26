# UC-02 换主题 A→B

> 用例详细设计文档 · 只读设计，未实现、未构建、未实测。本文件为 UC-02 的独立详细文档；编号、优先级与验收语义以 [01 需求分析与用例](../01-需求分析与用例.md) 为准，不替代 13 的用例索引。

## 1. 文档头

| 项 | 内容 |
| --- | --- |
| UC 编号 / 名称 | **UC-02 换主题 A→B**（名称沿用 01 §5，不改） |
| 版本 / 日期 / 状态 | v1.0 评审稿 / 2026-12-26 / 只读设计；未实现、未构建、未实测 |
| 优先级与 MVP/v1 | `必-M`。MVP 可先验 input/fake 的切换；v1 覆盖四真实 provider + effects 的 A→B（V1-03；V1-02 回滚联动） |
| 所属旅程 | 12 §6 **J2**「日常换主题与全屏/锁屏」；01 §2 J2 |
| 关联 UC | UC-01（首次应用/无 A 时）、UC-03（失败自动回滚）、UC-05（手动回滚/恢复安装前）、UC-06（运行期 worker 失败）、UC-07（能力缺失/fallback）、UC-08（全屏/锁屏暂停）、UC-12（input 真实部署）、UC-14（并发/重入）、UC-15（停用/恢复安装前/卸载）、UC-16（预览→应用/desktop-trial） |
| 关联文档 | [模板与规范](00-用例详细设计模板与规范.md) · [01 需求分析与用例](../01-需求分析与用例.md) · [02 领域模型与数据契约](../02-领域模型与数据契约.md) · [03 系统架构与进程协议](../03-系统架构与进程协议.md) · [04 各表面技术方案](../04-各表面技术方案.md) · [06 落地方案与验证计划](../06-落地方案与验证计划.md) · [12 产品需求分析](../12-产品需求分析.md) · [13 用例总览与索引](../13-详细用例规格.md) |
| 文档定位 | 本用例的详细需求规格 + 行为设计；不定义字段、JSON、协议消息、类/函数或源码 |

**本稿遵循的当前口径（v0.3）**：

- **Windows-first**；动态壁纸只做桌面；`shell` 不进 v1；`effects` 是归属表面的逻辑面（不是独立 surface/provider/worker，不进 Plan routes/`disabledSurfaces`/Preview target）；`widgets.animation` v1 仅轻量过渡且默认关闭。
- 四真实 provider 为 `wallpaper.native`、`widgets.native`、`pet.native`、`input.weasel`。`input.weasel` 是可选的本产品组件（WeaselTSF/CandidateList/IPC/WeaselServer 外壳 + 自研候选 UI/主题渲染 + librime；不要求第三方预装 Weasel；不自动提权/不替换系统输入法；不改输入逻辑/词库/方案；安装/提权形态 D18/OQ-04 未定）。
- **`REQ-THEME-07` 表面锁定已后置（v1 不做）**：换主题时四个可调度表面按 B 的 Plan 整体处理；本用例**不提供**“保留 A 的某个表面/不重启该表面”的入口或承诺；后续若交付须另立契约。
- `WeaselThemePreview` 只读、复用自研候选窗渲染器、不部署、不连 WeaselServer/TSF；只用于作者 input Stage 预览，不参与 live 切换/回滚（真实 IME 应用走本用例的 ApplyTransaction）。
- `V1-03` 已含手动回滚/重启恢复：本用例只覆盖“换主题”部分；健康态手动回滚归 UC-05，重启恢复归 UC-13。Q1/Q6（首启/预置主题）、Q3（input 方案/词库）、Q4（全局关动效归属/默认）、Q5（普通用户预览）、Q8/D08（多屏）均未拍板，涉及处标注“待确认”。

## 2. 目标与成功定义

**用户目标**：A 正在使用且健康时，用户选 B 应用，整套 B 按声明生效；A 干净退出、无残留且可回滚；A 与 B 各自的用户覆盖不丢；用户能看出每个表面“生效/降级/跳过/不适用”，切换过程中不出现未声明的半套。

**成功定义（可观察）**：

- **完整成功**：B 的声明表面全部生效，首帧/健康/读回通过；`Active`=B（`enabled`）；`Previous`=A 健康快照（不同 generation 时）；`Profile` 为 B 的有效值（含 B 自己的覆盖/迁移结果）；`Baseline` 不变；A 独占 worker/窗口/子进程/自启无残留，A 包仍 pinned 可回滚；input 为生效/降级/用户停用之一；真实打字可用；重启后仍为 B（UC-13）。
- **降级成功**：B 的全部必需表面生效；仅可选表面（默认 `input`）或声明 fallback 的能力被跳过/降级，`degradation` 在结果、状态、日志可见；**不得显示为“全部成功”**；用户输入法外观与打字不受损。用户显式停用 input 是 `disabled`，不是 `degradation`。
- **失败**：B 未成为当前；回滚成功时 A 恢复且健康；B 永不写入 `Previous`；`Profile` 不提交或按事务 `pre` 恢复；`Baseline` 保留；无 B 半套/残留；用户看到原因、A 是否恢复、下一步。
- **取消**：仅 `Validating`/`Preparing` 可取消 → `Aborted`；A 不变，B 候选清理；`Profile`/`Previous` 不变；`Baseline` 保留。进入 `Committing`/`HealthChecking` 后取消不被接受，按失败补偿。
- **旧主题保留到新就绪（不变量）**：B 通过健康/读回前，A 的 generation、包、Profile 快照、外部快照与回滚路径不得销毁；A 在提交前继续可见/有效。支持双持的表面用旧代保持（blue-green）；不能双持的用受控冷切，**允许短暂可见空窗但必须如实告知，不宣称无缝/原子双持**，且旧包必须保留到 B 健康确认。

**本用例不做什么**：表面锁定（`REQ-THEME-07` 后置）；手动回滚“回到上一主题”/恢复安装前（UC-05/15）；改参数 in-place/rebuild（UC-04）；首次应用（UC-01）；导入/登记 B（UC-10）；运行期 worker 崩溃/重启/降级（UC-06）；预览隔离/desktop-trial（UC-16）；停用/卸载（UC-15）；创建/安装主题或改包（UC-09/10）；壳层/跨平台/独立 effects；安全/许可/未测性能/工期不作为本用例当前门槛。

## 3. 参与者与职责

| 参与者 | 负责 | 不负责 |
| --- | --- | --- |
| **普通用户** | 在主题库选 B 并确认应用；阅读预检/进度/结果；按提示处理降级（如启用 input）；失败后重试/查看诊断/回滚 | 不需要理解 worker/generation；不手工清理；不在 v1 做“保留 A 某表面”的操作 |
| **Supervisor** | 重校验、Plan、OpGate；冻结 A 回滚快照；协调 Prepare/Commit/健康/提交点；写 `Active`/`Previous`/`Profile`；维护 pin/GC；返回结果 | 不渲染、不转发帧/按键；不编译主题；不直接写 WeaselServer/TSF；不替用户决定降级取舍（按声明与策略） |
| **表面 worker**（wallpaper/widgets/pet） | 新代隐藏 Prepare、首帧/健康上报、提交/回滚；旧代保留至健康确认；自身清理；effects 在所属表面内生效 | 不写全局状态/Profile；不自行切换 route/降级；不控制别的表面 |
| **`input.weasel` 适配器 + 本产品 input 组件** | 探测可用性；准备新样式不覆盖旧外观；部署/重载/读回；失败恢复旧受管配置；保持打字；不启停 WeaselServer/TSF | 不是普通 worker；不自动提权/替换系统输入法；不改 librime 词库/方案；不用于预览 |
| **Theme Manager / CLI / 主题库 UI** | 经控制管道展示 B 的预检、进度、逐表面结果、降级/错误、回滚入口；发起 apply 并展示事务终态 | 不是状态所有者；不直连 worker；不并行写；不把“ack”当成功；关闭不影响主题 |
| **Windows / Explorer / 会话 / 显示** | 承载桌面；全屏/锁屏/显示拓扑/DPI/会话事件由控制面监听并广播 | 不归产品替换；不因换主题被注入或换肤；系统事件不能被 worker 各自轮询 |
| **Theme Studio / 预览（仅边界）** | 作者可从预览发起应用（UC-16），但应用仍走本用例的完整 ApplyTransaction；“从预览应用”必须重新校验 | 预览不是 live 切换；不部署真实 IME；不把预览状态当 live 提交；不参与回滚 |

## 4. 前置条件

- **当前状态**：A 已提交、`enabled` 且健康（最近首帧/健康/读回有效）；A 的 generation/包完整且被 Active/Previous/事务 pin；A 的 `Profile` 含用户覆盖；A 的外部快照可用。A 不健康或 A 包/快照损坏时**不开始 B 切换**，先按 UC-06/03 恢复 A；A 不存在时走 UC-01。
- **目标 B**：已导入主题库并通过完整性/兼容/能力预检；generation 有效且未隔离；B 的 `Profile` 已存在（含 B 自己的用户覆盖/预设）或可按 B 默认初始化；B 的迁移/失效项视图可计算；无未决的 `Profile` revision 冲突。
- **Profile 语义**：A 与 B 各自按主题隔离保存覆盖；A 的覆盖不复制/合并到 B；B 用自己的覆盖（迁移只按 02/05 针对 B 的规则进行）；A→B→A 后 A 的覆盖仍在。A/B 均有覆盖正是本用例的正常前置。
- **Baseline**：首次应用时已保存，且本用例不重采、不覆盖；若发现缺失/损坏，明说“恢复安装前”不可用，不伪造；是否允许以 A 为回滚点继续切换见 1b。
- **`Previous`**：可为空或存在；本用例的事务内回滚目标是**失败前的旧 Active=A**，不是 `PreviousState`（显式手动回滚才以 `Previous` 为目标，UC-05）。`Previous` 在提交点前不变。
- **input（可选）**：B 的 input 声明参与时——本产品组件已安装/注册/启用/版本配套/部署器可用且 Q3 有可用方案 → 部署/读回；未安装/未注册/未启用/版本不符/无 route/部署器不可用/Q3 无可用方案 → 跳过并记 `degradation`；B 的 `Profile` 显式停用 input → 按 02 的 `disabled` 语义停在/恢复到基础（基线）输入法外观，不记 `degradation`；B 显式 `required:true` 且 input 不可用或部署/读回失败 → 按必需失败走 UC-03。
- **并发/互斥**：无在途 ApplyTransaction/LiveMutation；无 layout-edit；无 `desktop-trial`（TrialHold 下 apply 被拒，作者显式应用当前试用 generation 的例外见 UC-16）；Stage 预览可存在，但与 apply 经 OpGate 串行且不被切换影响；单用户会话、主屏基线；其他屏不误改/不崩/可恢复（Q8/D08 未定）。
- **用户与入口**：普通用户可经 Theme Manager 主题库或 CLI 选 B；B 已导入不自动应用；无管理员/无 UAC（`input` 安装是独立的可选步骤，切换本身不提权）。

**前置不满足时**：B 预检失败 → 拒绝、A 不变；A 不健康 → 先恢复，不启动新事务；input 不可用 → 降级或按 required 失败；有并发写/试用/编辑 → 按 OpGate/TrialHold/EditHold 拒绝或排队；`Previous` 缺失本身不阻止 A→B（回滚点是 A 当前健康快照），`Baseline` 缺失须如实告知“恢复安装前”不可用。

## 5. 触发、入口与输入

| 入口 | 触发方式 | 入口前置检查 | 说明 |
| --- | --- | --- | --- |
| **Theme Manager 主题库** | A 当前健康时，用户选 B（某个已登记版本/generation）并点“应用”，在预检页确认（有降级/迁移时须明确看到） | A 健康、B 预检通过、无在途写/试用/编辑、当前 `Profile` revision 有效 | 普通用户主入口；预检页展示将改/将跳过/将降级及 Profile 迁移；**无“保留 A 表面”选项** |
| **CLI** | 用户/脚本显式选择 B 并 apply；命令名/参数形态由 03/06 定（本稿不定义） | 同上；结果机器可读（成功/降级/失败/中止、逐表面、退出码） | 与 Manager 同源；`MVP-AC2` 的手动回滚另属 UC-05 |
| **从 Studio 预览应用** | 作者在预览中显式点“应用”（UC-16） | 预览 generation 与当前源校验；重新走完整事务；过期则重编译或拒绝 | 不在本用例展开；成功/失败遵循本用例同一事务语义，预览不直接转正 |
| **主题库查看预览资产** | 普通用户在应用前查看包内预览（Q5 缺省） | 只读；不启动 Stage、不部署/不试穿 IME | 不是 Stage/`desktop-trial`；不构成生效证据 |

**输入/选择**：B 的版本/generation；确认应用（将降级或迁移时须显式确认）；是否启用缺失的 input 组件（独立步骤，D18/OQ-04 未定）；是否在失败后重试/查看诊断。**不提供**：保留 A 某表面/不重启某表面（表面锁定已后置）、自动覆盖 B 的 Profile 或 A 的 Profile、取消已进入提交点的切换。

**重复操作**：连点“应用”/同时两个 apply → 同一会话最多一个在途写；第二请求明确 busy、排队或合并（03 策略）；同一 B 只提交一次；第二个 Supervisor 实例只转交/聚焦；重复应用同 generation 幂等，不新增 worker/窗口/自启，且不改 `Previous`。成功后再次换到 C 是新的 ApplyTransaction，不与本事务交错。

## 6. 主成功流程

> 以下以 B 声明覆盖 `wallpaper.native`/`widgets.native`/`pet.native`，input 可用并参与、无降级为例；input 缺失/停用的分支见 §4、§8 与 4b/2b。

| 步骤 | 角色 | 系统行为 / 用户可见反馈 | 状态 / 数据结果 |
| --- | --- | --- | --- |
| 1 | 用户 → Theme Manager / CLI | 用户选 B 并确认“应用”；界面明确当前主题为 A，B 已导入（不自动应用）；若将有降级/迁移，在此看到并确认 | 无状态写入；A 仍 current；B 尚未生效 |
| 2 | Supervisor（Validating） | 取 OpGate；重校验 B 完整性/兼容/能力/`Profile` 与 A 健康；探测 input 与 effects 的减少动效条件；用用户语言列出“将改 / 将跳过（用户停用或可选缺失）/ 将降级 / Profile 迁移提示”；**不提供保留 A 表面的选项** | 预检结果；未写 `Active`/`Previous`/`Baseline`；A 仍显示；无 B worker |
| 3 | Supervisor | 冻结 A 的回滚快照：A 的 generation、有效 bindings、完整 `Profile` 快照、外部快照；计算 B 的有效 `Profile` 与迁移视图；**不覆盖 `Previous`**、不重采 `Baseline` | A 回滚数据就绪（供提交点写 Previous 与失败恢复）；`Previous` 仍是事务前值；B 未提交 |
| 4 | Supervisor → 新代 worker / 适配器 | 以 B 的新 generation 准备：为 B 需用的壁纸/组件/桌宠启动新 worker，隐藏/不抢焦点，A 继续可见；B 未声明的表面不启动；input 只准备新样式、不覆盖当前输入法外观；用户看到“正在准备 B，当前仍为 A” | B 候选 worker/Job Ready（不可见）；A 的 worker/pack/快照保留；旧输入法外观保留；不在 B Plan 的表面不起 |
| 5 | Supervisor（input 判定） | input 可用则部署/读回后纳入提交；不可用且可选 → 跳过并记 `degradation`，保持原输入法外观；用户显式停用 → 跳过并记 `disabled`；B 显式 `required:true` 且不可用 → 按必需失败转 UC-03；其他表面继续 | input 为生效/降级/停用/失败之一；原输入法外观与打字未受损 |
| 6 | Supervisor → 必需表面 / input 适配器 | 必需表面就绪后按 Plan 约定顺序提交 B（通常为壁纸 → 组件 → 桌宠；input 独立部署）；等待首帧/就绪；用户看到“B 生效中”；A 旧代/旧配置保持到 B 健康确认 | 候选表面可见/已部署，但**尚未写 `Active`/`Previous`/`Profile`**；A 仍可回退 |
| 7 | Supervisor（HealthChecking） | 核对 B worker 存活、首帧、壁纸桌面层生效、组件/桌宠可见证据、input 配置/关键资源读回；仅可选表面失败且策略允许 → 记 `degradation` 后继续；必需失败/超时/读回不符 → 转 UC-03 回滚 A | 健康通过，或进入回滚；不因 ack/退出码 0 判成功；B 未写当前态 |
| 8 | Supervisor（提交点） | 通过后按冻结顺序写：需要时写 B 的 `Profile`（新 revision、保留 B 覆盖/迁移结果）→ 写 `Previous`=A 的健康快照 → 写 `Active`=B（`enabled`、bindings、降级/停用记录）→ journal `Committed`；`Baseline` 不变 | B=current；`Previous`=A；B 的 `Profile` 生效；A 包仍 pinned；事务终态 `Committed` |
| 9 | Supervisor / worker | 提交后回收 A 独占的 worker/窗口/子进程/资源；B 未声明的表面停用并撤下；A 的包不删，保留为 `Previous`；用户看到切换完成；清理失败记未决并重试 | A 无运行中进程/窗口/自启残留；A 包仍在库中 pinned；`Previous`=A 可回滚；无重复窗口 |
| 10 | Theme Manager / CLI | 展示逐表面结果（生效/降级/跳过（用户停用）/不适用（B 未声明））、降级原因、Profile 迁移说明、下一步（继续使用/回到上一主题/查看诊断）；重启后仍为 B；输入法可继续打字 | 结果与真实状态一致；可从“回到上一主题”进入 UC-05；无 UAC；无未声明半套 |

## 7. 详细行为设计

### 7.1 状态/数据变化、`Profile` 与 `Previous` 规则

- **单事务**：A→B 是一次 `ApplyTransaction`（`apply`）。提交前 `Active`/`Previous`/`Profile` 仍为 A 的值；提交点顺序冻结为：需要时新 `Profile`（B，`revision+1`）→ 新 `Previous`（A，仅旧 Active 健康且为不同 generation 时）→ 新 `Active`（B，`enabled`，`stateEpoch+1`）→ journal `Committed`（02 §6.3、03 §5.1）。任一已写但未 `Committed` → 启动恢复/补偿按事务 `pre` 恢复旧 `Profile`/`Previous`/`Active`（旧 `Profile` 以新 revision 写回，不复活旧 revision）；**失败态永不写入 `Previous`**。
- **A 的覆盖不丢**：`Profile` 按主题隔离。B 使用 B 的 `Profile`（自己的覆盖/预设）；A 的 `Profile` 原样保留，A→B→A 后切回 A 时 A 的覆盖仍在（`V1-03`、`REQ-THEME-03`）。不把 A 的覆盖复制/合并到 B；B 的升级失效项按 02 处理并提示（`W_PROFILE_OPTION_STALE` 类警告），不静默丢弃或越界。
- **`Previous` 的含义**：A→B 成功后 `Previous`=A 的健康快照（含 A 的完整 `Profile` 值、bindings、外部快照），供 UC-05 手动回滚/往返；`Baseline` 只在首次接管前建立，本用例不重采、不覆盖。失败/取消不改变 `Previous`（或按 `pre` 恢复原值）；B 永不进入 `Previous`。**本事务回滚目标 = 失败前的旧 Active A**，不是 `PreviousState`；显式 `rollback`/`recover` 的 `Previous` 语义归 UC-05/06。
- **提交点后的清理**：B 成为 current 后，A 独占资源的清理属于提交后动作；清理失败**不回滚已提交的 B**，记 `cleanup pending/failed` 并重试/重启收敛；A 包在 `Previous` 期间被 pin，不得被 GC/卸载（02/03 pin 规则）。若 B 未声明某表面（如无桌宠），A 该表面 worker 停用/撤下，此表面为“不适用”，不是降级，更不是表面锁定。
- **v1 无表面锁定**：不建立跨主题表面保留/锁定契约；B 的四个可调度表面按 B 的 Plan 处理；用户不能用 Profile 显式停用以外的机制“让 A 某表面继续跑”。

### 7.2 组件协作、换代与时序

- **控制面**：Supervisor 解析 Plan、选择 B 的 route/绑定（含声明 fallback）；输入法无 WorkerInstance，由适配器执行；effects 随所属表面，不单独计入 Plan/worker；`WeaselThemePreview` 与本用例无关（那是作者 Stage 的只读路径）。
- **旧代保留**：支持双持的表面采用 blue-green：A 保持 Active 可见，B 新代隐藏 Prepare → Commit → 首帧/健康 → 提交点后 A 才 Stopping 并回收。不能双持的 provider 使用受控冷切（旧代 → 新代，失败重启旧代），**不宣称原子双持**；无论哪种，A 的只读包/快照保留到 B 健康，回滚不依赖重新编译/下载。
- **提交顺序**：建议/按 Plan 背景→组件→桌宠；失败回滚逆序；input 独立。短暂跨表面不一致可存在，但“部分成功”不得记为成功；提交后旧代不再接收变更（generation fence），晚到消息按旧代拒收。
- **input**：仅经 `input.weasel` 适配器做受管样式部署/读回；不停止 WeaselServer/TSF、不重启宿主应用、不打断已上屏文本；旧外观保持到新样式读回成功。部署期间可能短暂穿透/延迟，须如实呈现（不写“即时/无感”）；部署失败恢复旧配置并验证，仍失败按可选降级或必需失败处理。
- **系统事件**：全屏/锁屏/显示拓扑变化由 Supervisor 监听并广播；全屏/锁屏期间新表面可暂停/隐藏，健康检查区分“策略暂停”与“未生效”；Explorer/桌面未就绪时等待/重试挂载；会话结束/注销时不阻塞，留下 journal 供重启恢复（UC-13）。Stage 预览可与切换共存但经 OpGate 串行；`desktop-trial` 与 layout-edit 持有排他，切换被拒（除 UC-16 的显式 apply 当前试用 generation）。

### 7.3 用户反馈、界面与 CLI

- **预检**：显示当前 A → 目标 B；逐表面“将改 / 将跳过（用户停用）/ 将降级（含原因，如 input 组件未启用、动态壁纸走静态兜底）/ 不适用（B 未声明）”；显示 `Profile` 迁移/失效提示、是否将重写 B 的覆盖；**不出现**“保留 A 表面/锁定”字样。降级必须用户确认后才继续。
- **过程**：进度阶段化：“准备 B（当前仍为 A）”→“B 生效中”→“切换完成”；受控冷切时可显示短暂过渡但不承诺无缝；提交前允许取消，提交后不再显示取消；不展示虚假百分比或未测时间。失败时显示“应用未成功 → 正在恢复 A → 已恢复 A（或安全模式）”，不让用户猜是否恢复。
- **结果**：逐表面结果使用可区分的文字+图标（不止颜色）：生效/降级/已停用/不适用/失败；input 降级给“如何启用”的下一步；显示 `Profile` 迁移结果；提供“回到上一主题”（UC-05）与“恢复安装前”（UC-15）入口（按可用性）；提示重启后仍为 B（UC-13）。
- **CLI**：机器可读终态（成功/降级成功/失败已回滚/安全模式/中止）与逐表面原因、退出码；降级不与全部成功混淆；错误含表面、阶段、原因、是否已恢复/当前主题；同源数据与 Manager 一致（UI 不读日志文件自行拼状态）。
- **可访问性**：键盘可完成选择/确认/取消/重试/回滚入口；焦点可见；高对比/200% 文本下可用；减少动效时按静态呈现；不抢焦点。

### 7.4 并发、幂等、重复与旧代清理

- **OpGate**：同一会话同时最多一个 in-flight 写（事务或 LiveMutation）或 layout-edit；同时只有一个活动 PreviewSession；切换期间的 apply/rollback/profile.apply/surface.*/layout/预览更新按策略排队或明确拒绝（`E_APPLY_BUSY` 等；不在此定义码）。Stage 预览可与 apply 串行共存、继续显示自己的 generation。
- **重复点击**：一次提交；第二请求 busy/排队/合并，不产生第二套 B worker、不双写 `Previous`/`Active`、不重复写自启；第二实例转交请求。快速 B→C：C 被拒或排队，C 作为新事务在 B 完成后执行，不与 B 交错。
- **同代幂等**：再次应用同一 B generation 不新增 worker/窗口/自启，`Previous` 不变（02：同代重新启用不改 `Previous`）；A→B→A（经 UC-05 手动回滚）成功后，B 健康态成为新 `Previous`，可往返；`Baseline` 全程不变。
- **旧代清理**：提交点前 A 不得被销毁；提交后回收 A 独占 worker/Job/窗口；清理失败不影响 B current，记录并重试/重启收敛，不留下可操作/可抢焦点的 A 幽灵窗口；A 包按 `Previous` pin，直到下一次成功提交/回滚使其不再被引用才可 GC（GC 只在无 pin 时）。
- **失败/取消的并发语义**：B 失败回滚期间同一事务仍占用 OpGate，用户新 apply 被拒绝/排队；回滚结束 A 恢复后，重试 B 是新事务；`desktop-trial`/layout-edit 期间不启动切换；从预览 apply 重新校验，预览不原地转正。

### 7.5 可观测、隐私与离线

- 日志按事务/generation/表面关联：记录 B 预检结果、每表面阶段、首帧/读回证据、`Profile` 迁移警告、`Previous` 更新、A 清理结果、降级与最终终态；相同 correlation 可串起 UI/CLI/日志（REQ-OBS-01、NFR-OBS-01）。
- 不记录击键/候选/组字/剪贴板/窗口标题/屏幕内容；不复制用户词库/方案；外部快照只存引用与摘要；诊断由用户显式导出、本地、脱敏（REQ-OBS-04、NFR-PRIV-01）。
- 不写未测性能数字；切换耗时/首帧/回滚等按 06 测量计划记录环境与分布，不把单次/VM 当结论。运行态无 TCP/UDP、无遥测；Authoring Service 默认关闭且不参与切换。

## 8. 分支与异常流程

| 编号 | 条件/触发 | 检测 | 系统处理 | 用户反馈 | 最终状态 |
| --- | --- | --- | --- | --- | --- |
| **1a** | B 预检失败：包损坏/缺件、版本或能力不兼容、必需 route 无 fallback、B 的 `Profile` 非法/越界 | Validating 校验/Plan 解析 | 拒绝，不进入可见切换；不启动 B worker、不写状态 | “B 无法应用（原因）；A 未变”；给修复/换版本/换主题的下一步 | A 仍 current 健康；`Previous`/`Profile`/`Baseline` 不变；无 B 残留 |
| **1b** | A 不健康、A 包/快照缺失或损坏，或 `Baseline` 缺失/损坏 | 前置健康/完整性检查 | A 不健康 → 先按 UC-06/03 恢复，不启动 B；A 不可恢复 → 安全模式。`Baseline` 缺失 → 不伪造、明说“恢复安装前”不可用；仅在 A 回滚目标完整且用户确认时继续，否则取消 | “当前主题需先恢复/无法恢复；基线缺失，恢复安装前不可用” | 未强行切换；A 保持/恢复；安全模式或取消；`Baseline` 不被覆盖/伪造 |
| **2a** | 首选/动态能力缺失但声明了 fallback（如动态壁纸 route 不可用，计划接静态 `wallpaper.image`） | Plan 解析选中 fallback | 预检显示“将降级”；用户确认后按 fallback Prepare/Commit 并记 `degradation`；不静默丢表面 | 预检/结果明确标注降级及原因；不算全部成功 | B 以 fallback 生效；`degradation` 可见；其他必需表面成功 |
| **2b** | B 的 input 为默认 optional 且不可用（未安装/未注册/未启用/版本不符/无 route/部署器不可用；Q3 未配置方案按缺省视为不可用）；或 B 的 `Profile` 显式停用 input | 探测/Plan；`Profile` 读取 | 不可用 → 跳过并记 `degradation`，不自动安装/提权/替换，保持原输入法外观；用户停用 → 跳过 B 的 input 部署，停在/恢复到基础（基线）输入法外观，记 `disabled` 不记降级；其余表面继续 | “输入法外观未应用（原因）/已按设置停用；其他已生效；如何启用”；不算全套失败 | B 为 current（默认降级成功）；原输入法外观与打字不变；降级/停用记录可见；无自动安装/替换 |
| **2c** | B 显式 `required:true` 的 input 不可用，或 input 必需部署/读回失败 | 预检/健康读回 | 按必需失败处理：未可见提交则 `Aborted`；已部分提交则回滚到 A（UC-03）；不得降级提交 | “该主题要求输入法外观，但未成功；已恢复 A/未改 A；可安装组件或换主题” | B 不入 current/`Previous`；A 恢复/保持；`Baseline` 保留；输入法可用 |
| **3a** | B 的 `Profile` 迁移/失效项或并发修改导致 revision 冲突 | 预检/`Profile` 校验与 CAS | 失效项移除/重置默认并记警告（不静默转发）；revision 冲突 → 拒绝本次请求/提示刷新后重选，不覆盖新值；不写 A 的 Profile | “部分选项已失效/已重置（列出）；设置已变化，请刷新后重试” | A 不变；B 未提交；用户看到迁移说明后可重试；无半迁移 |
| **3b** | 用户在提交点前取消（`Validating`/`Preparing`） | 用户取消请求 | 停止/回收 B 候选与临时资源、标 `Aborted`；A 的 worker/外观保持；`Profile`/`Previous` 不变；`Baseline` 保留 | “已取消，仍为 A；未做更改”；可重试 | A 仍 current 健康；无 B 残留；无状态变化；可重试 |
| **4a** | B 必需 worker 在 Prepare/Commit 阶段失败/超时/崩溃（尚未全部提交完成；可能已有部分表面提交） | worker 错误、退出、超时、心跳失联、Commit 失败响应 | 停止 B 候选；若从未有 B 提交 → `Aborted`，A 不动；若已有部分 B 表面提交 → 转 UC-03 逆序回滚 A；不重发 commit 给新实例 | “B 未应用；A 保持/已恢复；原因：表面/阶段；可重试” | A current 健康；B 不入 `Previous`；`Baseline` 保留；无 B 半套；回滚失败 → 安全模式 |
| **4b** | B 的 input（可选）部署/读回失败，或部署中断/延迟；input 样式为 rebuild 型、仅单表面部署/读回，其他表面不重启 | 适配器回执/读回/超时 | 恢复旧受管输入法配置并重新部署/验证；仍失败且可选 → 跳过 input 并记 `degradation`，其他必需表面继续提交；不停止 WeaselServer/TSF、不重启宿主；若 required → 按必需失败（2c） | “输入法外观未更新，旧外观已恢复/保持；其他已生效；打字可用”；不显示全部成功 | 旧输入法外观与打字可用；B 为 current（降级成功）或按必需失败回滚；不产生半改输入法配置 |
| **5a** | B 部分表面已提交后，首帧/健康/读回失败（含 ack 成功但未渲染/未生效） | HealthChecking 证据核对/超时 | 停止后续提交；按 UC-03 逆序回滚已改表面到 A；input 已改则恢复旧配置+重新部署/读回；清理 B；`Previous` 不写 B；失败代隔离 | “B 未应用；已恢复 A；失败表面/阶段与下一步（重试/诊断）”；不误报成功 | A current 健康；B 不入 current/`Previous`；`Profile` 不提交或按 `pre` 恢复；`Baseline` 保留；回滚失败 → 安全模式 |
| **6a** | 提交点或持久化期间写失败、崩溃、被强杀、断电（Profile/Previous/Active 任一已写但未 `Committed`，或 `Committed` 后） | 持久化错误；启动恢复读 journal/`pre`/状态校验 | 写失败/未 `Committed` 且任一已写 → 用 `pre` 恢复旧 `Profile`/`Previous`/`Active` 并回滚 worker；`pre` 缺失/损坏 → 安全模式、不猜成功；已 `Committed` 且 `Active` 匹配 → 接受 B；失败代隔离 | 重启后“上次切换未完成，已回到 A / 进入安全模式”；`Committed` 情况为正常 B；可重试 | 无半套；失败/崩溃后状态为 A（或安全模式）；已提交则 B 有效；`Baseline` 保留；`Previous` 不指向 B（失败时） |
| **6b** | 提交成功后，A 的旧 worker/窗口/子进程清理失败或超时 | 旧代状态/Job 回收结果 | B 保持 current，不回滚、不改 `Previous`；重试/强制 Job 回收；记 `cleanup pending/failed`；A 包仍 pinned；必要时提示重启收敛；不得留可见/可操作的 A 幽灵窗 | “B 已生效；旧主题资源正在清理（未完成会继续处理）”；不显示为 B 失败 | B current 健康；A 资源最终清理或记录未决；无重复窗口/孤儿；A 包仍可回滚 |
| **7a** | 连点/同时 apply；第二 Supervisor；Stage 预览、layout-edit、`desktop-trial` 在途；快速 B→C | OpGate/单实例/TrialHold/EditHold | 至多一个在途写；第二请求 busy/排队/合并；Stage 继续自己的 generation；desktop-trial 期间 apply 被拒（作者显式应用当前试用 generation 例外，先结束试用/恢复再走事务）；layout-edit 期间拒绝；不双提交/双 worker | “已有操作进行中/当前处于预览/编辑状态”；排队结果明确；不静默丢请求 | 单一提交结果；无 B 双 worker/双写；试用/编辑不被破坏；后续 C 作为独立事务执行 |
| **8a** | A 生效后外部被改动（用户手动换壁纸/IME 外观等），与 A 已提交快照不一致 | 预检比对当前外部摘要与 A 快照 | 不做静默覆盖：显示差异，用户选择“继续切换（回滚点仍为 A 已提交外观，并明示手动改动不会被并入）”或“取消”；是否把外部改动纳入 `Previous` 留给 02/03 定；不把 B 的失败归因于用户 | “检测到你在 A 之后改过壁纸/输入法外观；继续后回滚 A 会恢复 A 的外观；是否继续？” | 用户确认才继续；取消则 A 仍 current、手动改动保留；继续则按确认的 A 快照写 `Previous`，不静默吞掉外部改动 |
| **9a** | 切换期间全屏/锁屏/会话结束/显示拓扑或 DPI 变化；或 B 声明动效但系统“减少动效”开启 | 系统事件/显示事实/系统偏好 | 全屏/锁屏：B 按策略暂停/隐藏，健康证据区分“策略暂停”与失败，不误判成功；证据无法取得则等待恢复或中止/回滚；注销/关机：有界收尾，留 journal 由 UC-13 恢复；只改主屏；减少动效：不自动播放动态壁纸/不用 `widgets.animation`，不记失败；Q4 未定处不替用户定默认 | “已暂停/等待恢复”；“已按减少动效设置呈现”；系统结束时不阻塞注销 | 恢复后继续验证并提交/回滚；不修改其他屏；不因策略暂停误报成功/失败；减少动效结果如实说明 |

## 9. 后置条件与不变量

**成功 / 降级成功**：`Active`=B、`enabled=true`；B 的必需表面与参与的可选表面按声明生效、证据通过；降级/用户停用的可选表面按声明可见（`degradation` 与 `disabled` 不混）；`Profile` 为 B 的有效值（含迁移结果）；`Previous`=A 的健康快照（不同 generation）；`Baseline` 未被重采/覆盖；A 独占 worker/窗口/子进程/自启无残留；A 包仍 pinned 可回滚；input 生效/降级/停用符合声明，真实打字可用；重启后仍为 B（UC-13）；用户看到逐表面结果与回滚/诊断入口。

**失败**：B 未成为 current，也永不进入 `Previous`；A 仍为 current 且健康（或已按 UC-03 恢复 A）；`Profile` 不提交（若已写则按 `pre` 恢复旧值，旧值以新 revision 写回）；`Previous` 保持事务前值（不被 B 覆盖）；`Baseline` 保留；B 候选 worker/窗口/临时资源清理、失败代隔离；无半套/孤儿；用户看到原因、是否已恢复 A、重试/诊断入口；回滚失败 → 安全模式（UC-03），不自动无限重试。

**取消（仅提交点前）**：A 不变且仍 current；B 候选清理；`Profile`/`Previous` 不变；`Baseline` 保留；无外部写入（B 未提交）；无 B 残留；可重新应用；取消不被当作成功，也不删除 `Baseline`。

**崩溃/断电**：提交点前 → 重启为 A（或按 `pre` 恢复旧态/安全模式），B 不成为 current/`Previous`，无半套；已 `Committed` 且 `Active` 匹配 → B 为 current、A 为 `Previous`，A 清理继续收敛；`pre` 缺失/损坏 → 安全模式；`Baseline` 保留；输入法仍可用；无孤儿；用户获知上次结果。A→B 成功后重启/再登录按 UC-13 恢复 B。

## 10. 数据/状态/外部副作用清单

| 概念（产品层） | 写入/变化时机 | 写者 → 读者 | 约束 / 不得写者 |
| --- | --- | --- | --- |
| A / B 的只读 ThemePack（generation）、A 包 pin | 切换不写包；A 在 `Previous` 期间被 pin，直到不再引用才可 GC | PackInstaller/GC（受信）→ Supervisor/worker 只读 | 不覆盖/删除在用/`Previous` 包；A/B 不因切换被重编译；v1 无 surface lock |
| `Profile`（按主题：A 与 B） | 提交点仅按需写 B（新 revision、迁移/覆盖）；A 的 Profile 保留 | Supervisor → UC-04/回滚/查询 | 唯一写者 Supervisor；不把 A 覆盖复制给 B；B 的失效项按 02 处理；worker/Manager/Studio 不写；不整包复制 |
| `Previous`（A 的健康快照） | 提交点写（不同 generation）；失败/取消不写；失败时按 `pre` 恢复旧值 | Supervisor → UC-05 手动回滚/往返 | 仅成功健康态可入；B/失败态永不写入；A 包 pin 支撑；不因回滚失败被失败态覆盖 |
| `Active`（当前主题） | 仅提交点且健康通过后替换为 B | Supervisor → Manager/CLI/重启恢复/后续 apply | 仅 Supervisor；提交前仍为 A；不得把部分 B 写成 Active；与 `Profile`/bindings/降级/停用一致 |
| `Baseline` | 本用例不写、不重采 | Supervisor（UC-01 时写）→ 恢复安装前 | 不被切换/失败/清理覆盖；缺失如实报告、不伪造 |
| 事务 journal 与 `pre`、OpGate | Validating 写一次 `pre`；各阶段更新；终态归档 | Supervisor → 回滚/启动恢复 | `pre` 只读；含旧 `Profile`/`Previous`/`Active`/外部快照；worker/Manager/CLI 不写；失败候选隔离 |
| 候选 worker/Job（A、B）与临时资源 | Prepare 创建 B 新代；提交点前 A 保留；提交后回收 A 独占 | Supervisor 创建/持有 → worker 执行 | 不在 B Plan 的表面不起；失败/取消清理 B；提交后 A 清理失败只记未决；无幽灵窗口/孤儿；effects 随所属表面 |
| input 受管配置与外部快照 | 仅输入法适配器在事务内写/恢复；旧外观保持到读回 | Supervisor 记录快照 → 适配器 → input 组件 | 不写词库/方案/非主题自定义；不停止 WeaselServer/TSF；不改无关配置；失败恢复旧配置并验证 |
| 外部壁纸（主屏；其他屏不误改）与外部外观 | 仅在提交/回滚/恢复时经受管写入；提交后由 B 生效 | Supervisor/适配器 → OS | 不删除/覆盖用户原文件；其他屏不误改；外部漂移按 8a 提示，不静默覆盖；每次写有基线/快照与读回 |
| 降级/停用记录 | 预检/Prepare/健康或 `Profile` 读取时确定；随提交/结果记录 | Supervisor → 状态/结果/日志 | `degradation` 与用户 `disabled` 不混；不把降级显示为全部成功 |
| 日志/诊断、自启/偏好 | 各阶段追加；清理/失败/恢复可查；自启不因切换重复写 | Supervisor/worker → 用户/维护者 | 不记录输入内容/窗口标题/屏幕内容；有界轮转；诊断脱敏、本地；切换不重复写自启、不修改系统级任务 |

## 11. 验收标准（GWT）

> 以下为**待执行验收**，不是实测结论；不写未测性能数字；Q1/Q3/Q4/Q8 的未定处按当前缺省/边界判定，用户拍板后先回写再调整。

- **G1（主成功，A/B 均有覆盖）** Given A 健康且 A/B 各自有用户 `Profile` 覆盖，input 可用；When 在主题库选 B 并应用；Then B 的声明表面全部生效且首帧/读回一致；B 用自己的覆盖、A 的覆盖仍保留；`Previous`=A、`Active`=B；`Baseline` 不变；A 独占 worker/窗口/自启无残留但 A 包可回滚；重启后仍为 B；结果逐表面与真实状态一致。
- **G2（input 可选缺失，不影响其他表面）** Given A 健康、B 未将 input 设为 required、本产品 input 组件未安装/未启用（或 Q3 无可用方案按缺省）；When 应用 B；Then 其他表面成功，input 跳过并记 `degradation`，整体不显示为全部成功；原输入法外观与打字不变；无自动安装/提权/替换；`Previous`=A；`Baseline` 不变。
- **G3（input 必需失败）** Given B 显式 `required:true` 的 input 不可用或部署/读回失败；When 应用 B；Then 按必需失败不得降级提交：A 保持/恢复健康，B 不入 current/`Previous`；`Profile` 不提交或按 `pre` 恢复；`Baseline` 保留；用户看到原因与下一步；若回滚也失败则安全模式。
- **G4（input 可选部署/读回失败）** Given A 健康、B 的 input 为 optional，其部署/读回失败；When 应用 B；Then 恢复旧受管输入法配置并验证，仍失败则 input 跳过并记 `degradation`，其余必需表面成功；旧输入法外观与打字可用；B 为 current 但非“全部成功”；不停止 WeaselServer/TSF、不重启宿主。
- **G5（部分提交后首帧/读回失败）** Given B 的部分表面已提交，随后壁纸/组件/桌宠首帧或 input 读回失败；When 健康检查判定失败；Then 逆序回滚已改表面到 A，A 恢复可见健康；B 不入 current/`Previous`，`Previous` 不为 B；`Profile` 不提交（或按 `pre` 恢复），`Baseline` 保留；无 B 窗口/进程残留；结果为失败 + A 已恢复 + 可重试。
- **G6（提交点崩溃）** Given A→B 在 `Profile`/`Previous`/`Active` 写入后、journal `Committed` 前被强杀（含仅 Profile 已写）；When 重启；Then 按 `pre` 恢复旧 `Profile`/`Previous`/`Active` 并回滚 worker：A 仍 current、B 不成为 current/`Previous`，无半套，`Baseline` 保留；若已 `Committed` 且 `Active` 匹配则 B 正常为 current；`pre` 缺失/损坏 → 安全模式。
- **G7（重复点击与并发）** Given 用户连点“应用 B”、另有一个并发 apply 请求且存在第二 Supervisor 实例（或 Stage 预览/desktop-trial 在途）；When 请求到达；Then 至多一个事务/一次提交、一套 B worker；其余被明确 busy/排队/拒绝或转交；不产生双 worker、双写 `Previous`/`Active`、重复自启；Stage 或试用不被破坏；最终状态单一可解释；A 清理失败不回滚已提交 B（`cleanup pending/failed` 可查）。

## 12. 关联需求与追溯

| 关联组 | 需求 ID（以 01 为准） | 在本用例的约束 |
| --- | --- | --- |
| 控制面/生命周期 | `REQ-CORE-01/03/09`、`REQ-CORE-06/07`（结果与 Manager）、`REQ-CORE-04`（运行期失败转 UC-06） | 单写/单实例；按需启停与回收；状态唯一原子持久化；结果机器可读；Manager 只是客户端 |
| 主题/Profile | `REQ-THEME-03/04/05/06` | A/B 覆盖隔离与保留；合并优先级；B 兼容/能力判定；主题库多版本/迁移 |
| 事务/回滚/幂等 | `REQ-APPLY-01/02/03/04/05/08/09/10` | 事务阶段与健康证据；必需失败回滚 A、可选降级；`Baseline` 不重采；提交点写 Previous；手动回滚由 UC-05；幂等/OpGate；失败后重试/停用由 UC-06/14 展开 |
| 输入法（可选） | `REQ-INPUT-03/04/06/07`、`REQ-INPUT-08`（可读性由 UC-12 验） | 部署/读回与失败恢复；打字独立、不中断；组件缺失降级/`required:true` 失败；可逆由 UC-15；不自动提权/替换 |
| 壁纸/组件/桌宠/effects | `REQ-WALLPAPER-01/02`、`REQ-WALLPAPER-03/04`（暂停/减少动效，UC-08）、`REQ-FX-01/02/04`、`REQ-WIDGETS-01`、`REQ-PET-01` | 动态失败走声明 fallback/静态兜底；只改主屏、其他屏不误改；effects 随所属表面、无独立 worker；减少动效不强制播放；Q4 归属/默认待定 |
| 可观测/隐私/体验 | `REQ-OBS-01/03`、`NFR-REL-01/02/03`、`NFR-PRIV-01`、`NFR-UX-01`、`NFR-PERF-02`、`NFR-OBS-01` | 失败/恢复可查；状态非旧即新；无孤儿/泄漏；不记录敏感内容；可访问与减少动效；不可见即零；可支持性 |
| 明确边界 | `REQ-THEME-07`（**后置，v1 不做**）、`REQ-FUT-01..04`、`REQ-PREVIEW-01/03/05` | 本用例不实现表面锁定；壳层/跨平台/插件不进入；预览不写 live/不部署，预览→应用须走完整事务 |

**对应 01 验收**：`V1-03`（A→B→A、B 换主题、无残留、状态单一、重启恢复；手动回滚由 UC-05、重启由 UC-13、并发由 UC-14 验）、`V1-02`（失败回滚/安全模式）、`V1-05`（能力缺失/降级）、`V1-08`（input 可选/部署/读回）、`V1-13`（Theme Manager）、`V1-11`（无残留/三出口/隐私），以及 `MVP-AC1`、`MVP-AC2`、`MVP-AC3`。**相关 06 验证**：`I-02`（A→B→A、提交点强杀）、`I-03`（故障注入）、`I-05`（回滚失败）、`I-09`（input 可选/必需）、`I-11`（input rebuild/宿主）、`I-24`（Profile/effect-first）、`I-26`（并发）、`I-28`（Baseline/恢复）、`I-31`（recover/fallback，运行期）、`I-32`（三出口×Stage 预览）、`C-04`（事务契约）、`C-07`（LiveMutation）、`E-03`（标准用户旅程）。未验证项不得写成通过。

## 13. 依赖、风险与待确认

| 编号 | 未定内容 | 本稿采用的处理（**待确认/待下游**） | 影响/回写点 |
| --- | --- | --- | --- |
| Q2 / D18 / OQ-04 | input 组件安装/注册/提权形态（独立或主安装器、默认勾选、per-user/per-machine） | 本用例切换本身不提权；缺失则按可选降级；安装形态由 04/06 与用户定 | 2b/2c 的“如何启用”文案与安装/启用入口（D18）；不自动提权/替换 |
| Q3 | 首版 input 方案/词库来源；未配置方案如何呈现 | 未配置可用方案按缺省视为不可用 → 可选降级并说明；不修改用户方案/词库；不承诺开箱即用 | 2b 的判定与文案；拍板前不得把降级写成成功 |
| Q4 | 全局关闭/减少动效的默认值、持久化、用户偏好 vs Profile、覆盖范围、与系统/预设优先级 | 尊重系统“减少动效”（既有要求）；按主题/Preset 声明；全局默认开/关、归属与优先级待 Q4，不替用户定；不把 effects 做成独立开关表面 | 2a/9a 与结果文案；数据模型先确认归属 |
| Q5 | 普通用户是否可进 Stage/desktop-trial | 仅作者用 PreviewSession/desktop-trial；普通用户看包内预览资产后应用；`desktop-trial` 非普通用户必需 | 步骤 1 入口/预览说明；若开放需补权限与验收 |
| Q8 / D08 | 多屏/混合 DPI 范围与“不误改”的验证矩阵 | 主屏基线 + 其他屏不误改/不崩/可恢复；完整多屏后置；设计不假设永远单屏 | 2a/9a、壁纸/几何/DPI 适配与 `Baseline` 每屏采集 |
| Q9 / D16 / OQ-09 | Theme Manager 托盘/自启默认/关闭与退出文案；自启默认 | 登录恢复按用户自启偏好（Supervisor 负责）；Manager 可选、关闭不影响主题；默认文案待定 | 结果/入口文案；不把 Manager 当状态所有者或必需 |
| D04 / D13 | 目标 build 动态壁纸可行性（S2）；表面达不到 v1 的范围门 | 动态不可行时按声明 fallback/静态；仍不能须用户批准修改 01，不静默删表面 | `wallpaper.*` 的 fallback 与范围；2a/结果文案 |
| D17 / OQ-15 | `WeaselThemePreview` 可行性（M2 硬门；no-go 走范围变更） | 只影响作者 input Stage 预览（UC-11）；不影响本用例的真实切换/回滚；no-go 不静默降级 | §7.2 预览边界；不得用 HTML 近似或真实部署冒充预览 |

**留给数据模型/内核（不在此定义）**：外部漂移是否/如何纳入 A 的 `Previous` 快照（02/03，8a）；提交点后清理失败的持久化记录与重试策略（02/03）；失败代隔离/保留期（02/03/06）；`Profile` 迁移字段规则（02/05）；input 部署/读回证据与恢复重试（04 §5.3/§5.6）；多屏/DPI 的几何与目标处理（04/06）；`Previous` 写入与 `recover` rollback 清空语义的边界（UC-06）。**已收口**：03 §5.2 第 3 点已由 lead 改为“按 tx.pre 恢复旧 Profile/Previous/Active，Previous 不被失败态覆盖”；本稿与 02/03 一致。

**风险**：① 用户把降级/停用误读为“半套”或失败 → 预检/结果分清 `degradation`/`disabled`/不适用，显式确认；② 不能双持的 provider 冷切出现可见空窗/闪烁 → 如实呈现、A 包保留、I-02/I-03 验证；③ 旧 A 清理失败留下幽灵窗口/进程 → 提交后清理与重试、Job 回收、I-27；④ input 部署/读回期间打字受影响 → 恢复旧配置、不宣称即时、I-11；⑤ 外部改动被静默覆盖/用户手动改动丢失 → 8a 差异确认，不静默；⑥ Q3/Q4/Q8 未定引发返工 → 保留缺省标注并回写。**门槛说明**：安全/许可审查、未测性能数字与工期均不是本用例当前设计门槛；相关要求仍按 01/06 作为 v1 验收/发布前事项，本稿不写未测数值。

## 14. 变更记录

| 版本 | 日期 | 说明 |
| --- | --- | --- |
| v1.0 评审稿 | 2026-12-26 | 初稿：按 [模板与规范](00-用例详细设计模板与规范.md) 与 01 v0.3、12 Q1–Q10、02/03/04/06 语义，把 13 的 UC-02 压缩稿扩为独立详细文档；补全 A→B 预检/快照/Prepare/首帧/读回/提交点崩溃/清理失败/旧代回收/Profile 与 Previous 规则/回滚失败→安全模式/外部漂移/系统事件与 input 部署失败分支；明确 v1 无表面锁定（`REQ-THEME-07` 后置）、effects 归表面、`WeaselThemePreview` 不参与 live；未新增/不改 REQ/UC 编号；未定义字段/协议/源码；未定项保持未定。 |

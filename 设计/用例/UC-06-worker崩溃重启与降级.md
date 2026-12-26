# UC-06 · worker 崩溃/重启/降级 — 用例详细设计

> **版本**：v1.0 评审稿 · **日期**：2026-12-26 · **状态**：只读设计稿，未实现、未构建、未运行；本文全部 GWT 均为**待执行验收**，不是实测结论。
> **优先级**：`必-M`（MVP 以 fake worker 验崩溃/挂起/崩溃循环/Supervisor 崩溃；v1 在四个真实 provider 上复验）。`REQ-CORE-04`、`REQ-APPLY-03`、`NFR-REL-01` 为 `必-M`/v1 必做。
> **所属旅程**：J5（故障 → 自动回滚 / 安全模式；主）、J2（全屏/锁屏边界）、J6（输入法不受影响）、J7（安全模式恢复）交叉（见 [12 §6](../12-产品需求分析.md)）。
> **关联 UC**：UC-01（首次应用）、UC-02（换主题）、UC-03（应用失败自动回滚）、UC-04（参数修改/LiveMutation）、UC-05（手动回滚）、UC-07（能力缺失/fallback）、UC-08（全屏/锁屏/暂停）、UC-10（打包/导入）、UC-12（输入法部署/回读）、UC-13（关闭/重启恢复）、UC-14（并发）、UC-15（停用/恢复安装前/卸载）、UC-16（预览隔离）。
> **关联文档**：[模板与规范](00-用例详细设计模板与规范.md)、[01 §5 UC-06 与 §6](../01-需求分析与用例.md)、[02 §5.2/§6.2/§6.3/§6.5/§6.6/§7.4](../02-领域模型与数据契约.md)、[03 §3.5/§3.6/§5.4/§5.5/§5.6/§5.7/§6.1/§9](../03-系统架构与进程协议.md)、[04 §1.2/§1.3/§2.7/§3.2/§4.3/§5.3/§6](../04-各表面技术方案.md)、[12 §6 J5、§10](../12-产品需求分析.md)、[13 UC-06](../13-详细用例规格.md)、[06 §5](../06-落地方案与验证计划.md)、[00 设计基线](../00-设计基线与索引.md)。

## 1. 文档定位与口径

> **数据模型 v1.0 对齐（2026-12-27）**：可选表面耗尽后由 Supervisor 发起 **LiveMutation `surface.degrade`**（仅可选 worker-backed、有 binding、非 input；`trigger∈{health,startup}`；去 binding/加 degradation/`stateEpoch+1`；Profile/Previous/generation/`transactionId`/`appliedAt`/`lastHealthyAt` 不变）；自动同 route 重启 runtime-only，**不写 Active**；必需→`recover`；`surface.setEnabled(true)` 成功清 degradation；`setEnabled(false)` 保留既有 degradation；用户显式停用任意表面不改 `Active.enabled`、不触发安全模式。详见 [14 §5](../14-数据模型详细设计.md)（U9/U18）与 [数据模型/03 章](../数据模型/03-事务预览与运行态.md)；与本稿旧句冲突处以 14 为准。
- 本文是 [01 §5 UC-06](../01-需求分析与用例.md) 的**独立详细展开**，不是 [13 用例索引](../13-详细用例规格.md) 的压缩稿；UC 编号、名称、优先级、验收仍以 01 为准，不新增/改名 UC、REQ、NFR。
- 本文只写**产品可观察行为与状态语义**，不定义字段、JSON schema、IPC 消息、类/函数/源码文件；具体名称只引用 02–04 已出现的概念（WorkerInstance、workerId/bootId、Job、ActiveState、bindings、degradations、stateEpoch、recover、Previous、Baseline、safeMode、`surface.retry`/`surface.setEnabled`、`onRuntimeFailure` 等）。
- 范围口径沿用 v0.3：Windows-first；四个真实 provider `wallpaper.native`/`widgets.native`/`pet.native`/`input.weasel`，`effects` 是归属表面的**逻辑面**、不是独立 surface/provider/worker；`input.weasel` 可选、复用 WeaselTSF 外壳 + 自研候选 UI + librime；`WeaselThemePreview` 只读、不部署；`widgets.animation` 为 v1 轻量过渡；`REQ-THEME-07` 表面锁定已后置；不写工期/人数/未测性能数字；安全/许可不作为当前门槛。
- **不把本用例写成“重启一切”**：`input` 不是 Supervisor 启停的 worker，`WeaselServer`/TSF 不属于任何 worker Job；Supervisor 在运行期故障中**不重启、不停用、不重启输入法服务**。安全模式必须保住输入法与 Explorer。
- **不定义数值契约**：退避/重试上限/心跳/超时/崩溃循环窗口沿用 02/03 的**初始基线**（见 §7.2），并明确“由 06 实测校准”；本文不新增数字、不把初始基线当实测性能结论。

## 2. 目标与成功定义

### 2.1 目标

运行中的某个 worker 意外退出、无响应/挂起、超时、反复崩溃，或 Supervisor 自身崩溃时：

- **单表面故障不扩散**：只有出问题的表面受影响；其他表面 worker 与输入法继续正常；不把整套主题停掉/重启。
- **有界、可恢复**：先用同一 route/同一 generation 的有界退避自愈；重试预算耗尽、崩溃循环或 route 明确不可用时停止自动拉起；必需表面由 Supervisor 按 `policy.onRuntimeFailure` 发起 `recover`（同代下一 route 的 fallback，或回滚到 Previous/Baseline），仍失败进入安全模式；可选表面只停止/降级。
- **可操作、可见**：用户从 Theme Manager/CLI 看到哪一表面失败/重试中/已恢复/降级/失败、原因与下一步；可对失败/降级表面做同 route 重试或停用；安全模式有可读说明与重试/恢复入口。
- **无孤儿、无无限重启**：worker 及其子进程（含 mpv）都在 Supervisor 持有的 Job 内并被回收；Supervisor 崩溃后 Job 关闭即回收；重启清理残留；不产生重复 worker/窗口/Job；不无限重启/刷爆日志。
- **重启/降级后状态正确**：fallback 成功后重启按新 bindings 信任、不判损坏、不回滚到失败 route；未提交的恢复不算成功；输入法始终可打字。

### 2.2 成功是什么（分情形）

| 情形 | 可判定的成功结果 |
| --- | --- |
| 单次崩溃/挂起/瞬时失败 | 该表面在有限次退避内以**同 route/同 generation** 恢复并健康/读回；其他表面 worker 与输入未受影响；无整主题事务重跑；无重复 worker/窗口/孤儿；状态与 UI/CLI 一致 |
| 必需表面重试耗尽/崩溃循环/route 不可用 | 停止自动拉起并保留诊断；Supervisor 按 `onRuntimeFailure`：`fallback` 在同 generation 换下一 route 并读回；或 `rollback` 回 Previous/Baseline；成功后用户看到“已降级/已恢复”；失败态不入 Previous |
| 可选表面失败 | 有限重试后只停该 worker、记 `degradation`；其他表面与输入继续；不触发整主题回滚/安全模式；用户可重试或停用 |
| Supervisor 崩溃/被杀 | Job 回收全部 worker 与 mpv；已部署输入法仍可打字；重启清理残留、从最后提交恢复；未提交事务不算成功；不触碰 WeaselServer/TSF/无关进程；无孤儿 |
| 全部恢复失败 | `safeMode`：停非必需 worker、壁纸回静态/基线、组件/桌宠不显示、输入法照常可用、Explorer 可用；保留诊断与重试/恢复入口；不无限自动重试；失败态不入 Previous；Baseline 保留 |

### 2.3 本用例不做什么

- 不修复 worker 自身缺陷；不做恶意 worker 的 OS 级隔离（worker 是普通用户令牌、非 OS 沙箱，见 ASM-05/REQ-SEC-05）。
- 不做 theme apply 失败/新代 Prepare/首帧失败的自动回滚（UC-03）；不做用户主动回滚（UC-05）；不做正常关闭/退出/重启/登录恢复的全程（UC-13；仅 Supervisor 崩溃这一支与本用例交叉）。
- 不做 LiveMutation（改参数/rebuild/retry/setEnabled）本身的失败语义（UC-04）；只在其涉及 worker 崩溃时说明边界。
- 不重新下载/编译/换 generation 来“修” worker；fallback 是**同 generation 的下一 route**，rollback 是回 Previous/Baseline；`recover` 不产生新 generation。
- 不重启、不停用、不修改 WeaselServer/TSF/宿主应用来修复输入法；不把 input 当 worker；不自动替换用户输入法。
- 不把 `effects` 当独立 worker/表面；不为其启停/重启。
- 不定义错误码、日志字段、IPC、退避具体数值/窗口；不写未测性能/恢复耗时数字；不把“重启中”或 ack 当成功。

## 3. 参与者与职责

| 参与者 | 负责 | 不负责/边界 |
| --- | --- | --- |
| **普通用户** | 无需手工修复（系统自动恢复）；需要时从 Theme Manager/CLI 查看状态、点“重试”或“停用该表面”；在安全模式按提示重试/恢复；继续正常打字 | 不需要理解 worker、Job、generation、backoff；不能指定 route/进程/路径；不通过重启输入法服务“修复” |
| **Supervisor（含健康监视/WorkerSupervisor/恢复编排）** | 检测退出/EOF/心跳缺失/超时/错误；归因到表面；记录退出码/阶段/generation/错误；有界退避重启同槽；预算耗尽/循环时停止自动拉起；发起 `recover` ApplyTransaction（fallback/rollback）；维护 Active 的 bindings/degradations/stateEpoch/transactionId/lastHealthyAt/safeMode；提供 retry/停用入口；收尸/回收 Job；重启后从最后提交恢复 | 不渲染；不转发帧/按键/指针；不自行重启/停用 WeaselServer/TSF/宿主；不直接控制 mpv（经 worker/Job）；不无限重试；不把失败目标当成功 |
| **失败 worker 及其 Job 子进程（含 mpv）** | 运行中上报心跳/健康/首帧/错误；失败后退出；与子进程同属 Supervisor 持有的 Job；被回收 | 不自行切 route/降级/重建；不自建 Job、不 BREAKAWAY/detached；不写 Profile/Active；不启停输入法服务；不读取无关文件/网络 |
| **其他表面 worker** | 继续正常服务；在 `recover` fallback/rollback 时不被无关重启；被回滚到 Previous/Baseline 时才按目标切换 | 不被失败表面拖垮；不因其他表面故障被自动重启/重配 |
| **`input.weasel` 适配器 / 输入法组件 / WeaselServer / TSF / 宿主** | 已部署样式本地生效；输入法自身可用性由输入法组件/系统负责；Supervisor 只更新 input 状态/降级提示 | **不是 Supervisor 启停的 worker**；不进任何 worker Job；Supervisor 不重启/停用/替换；输入法异常不等同于桌面 worker 故障；不阻止打字、不阻塞桌面 |
| **Theme Manager（运行态 UI）** | 显示逐表面状态（运行/暂停/降级/失败/重试中/不适用）、最后错误、provider/版本/能力摘要；重试/停用入口；安全模式说明与恢复入口；读回状态与 CLI 同源 | 不是状态所有者；不直连 worker、不写 Profile/Active、不自行重启/切 route；不在时不阻塞自动恢复；关闭/退出不影响主题 |
| **CLI** | 查询状态/错误；同 route 重试/停用；人类摘要 + 机器可读结果（成功/降级/失败、逐表面原因、退出码） | 不绕过 Supervisor；不指定任意 route/路径；不写状态；不定义字段/协议 |
| **Supervisor 启动恢复（02/03）/UC-13** | 清理上次残留 worker（按登记 workerId/PID；绝不碰 WeaselServer/TSF/无关进程）；读 Active/Previous/Profile/Baseline/journal/ops；未提交事务按 pre 补偿；fallback 已提交按新 bindings 信任；`enabled=false` 不拉起动态层；按 Active 拉起 live worker 并读回 | 不重放 Profile；不把未提交当成功；不重新下载/编译；不恢复已结束的预览；不自动重复故障恢复直到策略允许 |
| **Windows/Explorer/会话/Job** | 进程退出/Job 通知、Job `KILL_ON_JOB_CLOSE` 回收、系统事件（全屏/锁屏/注销/显示）；Explorer 重挂归壁纸 worker 本地/重启 | 不承担主题状态；不归 Supervisor 管理输入法服务 |
| **UC-14 并发** | OpGate 串行、排队/拒绝、用户重试/停用与自动 recover 不交错 | 不在本用例重复设计队列/锁 |

## 4. 前置条件

**稳态（主路径）**

- live 主题已提交且健康（Active 有效、worker 有健康/读回证据）；Supervisor 健康并在运行；当前无未完成 ApplyTransaction / rollback / LiveMutation / layout-edit / desktop-trial（若存在，按 §7.5 边界处理）。
- 当前 `generation`、Plan、bindings 可读；`policy.onRuntimeFailure` 已由编译产物/Plan 确定（`rollback` 默认 或 `fallback`）；fallback route 列表/能力在编译/应用时已解析；运行期不临时改策略。
- 其他表面与输入法正常；Supervisor 能写状态/日志、能创建 Job/管道/新 worker；有权限回收自己拥有的进程（普通用户）。
- 故障可在稳态、暂停态（全屏/锁屏）或已提交后的运行期发生；**在 Prepare/Commit/Rollback 等事务阶段发生** → 归 UC-03（见 §7.5），不向新实例盲发旧 commit；在 LiveMutation 在途发生 → 归 UC-04。
- Baseline 存在且可读（至少要在需要回滚到 Baseline/安全模式兜底时可用）；Previous 可能为空（此时 recover rollback 回 Baseline）。
- 可控的时间/资源基线：心跳/首帧/操作超时、退避与重试上限按 02/03 初始基线（§7.2）；实测校准前不新增硬数字。

**`input`（可选表面）各状态**

- 不是 Supervisor 启停的 WorkerInstance；无 worker 槽、无 Job、无退避重启。
- 本产品 input 组件未安装/未注册/未启用/版本不符/无可用 route/部署器不可用 → 只显示 input 的 degradation/不可用原因；不阻断桌面、其他表面或安全模式；不自动安装/提权/替换系统输入法。
- 用户显式停用 input → `disabled`（不是 degradation）；不由本用例重新启用；`surface.setEnabled(input,false)` 是 UC-04/UC-12 的适配器动作（恢复受管外观/部署/读回），不是停 WeaselServer。
- 输入法服务/宿主异常（如 WeaselServer 不可用、TSF 故障）→ Supervisor 只更新 input 状态/降级提示；**不重启、不停用、不替换**输入法服务；不触发桌面 worker 的 recover/安全模式。用户输入受输入法组件自身/系统恢复路径影响；可经 UC-12/UC-07 重试部署/恢复，但不在本用例里由 Supervisor 重启服务。
- 正在组字/连续打字：任何恢复/清理都不得丢失已上屏文本、不得重启宿主应用或使输入法长时间不可用；输入法的部署/读回延迟见 UC-04/UC-12。

**策略/能力前置**

- 必需表面：主题/Plan 声明 `required:true` 的表面（如壁纸/组件/宠物按主题声明；input 默认 optional，可由主题显式 required）。
- `policy.onRuntimeFailure`：`fallback` 仅在：策略允许 **且** 同 generation 存在可满足的下一 route（按 Plan 顺序、能力可满足、素材齐全）时可用；否则按 rollback 语义；`rollback`（默认）回 Previous（无则 Baseline）；无可用目标/仍失败 → 安全模式。
- 可选表面（Plan 中 `required:false`，如默认 input）：运行期失败只停/降级，不进入 `recover` fallback/rollback，不触发安全模式（**数据模型 U9 已定**；见 14 §5 与数据模型 03 章）。`effects` 不是可调度表面/不适用；`input` 的不可用/降级在 apply/validate 与 disabled 路径处理，不适用 `surface.degrade`。
- 用户手动重试仅能“同 route 重试”（`surface.retry`）；需要换 route 只能由 Supervisor 发起 `recover`，用户不能指定 route；用户停用走 `surface.setEnabled`。
- 正在 `recover`/`surface.retry`/其他写操作中：新请求按 OpGate/UC-14 排队或拒绝；不交错。

**前置不满足时**

- 故障发生在 ApplyTransaction 的 Prepare/Commit/Rollback/HealthChecking 中 → 不按本用例稳态恢复；按 UC-03 失败/补偿；`recover` 只用于“已提交后的运行期健康失败”。
- 故障发生在 LiveMutation 中 → 按 UC-04 op 失败/回滚；不发起 recover。
- Supervisor 已崩溃/不在 → 无人检测/恢复；等重启（按用户自启偏好/手动启动）后按 §6.5/UC-13 从最后提交恢复；输入法仍可用。若自启关闭，动态层不会自动回来；明确告知。
- `policy.onRuntimeFailure` 缺失/未知 → 按 02 的 `rollback` 默认；不猜 fallback route；若无 Previous/Baseline 或回滚失败 → 安全模式。
- 目标 route/能力/素材不满足 → 不选该 route；无可用 fallback → 转 rollback；不半切换、不让 worker 自行选 route。
- 当前处于安全模式 → 不自动重启失败表面；用户重试/新 apply/恢复安装前等按恢复入口；是否自动重试由 02/03/06 明确（§13），本稿不无限循环。

## 5. 触发、入口与输入

| 触发/入口 | 来源/动作 | 输入/信号 | 前置与检测 | 用户可见反馈 |
| --- | --- | --- | --- | --- |
| 进程退出/崩溃 | 系统 Job/进程退出通知、管道 EOF、异常退出码 | 退出码、最后错误、generation/route、worker/Job 身份 | 已提交后的稳态；归因到单个 surface | 该表面状态变“失败/重启中”；其他表面/输入继续；不要求用户操作 |
| 挂起/无响应 | 心跳缺失、`health` 超时、首帧/操作超时、控制线程/渲染卡死 | 连续健康缺失/超时、最后心跳、错误/帧龄等可得证据；按 02/03 初始基线（2s×3 等） | 进程仍存活也算不健康；超时后由 Job 终止回收再退避 | 该表面“重启中”；不永久停在“重启中”；其他表面/输入不受影响 |
| 运行期 `error` 事件/健康降级 | worker 主动上报 Active 后运行时错误/降级；或检测到渲染异常而心跳正常 | 错误码/阶段/原因；generation/route | 仅该表面；不因单次可恢复错误立即整套回退（先按预算重启同 route） | 原因可读；状态/日志标注；必要时进入 recover |
| 崩溃循环/预算耗尽 | 窗口内多次失败、重试次数达上限、route 明确不可用 | 退出码/错误、重试次数、时间窗、阶段 | 停止自动拉起，保留诊断；按表面必需/可选与 policy 进入 recover 或停/降级 | “该表面已停止自动重试”；提供重试/停用；必需表面显示正在恢复/已回退/安全模式 |
| 用户手动“重试” | Theme Manager/CLI → `surface.retry` | 目标表面；同 route；不指定任意 route/配置 | 表面失败/降级且可重试；无在途写；有界；不重跑已成功表面 | “正在重试该表面”；仅该表面变；成功清除降级；失败仍可停用/查看诊断 |
| 用户手动“停用该表面” | Theme Manager/CLI → `surface.setEnabled(false)` | 目标表面；用户显式；不是系统降级 | 走 LiveMutation/OpGate；input 走适配器恢复受管外观（不是停服务）；有在途写时按 UC-14 | “已停用该表面”；其他表面保持；disabled 与 degradation 分开显示；可再启用（按当前主题重建/读回） |
| 用户查状态 | Theme Manager/CLI `status`/诊断 | 只读；逐表面状态、最后错误、provider/版本/能力 | 不占 OpGate 写；可与恢复并行 | 与 CLI/实际进程一致；可解释哪层/哪阶段/原因/恢复没有/下一步 |
| Supervisor 崩溃/被杀 | 外部强杀/崩溃/断电；系统关闭会话 | Job 通知/句柄关闭；重启后的状态 | Job 回收；重启按最后提交恢复；未提交事务不算成功；输入法继续可用 | 重启后说明当前恢复状态/降级/安全模式；用户可查诊断；不要求用户理解进程 |
| 系统事件（全屏/锁屏/暂停/显示/注销） | UC-08/13 事件 | 暂停原因集合、显示变化、会话注销 | 暂停态故障仍检测/恢复并保持暂停；显示变化可能引发故障→本用例；输入不受影响 | 恢复后按暂停/隐藏语义；不抢焦点；不因误判长期停错 |

**输入约束**

- 检测/归因只看控制面低频信号（退出/EOF/心跳/首帧/健康/操作响应/error/指标）；不逐帧/逐键/逐指针跨 IPC。
- 不把输入法服务退出当 worker 失败；不把无关进程当本产品 worker；只处理本产品登记/拥有的 worker 与 Job。
- 用户不能指定“换到哪条 route / 重启哪个进程 / 写哪个文件”；`recover` 的目标/route 由 Supervisor 按 Plan/policy 解析。
- 重试/停用是显式写操作：走 LiveMutation/OpGate；与自动恢复/其他写互斥；不并行发多个 `surface.retry`。

## 6. 主成功流程

### 6.1 流程 A：稳态单次崩溃/挂起 → 同 route 有界重启恢复

> 适用于任何 Supervisor 管理的 worker（wallpaper/widgets/pet）；`input` 不适用（§6.3/§7.4）。故障发生在已提交后的稳态/暂停态。

| 步骤 | 角色 | 行为/反馈 | 状态/数据 |
| --- | --- | --- | --- |
| 1 | Supervisor（健康监视） | 经进程退出/Job 通知、管道 EOF、`health` 连续缺失（初始基线 2s×3）、首帧/操作超时或 `error` 事件检测到故障；归因到单个 surface/worker；记录退出码/最后错误/阶段/generation/route/是否崩溃循环；其他表面与输入**不触碰**；UI 该表面显示“失败/重启中”，其他照常 | 仅该 surface 标 failed/retrying；其他 worker/输入状态不变；不触发整主题停机；不建 ApplyTransaction、不换 generation |
| 2 | Supervisor | 判断是否在预算内（未达重试上限/非崩溃循环/route 未判不可用）；生成/推进退避（02/03 初始基线：1s→2s→4s…≤30s、最多 5 次；**初始值，06 实测校准**）；等待期间不占 OpGate 做写；不重启其他 worker；暂停原因保留 | 该 worker `Failed→Backoff→Starting`（同 worker 槽、新 bootId/新 Job/新管道/一次性凭据；同 generation/route/configDigest）；`restartCount` 递增；其他表面不受影响；状态/日志记录 |
| 3 | Supervisor + worker | 到点后用**同 route、同 generation、同配置**重新拉起该 worker：握手 → `prepare` → `commit` → 首帧/读回 → health；若仍处于全屏/锁屏等暂停原因，commit 后保持暂停（不抢焦点、不提前显示）；只恢复该表面 | 不创建新 theme transaction；不重新解析/切换其他表面；不写 Profile/Previous；Active 的 generation/bindings/Profile 不变；新 worker 就绪/读回；旧 Job 已回收；无重复实例 |
| 4 | Supervisor | 恢复成功：清除该表面失败/重试标记；记录健康与恢复结果（最后健康时间等按 02/03 现有写模型）；其他表面未重启；UI/CLI 显示“已恢复”；若是手动 `surface.retry` 入口，走 LiveMutation（成功恢复 binding/清除 degradation/stateEpoch+1，见 §6.4），自动退避不是用户 op | 当前 generation 仍为已提交代；表面健康；无整主题事务；无重复 worker/窗口；日志可解释 |
| 5 | 用户 | 看到该表面“已恢复”，无需操作；继续使用；若再次失败，重新进入有界流程；不无限尝试 | 用户可查原因/最后错误；后续失败按预算/崩溃循环处理（不因单次成功就无限重置——重置条件待 02/06，§13） |

### 6.2 流程 B：必需表面不可恢复 → Supervisor `recover`（fallback → rollback → 安全模式）

> 仅对 `required:true` 的表面；由 `policy.onRuntimeFailure`（`fallback`/`rollback`）决定；`worker` 不得自切 route；`recover` 是新的 ApplyTransaction（入 OpGate，不与其他写交错）。

| 步骤 | 角色 | 行为/反馈 | 状态/数据 |
| --- | --- | --- | --- |
| 1 | Supervisor | 触发条件：同 route 重试耗尽/崩溃循环/route 明确不可用/错误表明该 route 无法恢复。停止自动拉起，保留诊断；判定该 surface 必需，进入恢复决策；其他表面与输入继续；UI 显示“正在恢复/降级中”并给原因；不把该表面或整套主题标成成功 | 该 surface failed；不再自动 spawn；无无限重试；OpGate 串行；决策按已编译 policy，不临时改 |
| 2 | Supervisor | 取 OpGate，发起 `kind:"recover"` ApplyTransaction：按 02 写 journal/pre（旧 Active/Previous/Profile/外部快照），校验目标 route/能力/素材；fallback 优先（若 policy=fallback 且存在可用下一 route）；否则进入 rollback 路径（步骤 6）；准备失败/无可用 route 直接转 rollback | `recover` 事务 Validating→Preparing；当前 failed 表面仍可解释；其他表面不重启；Profile/Previous 暂不改 |
| 3 | Supervisor + 目标 route worker | **fallback**：在**同一 generation** 内按 Plan 顺序选择下一条可满足的 route（如 `wallpaper.video`/`wallpaper.gif` → 静态 `wallpaper.image`；其他表面以 Plan 实际声明为准；无下一 route 则无 fallback）；为受影响表面准备/启动新 worker（必要时仅该表面重建）；`prepare`→`commit`→首帧/读回→health；**不换 generation、不换主题、不重跑其他表面**；当前失败表面在切换前仍保持可解释；不自动套用到可选表面 | 同 generation 新 route/binding；目标 worker 就绪；其他表面未重启；无新 generation/Plan；Profile/Previous 未变 |
| 4 | Supervisor | fallback 健康/读回通过 → **提交点**：只更新该 surface 的 `Active`：bindings（routeId/providerId/providerVersion/capabilityVersions/configDigest）、`degradations`、`stateEpoch+1`、`transactionId=recover txId`、`lastHealthyAt`；`profileRevision`/`resolvedProfileDigest` 不变（Profile 未变）；generation 不变；**Previous 不动、失败态不冻结为 Previous**；journal `Committed`；清理失败 route 的 worker/Job/临时资源（失败代隔离，之后按规则保留/隔离；不写 Previous）；UI/CLI 显示“已切换为静态壁纸（降级）/已降级”，说明哪条 route 不可用、现在用哪条；重启后按新 bindings 信任 | Active 新 binding/degradation/epoch/txId/lastHealthyAt；Profile/Previous/generation 未变；失败 route 不成为 Previous；无失败 worker/孤儿残留；**fallback 成功是合法提交，重启不判损坏、不回滚** |
| 5 | 用户 | 看到降级结果与原因（如“动态壁纸无法播放，已改用静态图”）；可继续使用；不需要理解 route 术语；如不满意可手动回上一主题/恢复安装前（UC-05）或重新应用（UC-02），这些是用户动作，不是本自动流程 | 降级已记录并可查；后续用户动作按各自 UC；Previous/Profile 按当时规则 |
| 6 | Supervisor | **rollback 路径**（policy=rollback，或无 fallback/fallback 失败/失败 route 不可用）：以 `recover` 事务回滚到 `Previous`（无 Previous 则 Baseline）：准备/恢复目标 generation/bindings/Profile 快照/外部快照；失败代隔离；健康/读回通过 → 提交 `Active=目标`；按 02 **清空 Previous**（与手动回滚不同：不把被取代的失败 B 冻结为 Previous）；Baseline 保留；恢复过程中输入法可用 | `recover` rollback 成功：Active=Previous/Baseline 目标；失败代隔离/隔离表；Previous 清空；失败态不入 Previous；Profile 若需恢复以新 revision 写回（按 02）；Baseline 不丢；其他表面按目标恢复；输入可打字 |
| 7 | Supervisor | rollback 也失败/无可用目标（无 Previous 且 Baseline 不可用/损坏）/读回仍失败 → **安全模式** `safeMode=true`：停非必需 worker；壁纸回静态安全层/基线；组件/桌宠不显示；**输入法与 Explorer 保持可用**；不自动无限重试；写安全态/诊断（失败代隔离、Previous 按规则不指向失败态；Baseline 保留）；提供重试/恢复入口 | `Active.safeMode=true`；无失败态作为成功 current/Previous；非必需 worker 停；壁纸静态/基线；组件/桌宠隐藏；输入可用；诊断保留；可重试/新 apply 重置（按 02/03） |
| 8 | Theme Manager/CLI | 报告结果：哪表面/哪 route/哪阶段失败、已 fallback 到哪/已回滚到哪（Previous/Baseline）/进入安全模式、当前可用功能与后续（重试、停用、恢复上一主题/安装前、重新应用、查看诊断）；不显示“全部成功”；与日志/实际状态一致 | 用户可操作；结果可审计；重启行为与提交状态一致 |

### 6.3 流程 C：可选表面失败 → 有限重试后停止/降级（不进入 recover）

| 步骤 | 角色 | 行为/反馈 | 状态/数据 |
| --- | --- | --- | --- |
| 1 | Supervisor | 检测到可选表面（Plan `required:false`；如默认 input——但 input 特例见 §7.4）worker 失败/挂起/循环；先按常规同 route 有界退避尝试（不新建事务、不换 generation）；其他表面与输入继续；不触发整套回滚 | 仅该表面 failed/retrying；其他不受影响；无 `recover`；无安全模式 |
| 2 | Supervisor | 预算耗尽/崩溃循环/明确不可用 → 停止自动拉起该 worker；由 Supervisor 发起 LiveMutation **`surface.degrade`**（`trigger:"health"`/`"startup"`）：去 binding、加 `degradation`（表面、原因、route 等）、`stateEpoch+1`；Profile/Previous/generation/transactionId/lastHealthyAt 不变；其他表面保持；不进入 `recover` fallback/rollback，不触发安全模式；失败 worker/Job 回收；可选表面不自动尝试 fallback | 该表面停止、degradation 可见；Active binding 按 02 规则处理（disabled/degradation 区分；不把系统 degradation 当用户 disabled）；其他表面正常；Profile/Previous/generation 不变 |
| 3 | 用户 | 看到“某可选表面已降级停止”的原因；可“重试”（同 route，`surface.retry`）或“停用”（`surface.setEnabled`，把用户禁用与系统降级分开显示）；不需要操作也可继续用其他表面；不被迫接受安全模式 | 结果不标为全部成功；用户可选择；后续按 §6.4；重试成功可恢复 binding/清除 degradation（LiveMutation） |

### 6.4 流程 D：用户对失败/降级表面重试或停用

| 步骤 | 角色 | 行为/反馈 | 状态/数据 |
| --- | --- | --- | --- |
| 1 | 用户 + Theme Manager/CLI | 在失败/降级/安全模式的表面卡片上点“重试”或“停用该表面”；看到会话写门禁（若自动恢复/另一写进行中则说明忙/稍后）；不提供“指定 route/路径/进程”的入口 | 选项明确；“重试”仅同 route；“停用”仅该表面；不重跑成功表面 |
| 2 | Supervisor | **重试**：`surface.retry` LiveMutation；校验表面状态/binding/同 route 可用；OpGate；op 预日志；同 route 有界重试（不换 route、不重建整个主题）；成功恢复 binding、清除对应 degradation、`stateEpoch+1`（按 02）；失败保持失败/降级；若需要换 route → 不由此入口完成，由 Supervisor 的 `recover` 负责（仅必需表面/策略允许） | 仅该表面；无整主题事务；成功才更新 Active；失败 Profile 不变；不无限重试；不并行多个重试 |
| 3 | Supervisor | **停用**：`surface.setEnabled(false)` LiveMutation（走 OpGate）；`Profile.disabledSurfaces`/`Active.disabledSurfaces` 加该表面、移除对应 binding；只停该表面 worker；成功才提交 Profile/Active；失败保持原状态/原外观；**input 特例**：不是停 worker，而是适配器恢复主题应用前受管输入法外观（或 Baseline）并部署/读回，成功后 disabled + 移除 binding；失败保持禁用/旧外观并报错，不阻断打字 | 该表面 disabled（用户禁用，不记 degradation）；其他表面保持；Profile/Active 一致；无残留 worker（input 除外，其服务不动）；可再按当前主题启用（重建/读回） |
| 4 | 用户 | 看到“已停用该表面/已重试并恢复/仍失败可查看诊断”；其他表面正常；输入法可打字；安全模式下可继续使用输入法/桌面 | 用户显式选择与系统 degradation 可区分；结果可审计；不谎报恢复成功 |

### 6.5 流程 E：Supervisor 自身崩溃/被杀 → Job 回收、重启从最后提交恢复

| 步骤 | 角色 | 行为/反馈 | 状态/数据 |
| --- | --- | --- | --- |
| 1 | 系统/Job | Supervisor 进程死亡/被强杀/崩溃/断电 → 其持有的每个 worker Job 句柄关闭；`KILL_ON_JOB_CLOSE` 使 worker 及其子进程（mpv 等）整树退出；不产生孤儿；**WeaselServer/TSF/宿主不属于 worker Job，保持运行；已部署的输入法样式由 input 组件本地加载，继续可打字** | 全部 live worker/mpv 退出；输入法仍可用；无孤儿；Supervisor 不在、无状态写者；已生效输入法不依赖 Supervisor 存活 |
| 2 | 用户/系统 | 用户可继续打字；动态主题层缺席（直到重启）；若自启开启且会话重新启动/登录，Supervisor 按用户自启偏好启动；自启关闭则需手动启动（UC-13/Q9）；Theme Manager 可稍后连上读状态 | 不阻塞登录/Explorer/输入法；不自动启动第二 Supervisor；无重复自启 |
| 3 | Supervisor（重启） | 取会话互斥；清理上次遗留：先确认 Job 已杀 worker；再按登记的 workerId/PID 校验并终止本产品拥有的残留 worker（**绝不触碰 WeaselServer/TSF 或无关进程**）；读 ActiveState/PreviousState/Profile/Baseline/journal/`state\ops`/quarantine | 无残留/无重复 worker；状态读入；不误杀；不重放 Profile；输入法未触碰 |
| 4 | Supervisor（启动恢复） | 按 02/03 与 UC-13：未到 `Committed` 的 ApplyTransaction 不算成功（Validating/Preparing→清理/Aborted；Committing/HealthChecking/RollingBack→按 pre 补偿）；若 Profile/Previous/Active 被该事务写过 → 用 `tx.pre` 恢复旧 Profile/Previous/Active 并回滚已切 worker；未提交 LiveMutation 用 `state\ops` pre 回滚（不重放 Profile）；未提交 `recover` 不算成功；**fallback 已成功提交**（`Active.transactionId=recover txId`、新 bindings）→ 按新 bindings 信任，不判损坏、不回滚；安全模式/隔离状态保留；`enabled=false` 不拉起动态层；`disabledSurfaces` 不启动；按 UC-13 重算 ResolvedBinding（必需能力缺失先尝试 Previous→Baseline，有记录地回退；是否写 Active 只按 02/03 的 `recover` 规则，不在启动时直接改）；按 Active 拉起 live worker → prepare→commit→首帧/读回→health；拉起失败才按本用例有界重试→recover→安全模式 | 状态为最后已提交（或按 pre 补偿后的旧态）/安全模式；目标/未提交不算成功；失败态不入 Previous；Previous/Baseline 按 02 保留；当前恢复结果与上次正常/降级/回滚一致；启动对齐不是新事务 |
| 5 | Supervisor/UI | 拉起 worker 若失败 → 进入本用例的稳态故障流程（有界重启→recover→安全模式），不无限重试、不把失败当成功；报告 degraded/failed/安全模式；Theme Manager 按偏好启动并读回；无孤儿；输入法不受影响 | 当前 generation 按最后已提交/合法 fallback；无半套；重启后状态可解释；用户看到恢复结果/下一步 |

## 7. 详细行为设计

### 7.1 检测、归因与状态模型

**检测信号（按 02/03）**

- 进程退出/Job 通知（即时）、管道 EOF、`health` 连续缺失（初始基线 2s 间隔 ×3）、`firstFrame`/操作超时、无对应请求的 `error` 事件、崩溃循环判定。
- 进程仍存活但控制线程卡死/不响应健康请求，也算不健康；渲染线程卡死但心跳正常者，靠首帧/帧龄/错误识别，并在降级/状态里如实标注，不能因“心跳正常”就报健康。
- 系统事件（全屏/锁屏/显示变化/Explorer 重启）可能引发 worker 自愈/退出；最终仍由本用例的健康检测/重启处理（UC-08 负责暂停语义，不替代恢复）。

**归因**

- 故障只归因到对应 surface/worker（wallpaper/widgets/pet）；不把单表面错误扩散为整套主题失败；不影响输入法状态（输入法异常另计）。
- 记录：表面、worker/Job、generation、route、阶段（handshake/prepare/commit/firstFrame/runtime 等）、退出码、最后错误、是否在途事务、重试次数、时间、correlation。用户摘要与原始诊断同源；错误使用 02 码表，不新增同义码。
- 迟到/重复的旧 worker（旧 bootId/generation）事件不得污染新 worker 状态/计数；旧代/乱序消息按 02/03 拒绝；同一故障不双计（请求失败走响应，异步故障走 error，03 §3.6）。

**状态与转换（产品层，不定义字段）**

- worker：`Starting → Idle → Preparing → Ready → Active ↔ Paused → Stopping → Stopped`；失败 `Failed → Backoff → Starting`（预算内）或 `Failed`（耗尽/循环）→ `Stopping`；重试保留同一 worker 槽（新 bootId/Job/管道，同 generation/config），不复用已 `Stopped` 的 workerId 作为“旧实例”运行（02 的生命周期语义）。
- 表面可见状态：运行/暂停/降级/失败/重试中/不适用；`degradation` 与 `disabled` 分开；安全模式是整体状态，不是某个表面“成功”。
- 健康：逐表面以首帧/读回/health 证据为准；健康监视按低频心跳/事件，不逐帧；health 不是“看起来进程在”就算成功。
- 在途事务/op：事务期间 worker 崩溃 → UC-03/04 的失败语义；稳态恢复不重发旧 commit、不继续已失败事务的后续步骤；`recover` 自身在途崩溃见 §7.5/§8-4c。

### 7.2 有界重启、退避与崩溃循环

**同 route 恢复（默认第一步）**

- 先做同 route、同 generation、同配置的有界退避重启；不换 route、不换 generation、不建 ApplyTransaction、不重跑整套主题；只重启该 worker，其他 worker 不动；输入法不受影响。
- 技术路径：复用同一 worker 槽，按 02/03 的 `Starting`/`Backoff` 语义，新 `bootId`、新 Job/管道/一次性凭据，同 generation/config；`prepare→commit→首帧/读回→health`；在途的旧代/旧 Job 先回收，避免新旧并存造成重复窗口。
- 暂停态：若全屏/锁屏等原因仍在，重启后仍应保持暂停/隐藏（不抢焦点、不提前显示）；暂停不改变已提交 generation；不因重启解除暂停（UC-08）。
- 输入法不是 worker：不进入该退避循环；不因桌面 worker 重启而重启/重部署输入法（除非用户另行改样式，UC-04/12）。

**退避/上限/循环（02/03 初始基线，06 校准）**

- 初始退避：1s→2s→4s→…≤30s；最多 5 次自动重试；`restartCount` 每次 Starting 递增；耗尽时 `E_WORKER_BACKOFF_EXHAUSTED` 语义。**这些是 02/03 当前初始基线，不是实测性能结论；最终值/窗口由 02/03/06 配置与实测校准**（§13）。
- 崩溃循环：窗口内反复失败/达上限/明确 route 不可用 → 停止自动拉起，标 `Failed` 并保留诊断；不无限拉起、不刷爆日志（日志/重启计数有界）；必需表面进入 `recover`；可选表面停止/降级（§6.3）。
- 重置/恢复计数：以一次稳定健康运行、新 generation、或用户显式重试/重新应用等条件重置，具体窗口/阈值由 02/03/06 定；**不得因单次成功就无限重试**；也不因一次失败永久卡死（用户可显式重试/新 apply）。
- 崩溃循环中的用户动作：可停用该表面/重试；停用/重试走 UC-04 的 LiveMutation 与 OpGate，不与自动重启并发；自动恢复在途时按忙/拒绝；用户不操作时，自动恢复按 policy 继续到终态（fallback/rollback/安全模式），不无限等待用户。
- 退避期间不做状态写（除必要的 worker 生命周期/健康记录）；不占 OpGate 等待退避；其他写仍可进行（但涉及同表面/事务的按互斥处理）；如果其他写改变了主题/配置，旧退避任务不得用旧值恢复（校验 generation/config 后再启动；版本不符则放弃旧重试，按当前状态重新评估）。

**资源/清理**

- Job 由 Supervisor 创建并持有；worker 及其子进程（mpv）加入同一 Job，不得自建 Job/BREAKAWAY/detached；Supervisor 关闭/崩溃即回收整组；重启/失败清理时先回收旧 Job，再起新 worker，避免重复进程/窗口。
- 不以“关窗口”代替终止；不误杀 WeaselServer/TSF/无关进程；不向安全桌面/UAC 注入。
- 不做无上限的重启/日志；不因无意义的轮询/定时器增加常驻成本；恢复期间不可见的表面不持续渲染/唤醒（NFR-PERF-02）。

### 7.3 `recover` 策略、fallback、rollback 与安全模式

**何时进入 `recover`**

- 仅当：必需表面（主题/Plan `required:true`）且同 route 自动重启已耗尽/崩溃循环/route 明确不可用/错误表明无法恢复；普通瞬时崩溃先走同 route 有界重启，不立即整套回滚。
- `onRuntimeFailure=rollback`（默认）或 `fallback` 来自已编译 Plan；运行期不临时改；worker 不得自切 route；若 `fallback` 无可用下一 route 或 fallback 仍失败 → 转 `rollback`；`rollback` 无 Previous → Baseline；仍失败/无目标 → 安全模式。
- `recover` 是 ApplyTransaction（`kind:"recover"`），入 OpGate；按 02/03 写 journal/pre、按流程执行、以健康/读回为提交依据；不与其他写交错；`recover` 失败/中断按 §7.5/§8。

**`fallback`（同 generation 下一 route）**

- 仅 policy=fallback 且同 generation 有下一可满足 route（按 Plan 顺序与能力；例：`wallpaper.video`/`wallpaper.gif` → `wallpaper.image` 静态；其他表面以 Plan 实际声明为准）。不换 generation、不新编译、不换主题；只重建该 surface 的目标 route worker（其他表面不重启）；同代下一 route 的配置/素材/绑定按 Plan/02 解析。
- 过程：Prepare → Commit → 首帧/读回 → Health；失败的路由不视为成功；不把失败 route 的 worker 留在可见/可回退状态（回收/隔离）；不半切换。
- 成功提交：只更新该 surface 的 **bindings**（routeId/providerId/providerVersion/capabilityVersions/configDigest）、**degradations**（记录降级/原因）、**stateEpoch+1**、**transactionId=recover txId**、**lastHealthyAt**；`profileRevision`/`resolvedProfileDigest` 不变（Profile 未变）；**Previous 不动**；**generation 不变**；失败态永不冻结为 Previous；journal `Committed`。用户可见“已降级为静态/已切换 route”；CLI/日志同源。
- 重启/强杀后：按新 bindings 信任并恢复（不把静态 fallback 判成损坏、不回滚到失败的 video/gif）；Previous 仍为之前成功态；不因旧 journal/pre 重做旧失败 route。`06 I-31` 必须覆盖“fallback 成功→强杀→重启不判损坏/不误回滚”。
- fallback 失败/无 route：不得半套；回收目标候选；按 `rollback` 路径继续（同一 `recover` 事务或按 02/03 的状态机转 rollback；实现按 02/03），失败代隔离；仍失败/无目标 → 安全模式。

**`rollback`（recover 的 rollback 路径：默认或 fallback 失败后）**

- 目标：`PreviousState`（无则 `Baseline`）；按 02/03 恢复目标 generation/bindings/Profile 快照/外部快照；`Active=target`；**失败代隔离**；**Previous 清空**（`recover` rollback 的规则，与手动回滚相反：不把失败/被取代 B 写成 Previous，也不保留旧的 Previous 作为可回滚目标）；Baseline 保留；失败态永不入 Previous；输入法可用。
- 目标 Profile/外部快照的恢复与 revision：按 02 回滚规则（Profile 旧值以新 revision 写回、不复活旧 revision；外部按恢复/快照规则）；被隔离的失败代不参与自动选择/不被当作成功；保留诊断供查。
- rollback 的失败/补偿：失败代隔离不删 Baseline/不删快照引用；若回滚目标准备/健康失败 → 不能把目标当成功；转安全模式；输入法保持可用；安全模式写 `safeMode`；`Previous` 按失败规则不指向失败态。
- 用户感知：这是系统自动回退（“已恢复到上一主题/安装前”），不是用户点“回到上一主题”；不承诺手动回滚的可往返（Previous 已清空）；之后用户可重新应用/手动回滚（若快照仍可用，按 UC-05 入口/校验）。

**安全模式（safeMode）**

- 触发：recover fallback/rollback 仍失败/无可用目标/无法恢复（含必需表面持续失败、目标/外部不可恢复）；按 02/03 `Active.safeMode=true`。
- 行为：停用非必需 worker；壁纸回静态安全层/基线；组件/桌宠不显示；**输入法与 Explorer 保持可用**；不自动无限重试（停止自动拉起，不再循环）；保留失败诊断、失败代隔离、Baseline；Previous 不指向失败/隔离态（按 recover 规则清空）；不把失败态标成 success。
- 出口：用户可重试/重新应用（新 apply 可重置，按 02/03）/恢复安装前（UC-15/05）；安全模式的具体持久化字段、退出条件、允许操作由 02/03/06 定；本稿只冻结“可解释、可恢复、不无限重试、输入可用、无黑屏/透明拦截”。
- 注意：安全模式不是“系统坏了/主题没了”的最终态；用户看到的是“壁纸回静态、组件/桌宠已停、输入法可继续用”；错误要说清原因与下一步。

### 7.4 可选表面、`input` 特例、用户操作与状态语义

**可选表面**

- Plan `required:false` 的表面：故障先走有界同 route 重启；仍失败/循环/不可用 → 停止自动拉起、只停该表面并记 `degradation`；不进入 `recover` fallback/rollback、不触发安全模式、不重跑其他表面；不把此项当“全部成功”；用户可同 route 重试/停用。是否尝试声明 fallback/是否允许可选 recover 见 §13-待确认（本稿按 lead 口径：不自动）。
- 可选失败不等于用户禁用：`degradation` 系统原因；`disabled` 用户显式；两者可并存但分开记录/展示；用户停用后不应继续自动重启。
- 可选表面失败不改变其他表面/输入；不触发 `stateEpoch` 以外的无关写；不重写 Profile/generation/Previous。
- 输入法不是可选 worker 的普通情形：见下。

**`input` 特例（不是 worker）**

- Supervisor 不启停 WeaselServer/TSF；不把 WeaselServer 退出当归自己 worker 失败；不重启输入法服务来“修复主题”；不自动停用用户输入法/替换；不在逐键路径上。
- 输入法不可用/组件未安装/未启用/版本不符/无 route：只影响 input 表面状态/降级提示；桌面/其他表面/安全模式不因此阻塞；按 UC-07/REQ-INPUT-06 的 degradation；不自动安装/提权/替换系统输入法。
- 输入法样式部署/读回失败（例如运行时输入法组件/TSF 异常）：不属于本用例的 worker 退避/recover；按 UC-12/UC-04 恢复旧受管配置/重新部署/验证；仍失败 → 停 input 主题外观管理并降级（不阻塞打字/桌面）；Supervisor 只更新 input 状态/提示；不启停服务、不重启宿主。
- 用户停用 input：`surface.setEnabled(input,false)` 由适配器恢复主题应用前受管输入法外观/Baseline 并部署/读回，成功才 `disabledSurfaces` 加 input、移除 binding；不是停 worker；不阻断打字；失败保持原状态/旧外观并报错；不是本用例自动安全模式的一部分。
- 输入法始终是安全模式的“必保可用项”：安全模式、recover、重启清理、fallback/rollback 均不得停止/重启 WeaselServer/TSF 或阻塞输入；已部署样式不依赖 Supervisor。
- 输入可用性/降级的用户反馈与 CLI 状态：见 §7.6。

**用户操作（重试/停用/安全模式恢复）**

- **重试**：`surface.retry` 是 LiveMutation（同 route）；只有该表面；成功恢复 binding/清除 degradation/`stateEpoch+1`；失败保持；不重跑已成功表面；不换 route；不无限；有界次数/重复点击按 UC-04。需要换 route → 由 Supervisor `recover`（必需表面/策略）；用户不能指定 route。安全模式下是否允许重试/以何入口，按 02/03/06 定（本稿要求有明确入口/说明）。
- **停用**：`surface.setEnabled(false)` 是 LiveMutation；只停该表面 worker（input 走恢复受管外观，不是停输入法服务）；`Profile/Active.disabledSurfaces` 与 binding 一致；成功才提交；失败保持原状态/原外观；`disabled` 不是 `degradation`；之后可再启用（重建/读回，按当前主题）；对“必需表面”的用户显式停用：本稿按用户显式选择记录为 disabled、其余保持；它是否影响整体“成功/降级”展示、是否需二次确认，待 02/03/06 与 lead 明确（§13）。
- **安全模式的恢复**：用户可重试/重新应用（新 apply 重置）/恢复安装前；安全模式不自动无限重试；恢复入口与结果必须可读；安全模式与 Theme Manager 不在时也能在启动后读到；输入法可用。
- **用户不操作**：自动恢复按 policy 走到终态（同 route 恢复 / fallback / rollback / 安全模式），不因等待用户而无限重试；不把未操作当“成功”。
- **并发**：自动退避/`recover`/`surface.retry`/`surface.setEnabled` 都经 OpGate/状态校验；用户动作与自动恢复冲突时，按 UC-14 拒绝/排队/合并；不得出现两个恢复并行、重复 worker、双写 Active。停用/重试的失败不污染 Active/Profile（成功才提交，effect-first）。
- **用户动作不应被用于“修复数据损坏”**：Profile/Active/Previous 损坏按 02/03 安全恢复/隔离；不通过重试掩盖状态错误。

### 7.5 Supervisor 崩溃、事务/恢复在途与 UC 边界

**Supervisor 崩溃后的恢复（崩溃这一支；正常关闭/重启/登录见 UC-13）**

- Job 句柄随进程关闭 → `KILL_ON_JOB_CLOSE` 杀掉 worker 与子进程（mpv 等）；这是回收的**唯一保证路径**；Supervisor 不依赖 worker 自己退出。
- 输入法不在任何 worker Job：已部署样式继续工作；输入不依赖 Supervisor 存活；重启不得触碰 WeaselServer/TSF/宿主/无关进程。
- 重启（按自启/手动）后：取会话互斥 → 清理已登记的本产品残留 worker（绝不动输入法/无关进程）→ 读状态/日志/ops/journals → 应用 02/03 的恢复规则 → 按 Active 拉起 worker 并读回 → 报告 degraded/失败/安全模式 → 按偏好启动 Theme Manager。
- **未提交不算成功**：未到 `Committed` 的 ApplyTransaction 按 pre 恢复或 Aborted（UC-13 正常恢复规则同样适用；`recover` 未提交不算成功）；未提交 LiveMutation 按 ops pre 回滚（不重放 Profile）；`uninstall` 续跑等不在本用例展开。
- **fallback 已提交是合法成功**：`TransactionId=recover txId` + 新 bindings/degradations 的已提交态 → 重启信任、不判损坏、不回滚到失败 route；`I-31` 必测。
- **安全模式**：若上次已 `safeMode`，重启保持安全态，不自动无限拉起失败表面；说明并给恢复入口；是否自动尝试恢复由 02/03/06 定（本稿不写死，但不得无限）。
- **未提交的 recover 中断**（Supervisor 在 recover 过程中崩溃/断电）：未到 `Committed` 不算成功；重启按 pre/已提交态恢复（可能回到失败前的已提交态或安全态）；失败代不得被提升为成功/Previous；是否自动重新 recover 由启动恢复策略决定，避免死循环；若无法安全恢复 → 安全模式。**本轮只冻结“不得视为成功/不得提升失败代/不半套”，具体启动恢复顺序与 `recover` pre 语义待 02/03/06 确认**（§13）。
- **Supervisor 崩溃时正在 ApplyTransaction / LiveMutation / rollback**：按 02/03 的 pre/ops 恢复（分别归 UC-03/UC-04/UC-05 的崩溃规则）；不按本用例的稳态退避/recover 处理；不向新实例盲发旧 commit；启动恢复不重放 Profile；Previous 不被失败态污染；输入仍可用。
- **启动对齐 vs 运行期恢复**：重启/登录时按 UC-13 校验包、重算 ResolvedBinding（设备/DPI/能力可能已变）；必需能力缺失先尝试 Previous→Baseline（有记录），可选缺失→degradation；这是启动对齐，不是新 ApplyTransaction，是否写 Active 只按 02/03 的 `recover` 规则；若拉起/健康失败才进入本用例的有界重启→`recover`→安全模式。不把“启动时改用可用 route”当成运行期 fallback 偷写 Active。
- **autostart 关闭**：重启/登录不会自动拉起 Supervisor（按用户偏好），输入法仍可用、动态层不在；用户手动启动后按最后提交恢复；需要明确告知（D16/Q9，UC-13）。
- **Supervisor 崩溃 vs 正常退出**：正常 `app.exit` 是有界收尾（停 worker、保留 Active/Profile、关自启按用户意图，UC-13）；本用例只处理非正常崩溃/被杀/断电后的回收与恢复，不把正常关闭当故障做 recover。

**与其他 UC 的边界**

| 场景 | 归属 | 说明 |
| --- | --- | --- |
| 应用 B 的 Prepare/首帧/读回/提交失败 | UC-03 | 目标是尚未成功的新 B；自动补偿回 A；B 永不成为 current/Previous；不是 `recover`，失败代不入 Previous；回滚也失败 → 安全模式 |
| 已提交后运行期必需表面健康失败 | **本用例**（`recover`） | fallback 同代下一 route；rollback 回 Previous/Baseline 并清 Previous；失败 → 安全模式 |
| 用户当前健康时主动回上一主题/恢复安装前 | UC-05 | 手动 rollback 成功把 B 冻结为 Previous（可往返）、不清旧成功；与 `recover` rollback 清 Previous 不同；`recover` fallback 不动 Previous |
| 参数/rebuild/LiveMutation 失败或其中 worker 崩溃 | UC-04 | op 预日志/pre 回滚旧值/旧配置；Profile 不写；不进入 `recover`；不换 generation |
| 稳态 worker 崩溃/挂起/超时/循环 | **本用例** | 同 route 有界重启；耗尽 → recover/可选停降级；Job 回收；无孤儿 |
| 关闭 Theme Manager / 退出主题包 / 注销 / 重启 / 断电 | UC-13 | 正常生命周期与启动恢复；本用例只覆盖 Supervisor 崩溃/被杀这一支及启动恢复中与故障相关的语义；不重复 UC-13 全程 |
| disable / restore-baseline / uninstall | UC-15 | 三出口；disable 保留 OS 持久外观/Profile/generation/Previous/Baseline，不还原 baseline；恢复安装前/卸载先处理 Stage；本用例不代替 |
| 预览 worker 崩溃/WeaselThemePreview 失败/desktop-trial 恢复 | UC-16 | 只影响预览、保留上一好预览、live 不受影响；本用例不把预览故障算作 live worker 故障，也不在 desktop-trial 中执行 live `recover`（TrialHold 拒绝 live 写） |
| Stage 预览与 live 恢复 | 03/16 | Stage 可继续；live 的 recover 按 OpGate 串行；不改变 Stage generation；不因 recover 结束 Stage（仅 restore-baseline/uninstall 先结束 Stage） |
| 系统全屏/锁屏/暂停/显示变化 | UC-08 | 事件与暂停归 UC-08；暂停态 worker 崩溃仍由本用例处理，但恢复后保持暂停；不抢焦点 |

**desktop-trial 期间 live worker 故障**：TrialHold 拒绝 live 写（含 `recover`）；预览会话按其恢复点/失败隔离（UC-16）处理；trial 结束/崩溃恢复 live 时若发现 live worker 已失败，再按本用例/UC-06 评估（或安全模式）；不绕过 TrialHold、不在试用中并发 recover，也不打断试用。具体顺序待 03/06 明确（§13）。

### 7.6 用户反馈、界面/CLI、可观测与隐私

**用户可见状态（Theme Manager / CLI）**

- 逐表面状态：运行/暂停/降级/失败/重试中/不适用；最后错误（用户语言：哪表面、发生了什么、现在恢复到哪/是否还可重试）；provider 版本/能力摘要（可展开，不要求普通用户理解）。
- 恢复过程：“正在重启该表面（第 n 次）/自动重试中”“已自动恢复”“已切换为静态壁纸（降级）/已回退到上一主题/安装前”“已进入安全模式：壁纸已回静态、组件/桌宠已停、输入法可继续用”；不把重试中显示为“正常”；不把降级显示为“全部成功”；不只靠颜色。
- 入口：对失败/降级表面“重试”（同 route）、“停用该表面”；安全模式“重试/重新应用/恢复安装前（按可用性）/查看诊断”；不提供指定 route/路径/进程的技术入口给普通用户。
- 不要求用户翻日志：非开发者能回答“哪层坏了、现在怎么办”；可展开诊断给维护者；错误用用户语言 + 下一步；CLI 人类摘要 + 机器可读结果/退出码（成功/降级/失败、逐表面原因、最后错误、当前状态），成功/降级/失败不混淆。
- 可访问性（NFR-UX-01）：状态/进度可被读屏/键盘访问，不只靠颜色，焦点可见；文本随系统放大；尊重减少动效；错误提示有下一步；高对比度下可读。

**可观测/隐私**

- 记录：表面/worker/Job、generation/route、阶段、退出码、最后错误、重试次数/退避状态、检测信号（退出/EOF/心跳缺失/超时/首帧/错误）、`recover` 的 target/选择理由/结果、Active 的 bindings/degradations/stateEpoch/transactionId/lastHealthyAt/safeMode、cleanup/隔离、correlationId；只本地、有界轮转；足以回答“哪层、哪阶段、为什么、恢复到哪、下一步”。
- 不记录：击键、候选/组字/已上屏文本、剪贴板、屏幕内容、窗口标题/文本；不采集输入法内容/词库；不记录凭据/管理 token；不把完整 mpv 命令/路径堆进用户摘要（诊断内部按权限/脱敏）；不读取无关文件；无网络/遥测/上传。
- 资源/指标（REQ-OBS-02）：按 WorkerGroup 记账（含 mpv 子进程）、重启次数/恢复耗时/空闲 vs 活动可测则记；无实测前不写“更快/更省/秒级恢复”等结论；日志/指标不逐帧/逐键，避免控制面随 FPS/按键增长（NFR-PERF-03）。
- 不打扰：恢复/重启不抢焦点、不弹无限错误框、不覆盖系统 UI/全屏/锁屏；不可见/被遮挡/全屏/锁屏时保持暂停/不唤醒；无额外轮询/定时器风暴（NFR-PERF-02）。

## 8. 分支与异常流程

> 表内错误码/时间数值仅引用 02/03 已有语义与**初始基线**；实际值由 02/03/06 配置/实测校准，不新增同义码。

| 编号 | 条件/触发 | 检测 | 系统处理 | 用户反馈 | 最终状态/不变量 |
| --- | --- | --- | --- | --- | --- |
| 1a | 单个非 input worker 进程意外退出 | Job/退出通知/EOF/退出码 | 只归因该表面；记录退出码/阶段/generation/重启计数；同 route 有界退避重启；其他 worker/输入不动；不建整主题事务 | “某表面已中断，正在重启/已恢复”；其他表面正常 | 该表面同代恢复；其他表面未重启；无整主题回滚；无重复/孤儿 |
| 1b | worker 进程存活但挂起/无响应/控制线程卡死 | `health` 连续缺失（初始 2s×3）/操作/首帧超时 | 超时后由 Job 终止并回收旧实例；进入退避重启；不永久停在“重启中”；其他表面/输入不受影响 | “某表面无响应，正在重启”（不显示假正常）；恢复或进入后续策略 | 旧实例被回收；新实例就绪后同代恢复；无孤儿/重复；不无限“重启中” |
| 1c | 心跳正常但渲染/首帧异常（渲染线程卡死/帧龄异常） | 首帧/帧龄/错误/health 降级证据 | 按 02/03 判不健康/降级，不因心跳正常谎报健康；按预算重启，必要时进入 recover | 原因可读（如“画面停止更新”）；状态非“正常” | 判定有证据；不把假健康当成功；其他表面/输入不受影响 |
| 1d | 故障发生在 ApplyTransaction 的 Prepare/Commit/HealthChecking/Rollback 中 | 事务阶段/响应/退出 | 按 UC-03：该操作失败；不向新实例盲重发旧 commit；按 Aborted/补偿；旧代保持或按 pre 恢复；失败目标不入 Previous；不进入稳态 recover | 显示应用失败/已恢复旧主题（按 UC-03）；可重试 | 旧/新提交一致；Previous 不被失败污染；无半套；无孤儿 |
| 1e | 故障发生在 LiveMutation（profile.apply/rebuild/retry/setEnabled）中 | op 阶段/响应 | 按 UC-04：op 失败/回滚旧值/旧配置；Profile/Active 不提交；必要时降级/安全模式；不进入 recover；不换 generation | 显示该次修改失败、旧值/旧外观仍在；可重试 | 旧值/旧外观保持；Profile 不写；无半应用；其他表面未重启 |
| 1f | 故障发生在 `recover` 事务在途（未到 Committed） | 事务阶段/崩溃恢复 | 未提交不算成功；启动按 pre/状态恢复（旧已提交态或安全态）；失败代不提升为 current/Previous；不半套；不自动死循环；不把目标当成功 | 重启后说明恢复未完成/当前为旧态或安全模式；可重试/查看诊断 | 无半恢复；失败态不入 Previous；Baseline 保留；无孤儿；未提交不成功 |
| 1g | 全屏/锁屏/暂停期间 worker 崩溃/挂起 | 健康/系统事件 | 仍检测/重启；commit 后保持暂停/隐藏（不解除暂停、不抢焦点）；其他表面/输入不受影响；暂停原因集合由 Supervisor 维护（UC-08） | 恢复后画面按暂停/隐藏语义；不闪出/不抢焦点；输入仍可用 | 同代恢复；暂停语义保持；不把暂停当失败；无额外可见窗口 |
| 1h | 旧 worker/旧 generation 的迟到事件/重复 error/乱序响应 | 02/03 的 stale 校验（旧 bootId/generation/route） | 拒绝/忽略，不污染新 worker 状态、计数、错误；同一故障不双计 | 用户不看到过时/重复错误；最终状态以新 worker 为准 | 计数/状态不被旧事件污染；无重复 worker；无重复恢复/重启 |
| 2a | 单次瞬态失败，退避后同 route 恢复成功 | 重启/首帧/readback/health | 仅该表面恢复；清除失败/重试状态；记录；不建事务/不换 generation；其他 worker 不重启；输入不触碰；不因一次成功无限重置（按策略） | “已自动恢复”；该表面回“运行”；无需操作 | 同代恢复；其他表面 PID/实例不变；Profile/Previous/Baseline 未变；无孤儿 |
| 2b | 重试预算耗尽/崩溃循环/route 明确不可用 | 计数/窗口/连续失败/错误 | 停止自动拉起；标 `Failed`；保留诊断；必需 → `recover`（按 policy）；可选 → 停止+degradation（不 recover）；不无限拉起；日志有界；用户可重试/停用 | “已停止自动重试”；原因/重试/停用；必需表面显示恢复中/已回退/安全模式；可选表面显示已降级 | 自动重试停止；无无限重试/日志风暴；其他表面/输入不受影响；失败态不入 Previous |
| 2c | 必需表面 `onRuntimeFailure=fallback` 且存在下一 route（如 video/gif→image） | policy/Plan/能力校验 | `recover` 同 generation 切下一 route；prepare/commit/首帧/读回/health；成功只更新该 surface 的 bindings/degradations/stateEpoch/transactionId/lastHealthyAt；Profile/Previous/generation 不变；失败 route 隔离；worker 不自切 | “动态壁纸不可用，已改用静态图（降级）”；可继续用；可查原因 | 同代 fallback 合法；Previous 未动；Profile 未变；失败态不入 Previous；无失败 worker 残留；重启按新 binding 信任 |
| 2d | 必需表面 policy=rollback（默认），或 fallback 无 route/失败 | policy/Plan/结果 | 走 `recover` rollback：回 Previous（无则 Baseline）；失败代隔离；Previous 清空；恢复目标 Profile/外部并按新 revision 写回（按 02）；读回/健康；失败态不入 Previous；Baseline 保留 | “已恢复到上一主题/安装前”；说明哪表面失败；不是用户手动回滚；可重新应用/查看诊断 | Active=目标；Previous 清空（recover 规则）；Baseline 保留；输入可用；无失败态进 Previous；无半套/孤儿 |
| 2e | `recover` rollback 也失败/无可用目标/目标损坏 | 回滚结果/启动校验 | `safeMode=true`：停非必需 worker；壁纸静态/基线；组件/桌宠隐藏；输入法/Explorer 可用；保留诊断/失败代隔离/Baseline；不无限自动重试；提供重试/恢复入口 | 安全模式说明（壁纸静态、组件/桌宠已停、输入法可用）；可重试/恢复安装前/查看诊断；不谎称恢复成功 | 无失败态作为成功 current/Previous；Baseline 保留；输入可用；无黑屏/全屏透明窗；无无限重试；无孤儿 |
| 2f | fallback 成功后重启/强杀/断电 | 启动恢复读 Active/journal/ops | 按新 bindings 信任，恢复静态/合法 route；不判损坏、不回滚到失败 video/gif；Previous/Profile 不变；不因旧 pre/journal 重做旧失败 route | 重启后仍为降级后的合法外观；不“跳回”坏动态；无重复错误 | fallback 合法提交被保留；无损坏误判；Previous 不被失败污染；安全模式不误入 |
| 2g | 可选表面（非 input）运行期失败/循环 | 检测/归因/预算 | 先同 route 有界重启（通用）；耗尽/循环/不可用 → 只停该 worker、记 degradation；不进入 recover、不触发安全模式/整主题回滚；其他表面/输入继续；不自动换 route（按当前口径） | “某可选表面已降级停止”；可重试/停用；其他正常；不把整体标为全部成功 | 仅该表面停止+degradation；Profile/Previous/generation 不变；其他表面正常；用户可操作；无无限重试/孤儿 |
| 3a | input 组件未安装/未启用/版本不符/无 route | 能力/适配器探测 | 只显示 input 不可用/degradation；不阻断桌面/其他表面/安全模式；不自动安装/提权/替换系统输入法；不启动 worker/Job | “输入法外观/组件当前不可用（可选）”；给启用说明；不弹 UAC | 其他表面正常；输入原有外观/打字不受影响；不视为整体失败（除非 apply 中显式 required，按 UC-03） |
| 3b | 输入法服务/TSF/宿主异常或样式部署读回失败 | 输入状态/适配器结果 | 不归为 worker；不重启/停用 WeaselServer/TSF；只更新 input 状态/降级；按 UC-12/04 恢复旧受管外观并重新部署/验证；仍失败 → 停主题 input 外观管理并降级（不阻塞打字/桌面）；不进入桌面 recover/安全模式 | “输入法主题外观暂不可用/未能更新”；继续可打字；可重试/查看诊断；不谎报更新成功 | 桌面/其他表面不受影响；输入服务不被重启/停止；已上屏文本不丢；不自动替换系统输入法 |
| 3c | 用户对失败/降级表面点“重试” | `surface.retry` | LiveMutation/OpGate：只该表面同 route 重试；成功恢复 binding/清 degradation/stateEpoch+1；失败保持；不重跑成功表面；不换 route；不并行；有界 | “正在重试该表面”；成功“已恢复”，失败“仍失败，可停用/查看诊断”；不影响其他表面 | 只影响该表面；Profile 不写；新代不换；无重复；失败不污染其他表面；无无限重试 |
| 3d | 用户“停用该表面”（含失败/降级/必需/可选） | `surface.setEnabled(false)` | LiveMutation/OpGate：`disabledSurfaces` 加/移除 binding；仅停该表面 worker；input 特例恢复受管外观/部署读回（不是停服务）；成功才提交 Profile/Active；失败保持原状态/旧外观；与自动重启/recover 并发时按 UC-14 拒绝/排队；不并行 | “已停用该表面”（input：“已恢复主题应用前输入法外观”）；disabled 与 degradation 分开；其他表面保持；可再启用 | 仅该表面停/禁用；其他表面正常；无残留 worker（input 服务不动）；Profile/Active 一致；失败不改旧态；无孤儿 |
| 3e | 用户在安全模式点重试/重新应用/恢复安装前 | 恢复入口/状态 | 安全模式下不自动无限拉起；用户动作按各自入口：重新应用走 UC-02 新事务；恢复安装前走 UC-05/15；同 route 重试需 strategy 允许/有界；成功后按 02 退出安全态/恢复；不直接写失败 route 为成功 | “重试/重新应用/恢复安装前”；说明各结果与影响；安全模式有明确下一步 | 安全模式可退出/恢复；输入可用；不再失败循环；Previous/Baseline 按规则；无半套 |
| 4a | Supervisor 被强杀/崩溃/断电 | Job 关闭/重启检测 | Job `KILL_ON_JOB_CLOSE` 回收所有 worker+mpv；输入法继续可用；重启清理登记残留（不碰 WeaselServer/TSF/无关进程）；按最后提交恢复；未提交事务不算成功；fallback 已提交按新 bindings 信任；无孤儿 | 输入可继续；重启后说明当前状态（恢复/降级/安全模式）；可查诊断；不要求操作 | 无孤儿/重复 worker；状态一致；输入可用；未提交不成功；不误杀；Previous/Baseline 按规则 |
| 4b | Supervisor 崩溃时正在 ApplyTransaction / LiveMutation / 手动回滚 | 启动恢复读 journal/ops | 按 UC-03/UC-04/UC-05 的 pre/ops 规则恢复旧 Profile/Previous/Active/worker；未提交不算成功；目标不入 current/Previous；不重放 Profile；不按稳态 recover 处理；输入仍可用 | 重启后说明上次操作未完成、已恢复旧态；可重试；不把目标当成功 | 状态为旧/新已提交之一或安全态；无半套；失败态不入 Previous；无孤儿 |
| 4c | Supervisor 崩溃时 `recover` 尚未提交（在途） | 启动恢复读 journal/Active | 未提交不算成功；按 pre/状态恢复（旧已提交态/安全态）；失败代不提升为 current/Previous；不把目标 route 当成功；必要时重新评估（避免死循环）；不半套 | 重启后说明恢复未完成/当前状态；可重试/查看诊断；不谎报 fallback 成功 | 未提交不算成功；无半恢复；失败态不入 Previous；Baseline 保留；无孤儿 |
| 4d | Supervisor 崩溃时 fallback 已提交，或已进入安全模式 | 启动恢复读 Active/transactionId/journal | fallback 已提交 → 按新 bindings 恢复、不判损坏、不回滚；安全模式 → 保持安全态/不自动无限拉起；输入法可用；清理残留；按 Active 拉起（enabled/disabled 遵守） | 重启后保持降级/安全态；说明当前状态；可重试/恢复 | fallback 合法态保留；安全态保留；无损坏误判；无半套；输入可用 |
| 4e | Supervisor 崩溃后用户自启关闭/未登录/只开 Manager | 启动/自启设置 | 不自动拉起 Supervisor；输入法仍可用；动态层缺席；手动启动后按最后提交恢复；Manager 不在不阻塞恢复；不重复自启/第二实例 | 说明“主题未自动恢复（自启关闭）”；手动启动入口；不谎称主题仍在 | 不重复自启；不阻塞输入/登录；手动启动后一致；无孤儿；D16/Q9 |
| 4f | 崩溃后残留 worker/mpv/窗口/Job 或登记残留 | 启动校验/进程/Job/窗口检查 | 清理本产品拥有的残留（workerId/PID/Job）；绝不操作 WeaselServer/TSF/无关进程；不产生重复 worker/窗口；清理失败升级诊断但不误杀 | 用户不看到幽灵窗/重复托盘；诊断可查；输入正常 | 无孤儿/重复；不误杀；输入法未触碰；状态可解释 |
| 5a | 状态/Active/Previous/Profile 损坏或 pre 不可读 | 启动校验 | 不猜测、不半解析；按 02/03 隔离/恢复/安全模式并记诊断；不把失败态/损坏态当成功/Previous；Baseline 保留；输入可用 | 说明当前恢复态/安全模式；给诊断/恢复入口；不假称成功 | 不出现损坏 current；不半写；Previous 不指 Quarantined；Baseline 保留；可诊断 |
| 5b | 主题/route 素材损坏导致 worker 持续崩溃，或能力不再满足 | 健康/错误/能力 | 有界重启后停止；必需按 policy fallback/rollback；无可满足 route → rollback/安全模式；可选 → 停/降级；不无限重试/不把失败当成功；建议修复/重新应用 | “该表面持续失败，已切换/已回退/安全模式”；原因可读；可重试/恢复；输入正常 | 失败态不入 Previous；无无限重试；Baseline 保留；输入可用；无半套 |
| 5c | `recover` 与用户重试/停用/新 apply/回滚并发；desktop-trial 活动；layout-edit 活动 | OpGate/TrialHold/EditHold/状态 | 串行/拒绝/排队；不交错；desktop-trial 拒绝 live recover（待 trial 结束/UC-16 处理）；layout-edit 拒绝（`E_LAYOUT_SESSION_ACTIVE`）；不并发两个恢复；不打断编辑/试用；不绕过 | busy/稍后重试/“预览试用中/编辑中”；不显示成功；不丢用户当前操作 | 单一确定结果；无双恢复/双写；无重复 worker；不绕过排他；无半套 |
| 5d | 恢复/重启期间不可见/全屏/锁屏/显示变化/Explorer 重启 | 系统事件/健康 | 暂停/隐藏按 UC-08；恢复后保持暂停/不抢焦点；Explorer 重启由壁纸 worker 本地重挂/失败重启（本用例）；显示变化导致的位置/挂载失败按本用例/UC-06；不额外抢前台/不向安全桌面显示 | 恢复后按原配置/暂停状态；不抢焦点；不覆盖安全桌面；输入可用 | 输入/焦点不受影响；不误显示；旧/新状态一致；无孤儿/幽灵窗 |

## 9. 后置条件与不变量

**成功 · 同 route 恢复（含自动退避/手动 retry）**

- 该表面在有限退避内同 generation/同 route 恢复健康/读回；其他表面 worker 未重启/未新建；输入法未受影响；无整主题事务、无新 generation、不改 Profile/Previous/Baseline；无重复 worker/窗口/Job/孤儿；失败/重试状态清除；状态/日志/UI/CLI 一致。
- 手动 `surface.retry` 成功：仅该表面；恢复 binding/清 degradation/`stateEpoch+1`（按 02）；Profile 不变；不重跑成功表面；不换 route。

**成功 · fallback**

- 同一 generation 的下一 route 已生效并读回/健康；仅该 surface 的 Active bindings/degradations/stateEpoch+1/transactionId=recover txId/lastHealthyAt 更新；`generation` 不变；`profileRevision`/`resolvedProfileDigest`/Profile/`Previous` 不变；失败 route 不成为 Previous；失败 worker/Job 回收/隔离；无重复；用户可见“已降级”；重启按新 bindings 信任，不判损坏、不回滚失败 route。

**成功 · recover rollback**

- Active=Previous 或 Baseline 目标并健康/读回；失败代隔离；**Previous 清空**（recover 规则，与手动回滚不同）；失败态/隔离态不成为 Previous；Baseline 保留；Profile 旧值（若恢复）以新 revision 写回（按 02）；输入法可用、不丢字；旧失败 worker 回收；无半套/孤儿；用户看到“已恢复上一主题/安装前”，但不承诺可往返。

**成功 · 可选表面停/降级、用户停用**

- 可选表面：仅该 worker 停止、`degradation` 可见；其他表面/输入正常；无 `recover`/无安全模式/无整主题回滚；Profile/Previous/generation 不变；用户可重试/停用；无无限重试/孤儿。
- 用户 `surface.setEnabled(false)`：仅该表面被禁用并停 worker（input 为恢复受管外观/部署读回，不是停服务）；`Profile/Active.disabledSurfaces` 与 binding 一致（成功提交）；`disabled` 与 `degradation` 分开；其他表面正常；失败保持原状态/旧外观；无孤儿；可再启用重建/读回。

**安全模式**

- `safeMode=true`；非必需 worker 停；壁纸静态安全层/基线；组件/桌宠不显示；**输入法/Explorer 保持可用**；无失败态作为成功 current/Previous；失败代隔离；Baseline 保留；不无限自动重试/不刷爆日志；诊断与重试/恢复入口存在；无黑屏/全屏透明拦截/幽灵窗/孤儿；重启按安全态并给恢复入口。

**失败**

- 不把失败当成功；失败 route/失败代不写 Previous；当前已提交态、Profile、Previous、Baseline 按规则保留/不被失败覆盖（recover rollback 的 Previous 清空是规则，不是“失败态入 Previous”）；无半套/半切换；无重复 worker/孤儿；输入法可打字；用户知道哪表面/阶段/原因、当前是何种恢复态、下一步。

**取消/用户中止**

- 本用例的故障恢复由系统自动推进，**不是用户可“取消”的请求**；用户能做的是“停用该表面”/“重试”/安全模式恢复。若 `recover` 在 Validating/Preparing 被取消/中止（若管理层暴露该能力）→ `Aborted`，未提交，live 维持当前已提交/失败可解释态，不半套；但故障本身未被修复，仍需重试/停用/安全模式，不把取消当恢复。
- 停用/重试进行中用户再次操作 → UC-14 busy/排队/拒绝；不双写、不双 worker；用户可稍后重试。

**崩溃/断电**

- Supervisor 崩溃：Job 回收 worker+mpv；输入法继续可用；重启清理残留、按最后提交恢复；未提交 ApplyTransaction/LiveMutation/recover 不算成功；不重放 Profile；fallback 已提交按新 bindings 信任；安全态保持；无孤儿/重复/误杀；Previous/Baseline 按规则。
- `recover` 未提交：不提升失败代/目标 route；按 pre/已提交态/安全态恢复；不半套；不把未提交 fallback 当成功；避免自动无限重试。
- 任意时刻：无损坏 current；不把失败态/隔离态写 Previous；Baseline 不丢；输入可用；重启后状态一致、可解释、可诊断。

**贯穿不变量**

1. **worker 不自切 route**；route 变更只由 Supervisor `recover` 按编译 policy/Plan 发起；fallback 同 generation、只更新该表面 Active 字段；Previous/Profile/generation 不变（除 recover rollback 的合法回退/清 Previous）。
2. **失败态永不写 Previous**；`recover` fallback 不动 Previous；`recover` rollback 清 Previous；手动回滚（UC-05）成功把 B 冻结为新 Previous；`Previous` 永不指 `Quarantined`；基线永不因失败丢失/覆盖。
3. **状态唯一写者 Supervisor**；Active 只在事务提交点或 LiveMutation 成功提交时替换；自动同 route 重启不创建整主题事务、不换 generation、不写 Profile/Previous；guard/CAS。
4. **有界**：同 route 有界重试、退避与预算；崩溃循环停止；无无限重启/日志风暴；不把重试中当成功；不因无操作而卡住。
5. **故障隔离**：单表面故障不拖垮其他表面/输入法/Explorer/系统；输入法不受 Supervisor 启停；安全模式仍可打字/用桌面。
6. **无孤儿/无泄漏**：Job 由 Supervisor 持有、`KILL_ON_JOB_CLOSE`；worker/子进程同 Job；不 BREAKAWAY/不 detached；清理后无重复进程/窗口/Job；不误杀输入法/无关进程。
7. **可解释/可操作**：UI/CLI/日志同源；状态、原因、恢复位置、下一步可见；安全模式/降级/失败/禁用/暂停可区分；不要求用户理解进程术语。
8. **隐私/可访问/离线**：不记录按键/候选/组字/剪贴板/屏幕/标题；默认无网络；键盘可达、焦点可见、不只靠颜色、尊重减少动效；不写未测性能/恢复数字。

## 10. 数据/状态/外部副作用清单

| 产品概念 | 本用例何时写/变 | 写者 | 读者 | 边界/备注 |
| --- | --- | --- | --- | --- |
| **WorkerInstance / worker 槽 / bootId / Job / 管道 / 子进程（mpv）** | 重启/回收/替换时；失败/退避/停止时 | Supervisor/worker | 健康监视、资源账、启动清理 | 同 route 重启复用槽、新 bootId/Job/管道；Job 由 Supervisor 持有并 `KILL_ON_JOB_CLOSE`；worker 不自建 Job/BREAKAWAY；无重复/孤儿；不误杀 |
| **失败诊断/最后错误/退出码/阶段/重试次数/退避状态** | 检测、归因、重试、结束 | Supervisor | UI/CLI/日志/诊断 | 有界记录；不含按键/候选/组字/剪贴板/屏幕/标题；状态/原因/阶段可查；不把失败当成功 |
| **ActiveState · bindings / degradations / stateEpoch / transactionId / lastHealthyAt / safeMode / enabled / disabledSurfaces** | 仅按 02：fallback/rollback 的 `recover` 提交、`surface.retry`/`surface.setEnabled` 成功、安全模式、启动恢复；自动同 route 重启不换 generation/不写 Profile | Supervisor | 重启恢复、worker 启停、UI/CLI、健康监视 | fallback：只更新该 surface 的 bindings/degradations/stateEpoch+1/transactionId/lastHealthyAt，Profile/Previous/generation 不变；rollback：Active=目标、Previous 清空；不写失败态为成功；`stateEpoch` CAS；`disabled` 与 `degradation` 分开 |
| **Profile / Previous / Baseline / generation / Plan / 包** | fallback 不改；recover rollback 按 02 恢复 Previous/Baseline 目标（Profile 可写新 revision）、清 Previous；手动回滚/apply 属其他 UC；本用例不改 generation/Plan/包 | Supervisor（仅 recover rollback 的合法恢复写） | 恢复、回滚、UI | 自动同 route 恢复不写 Profile/Previous；fallback 不写 Profile/Previous；失败态/隔离态不入 Previous；Baseline 保留/不覆盖；失败不删包/快照；不重新下载/编译 |
| **`recover` 事务 journal/pre、隔离表/Quarantined、`state\ops`** | `recover` Validating 写 journal/pre（旧 Active/Previous/Profile/外部快照）；失败代隔离；LiveMutation 的 ops pre 另属 UC-04 | Supervisor | 启动恢复、补偿、诊断、pin/GC | 未提交不算成功；失败代隔离不自动选中；不重放 Profile；pre 只读；隔离/保留期按 02/03；pin 保护 Active/Previous/事务引用 |
| **安全模式状态（safeMode）、隔离/恢复信息** | `recover` rollback/fallback 仍失败或目标不可恢复时写；启动保持；用户恢复后按规则退出 | Supervisor | UI/CLI、重启恢复、支持诊断 | 停非必需 worker、壁纸静态/基线、组件/桌宠隐藏、输入可用；不无限重试；可重试/新 apply；Previous 不指失败态；Baseline 保留 |
| **其它表面 worker/状态** | 仅在 recover rollback 回 Previous/Baseline 或 fallback 目标表面时按目标切换；普通单表面故障不重启/不重配其他表面 | Supervisor/各 worker | 用户、健康 | 不被无关故障拖累；不被不必要重启；保持输入法/Explorer |
| **`input.weasel` 状态/degradation（非 worker）** | 输入法异常/组件不可用/部署失败时只更新状态/提示；不启停服务 | Supervisor/适配器（部署路径） | UI/CLI/日志 | 不进 worker Job/退避；不重启/停用 WeaselServer/TSF；不自动安装/提权/替换；不影响桌面 recover/安全模式；已部署样式本地加载；不丢已上屏文本 |
| **用户显式 disabled / retry 记录** | `surface.setEnabled`/`surface.retry` 成功时 | Supervisor（LiveMutation） | UI/CLI、重启恢复 | 仅该表面；成功才提交；与 degradation 分开；失败保持原状态/旧外观；input 特例不是停服务；可再启用 |
| **Theme Manager 覆盖层/窗口/预览 worker/WeaselThemePreview/Stage** | 本用例不改；预览故障归 UC-16；desktop-trial 拒绝 live 写 | PreviewManager/Manager | 用户 | 预览只读/隔离；不写真实 IME/不部署；不把预览失败算 live worker 故障；不绕过 TrialHold；无预览常驻 |
| **Job/进程/窗口/临时资源清理状态** | 失败/重启/崩溃后清理 | Supervisor | 启动恢复、资源账、诊断 | 清理有界可重试；提交后清理失败不回滚已提交状态；无孤儿/重复；不误杀 |
| **日志/指标/诊断包** | 事件、重启/恢复、结果 | Supervisor/worker 上报 | 用户/维护者 | 本地有界；脱敏；默认离线无网络；不采集输入/屏幕/剪贴板/标题；无未测性能结论；可导出 |
| **自启/会话/其他入口** | 本用例不改自启；Supervisor 崩溃后的自动重启取决于用户自启偏好（UC-13/D16）；正常退出/关闭 Manager 不影响主题 | — | 用户/系统 | 不重复自启；自启关闭时说明；不在本用例实现登录恢复全流程 |
| **用户文件/其他主题/系统壳层/输入法词库** | 本用例**不写** | — | — | 不改用户文件/词库/方案；不改其他主题 Profile/包；不做壳层；不改系统外观；不注入/不 hook |

## 11. 验收标准（GWT，全部未执行）

> 以下均在隔离 VM/测试账户/测试构建做故障注入（kill、挂起、连续失败、Supervisor 崩溃）；真实 input 只在隔离环境；性能/恢复耗时数值不在本轮，具体重试值按 02/03 初始基线并在 06 校准。

- **G1（主成功 · 单表面崩溃/挂起 → 同 route 恢复）** Given 四面（含 input）主题健康运行；When 强杀或挂起一个非 input worker（如 widgets/pet/壁纸）使心跳/首帧失败；Then 仅该表面显示失败/重启中并在有界退避内以同 generation/同 route 恢复并读回；其他表面 worker 未重启、输入法可继续打字；不建整主题事务、不换 generation、不改 Profile/Previous；无重复 worker/窗口/孤儿；UI/CLI 状态一致；不无限“重启中”。
- **G2（边界 · 崩溃循环/预算耗尽）** Given 某表面持续崩溃/挂起至重试预算耗尽或进入崩溃循环；When 系统检测；Then 停止自动拉起、标 failed、日志/计数有界；不无限重试；若为必需表面 → 按 policy 进入 recover；若为可选表面 → 只停该 worker 并记 degradation，其他表面/输入继续、不触发安全模式/整主题回滚；用户可重试/停用；输入可用；无孤儿。
- **G3（主成功 · fallback）** Given 壁纸动态 route（video/gif）必需、`policy.onRuntimeFailure=fallback` 且同 generation 有静态 `wallpaper.image` route，视频 worker 持续失败；When Supervisor 发起 `recover`；Then 同 generation 切到静态 route 并读回/健康；worker 未自切；Active 仅该 surface 的 bindings/degradations/stateEpoch/transactionId/lastHealthyAt 更新；Profile/profileRevision/resolvedProfileDigest/Previous/generation 不变；失败 route 不成为 Previous；用户看到“已降级为静态”；随后强杀 Supervisor/重启仍按静态 binding 恢复，不判损坏、不回滚到失败视频；无失败 worker/孤儿。
- **G4（失败→安全模式 · recover rollback）** Given 必需表面持续失败且 policy=rollback（或 fallback 无 route/失败）；When `recover` 回滚 Previous（无则 Baseline）仍失败；Then 进入安全模式：停非必需 worker、壁纸回静态/基线、组件/桌宠不显示、输入法仍可打字；失败代隔离、不入 Previous，Previous 按 recover 规则清空、Baseline 保留；不把失败 route/代当成功当前；诊断与重试/恢复入口存在；不无限重试、无黑屏/全屏透明窗/孤儿；重启保持安全态并给恢复入口。
- **G5（可选表面/input）** Given input 或声明为可选的表面失败（如 input 组件不可用、输入法/TSF 异常、可选表面 worker 崩溃至预算耗尽）；When 发生；Then 仅该表面停止/降级并记 degradation，其他表面与输入法继续；不触发整主题回滚/安全模式；不重启/停用 WeaselServer/TSF/宿主；不自动安装/提权/替换系统输入法；已上屏文本不丢；用户可同 route 重试/停用；输入法仍可打字；不把失败当“全部成功”。
- **G6（Supervisor 崩溃/被杀）** Given 主题健康运行，用户正在使用输入法；When 强杀 Supervisor（含在途事务/无在途两种）；Then Job 回收全部 worker 与 mpv，无孤儿；已部署输入法仍可打字、已上屏文本不丢；重启（自启开）清理残留、恢复最后已提交状态；未提交的 ApplyTransaction/LiveMutation/recover 不算成功、目标不入 current/Previous；fallback 已提交则按新 bindings 信任；不触碰 WeaselServer/TSF/无关进程；无重复 worker；若自启关闭则不自动拉起并说明（UC-13）。
- **G7（用户重试/停用）** Given 某表面失败/降级/处于安全模式；When 用户在同 route 重试或停用该表面；Then 重试只影响该表面、成功恢复 binding/清 degradation、失败保持、不重跑成功表面、不换 route；停用只停该表面（input 为恢复受管外观并部署/读回，不是停服务），`disabledSurfaces` 成功才提交、`disabled` 与 `degradation` 分开、其他表面保持；失败保持原状态/旧外观；无重复 worker/孤儿；并发时按 UC-14 拒绝/排队；安全模式可重试/重新应用/恢复安装前。
- **G8（边界 · 事务/LiveMutation 在途 vs 稳态；fallback 持久化）** Given 在 ApplyTransaction 的 Prepare/Commit/Rollback 或 LiveMutation（profile.apply/rebuild/retry/setEnabled）期间强杀 worker；When 发生；Then 前者按 UC-03 失败/补偿、后者按 UC-04 op 回滚旧值/旧配置、Profile/Active 不提交/旧值保持；不进入稳态 recover、不向新实例盲发旧 commit、失败态不入 Previous；同时 Given fallback 已成功提交后 Supervisor 崩溃/断电，When 重启；Then 按新 bindings 恢复、不判损坏、不回滚到失败 route，Profile/Previous 不变，输入可用，无孤儿。

## 12. 关联需求与追溯

| 需求/NFR | 本文对应 |
| --- | --- |
| `REQ-CORE-02`（Supervisor 不渲染/不转发热路径）、`REQ-CORE-03`（按需/回收无孤儿）、`REQ-CORE-04`（监督/有界恢复/重试/失败/停用/单表面恢复不重启其他） | 全文核心；§6.1–6.5、§7.1–7.5、§8、§9、G1/G2/G6/G7 |
| `REQ-CORE-05`（系统事件统一/暂停）、`REQ-CORE-06`（CLI 可判定）、`REQ-CORE-07`（Theme Manager 状态/操作）、`REQ-CORE-09`（状态唯一/中断） | §7.5–7.6、§8-1g/5c/5d、G6 |
| `REQ-APPLY-01`（ApplyTransaction/补偿）、`REQ-APPLY-02`（健康/读回不以 ack 成功）、`REQ-APPLY-03`（失败策略/fallback/回滚失败安全模式）、`REQ-APPLY-09`（并发）、`REQ-APPLY-10`（部分失败可重试/停用/不重跑成功表面） | §6.2/§6.4、§7.3、§7.5、§8-2c–2e/3c/3d、G3–G5/G7 |
| `REQ-WALLPAPER-01`（静态兜底/动态失败同代 fallback 到 image）、`REQ-WALLPAPER-03`（全屏/锁屏暂停）、`REQ-WALLPAPER-04`（减少动效） | §7.3、§8-2c/2f/1g、G3 |
| `REQ-WIDGETS-05`（单 widget/错误隔离）、`REQ-WIDGETS-04`（更新有据/不可见即停） | §6.1、§7.1/§7.2/§7.6、G1/G2 |
| `REQ-PET-02`（透明/焦点/不拦截）、`REQ-PET-03`（全屏/锁屏让路）、`REQ-PET-05`（按需/安静） | §6.1、§7.2/§7.6、§8-1g |
| `REQ-INPUT-04`（打字独立/不丢上屏文本/不重启服务）、`REQ-INPUT-06`（可选/缺失降级）、`REQ-INPUT-07`（可逆/停用/恢复原外观）、`REQ-INPUT-08`（可读性/兼容） | §4、§6.3、§7.4、§8-3a/3b/3d、G5/G7 |
| `REQ-FX-04`（效果不打扰/失败只影响所属表面）、`REQ-FX-01`（effects 非独立） | §2.3/§7.1/§7.3；不新增 effects worker |
| `REQ-OBS-01`（结构化日志/隐私）、`REQ-OBS-02`（按表面资源账）、`REQ-OBS-03`（健康状态同源）、`REQ-OBS-04`（诊断包） | §7.2/§7.6、§10、G1/G3/G6 |
| `NFR-REL-01`（故障隔离/有界恢复）、`NFR-REL-02`（原子/断电一致）、`NFR-REL-03`（无孤儿/无泄漏）、`NFR-PERF-02`（不可见即零）、`NFR-OBS-01`（可支持性）、`NFR-UX-01`（可访问/易用）、`NFR-PRIV-01`（隐私） | §7.1–7.6、§9、G1/G2/G4/G6/G7 |

**对应 01 验收**

- `V1-06`（运行期故障：单 worker kill/挂起/循环、有界重启、崩溃循环停重试并可重试/停用、Supervisor 崩溃无孤儿/重启恢复、其他表面与输入继续）——本 UC 主验收。
- `V1-02`（失败回滚与安全模式；回滚失败→安全模式部分）；`V1-03`（换主题/手动回滚/重启恢复/幂等与残留；Supervisor 重启/无孤儿部分）；`V1-05`（能力缺失/可选 input 降级；fallback 与可选部分）；`V1-08`（输入法链：kill Supervisor 后继续打字、部署中连续打字、不重启服务）；`V1-01`/`V1-04` 的“其他表面未受影响/不重启”部分。
- `MVP-AC1`（fake worker 崩溃循环、并发/双击、各阶段失败回滚、in-place/rebuild 失败 Profile 不写）；`MVP-AC3`（强杀/重启状态为旧或新/无孤儿）；`MVP-AC4`（按需/基础可观测/无孤儿）。
- 对应 06：`I-04`（worker 挂死/循环/Supervisor 重启/Job/输入例外）为主；`I-31`（运行期 fallback/recover、fallback 成功→强杀→重启不判损坏）、`I-03`（事务期间故障）、`I-05`（失败回滚/安全模式）、`I-10`（输入不依赖控制面/Supervisor 杀）、`I-11`（IME rebuild/部署期打字）、`I-15`（重启/Explorer 恢复）、`I-23`（长稳/无泄漏）、`I-27`（GC/引用/清理）、`I-34`（壁纸/Explorer/全屏/fallback）、`I-35`（WPF 透明窗/焦点/命中）、`C-04`（事务/恢复/安全态）、`C-07`（LiveMutation/op 边界）、`C-08`（管理 API/retry/停用）、`I-18`/`I-32`（预览/试用排他边界）。

## 13. 依赖、风险与待确认

### 13.1 相关开放问题/决策（不假装已定）

| 引用 | 影响 | 本稿处理 |
| --- | --- | --- |
| **Q8 / D08**（多屏/混合 DPI） | 多屏下 fallback/静态/安全模式壁纸的逐屏策略、位置/几何与显示变化恢复 | 本稿只按 v1 主屏基线+其他屏安全；fallback/安全模式按现有 provider 单主屏基线；完整多屏后置，06 I-14 前不宣称通过；壁纸 fallback 逐屏细节待 02/04/06 |
| **Q2 / D18、Q3**（input 安装/提权；方案/词库来源） | input 组件是否可用/未启用/降级；不改变“不重启输入法服务/不阻断打字”的底线 | 本稿按可选/不可用 degradation，不自动安装/提权/替换；不定义方案/词库；输入法组件安装与首次可用待 Q2/Q3 |
| **Q9 / D16**（Theme Manager 形态/自启/文案） | Supervisor 崩溃后是否自动重启（自启偏好）、状态可见性/文案、安全模式入口 | 本稿不定义自启默认/Manager 自启；自启关闭时重启不拉起并说明；恢复不依赖 Manager 运行；D16/Q9 待定 |
| **Q5**（普通用户与真实预览） | desktop-trial 的 TrialHold 与 live 恢复的排他；不影响 Stage/作者只读 | 本稿只写 desktop-trial 拒绝 live recover、预览故障归 UC-16；不假设普通用户可进入预览；TrialHold 下 live worker 故障顺序待 03/06 |
| **Q4**（全局关闭/减少动效） | 不影响本用例的恢复策略；但“减少动效”下壁纸暂停/静态与 fallback 的组合按 REQ-WALLPAPER-04/UC-08 | 本稿不裁决 Q4；恢复/fallback 不因动效偏好擅自改 route（策略与系统减少动效的交互按 02/04/UC-08） |
| **D04**（壁纸动态可行性/静态范围门） | 是否只有静态 route、动态 route 是否作为 fallback 来源；S2 证据决定 | 本稿把 video/gif→image 作为 Plan 声明的同代 fallback 示例；若动态不可行，按 D04 的用户范围门/静态-only 决定；不在本稿裁决；fallback 仍以 Plan 声明为准 |
| **D13**（表面范围门） | 若某表面/route 达不到 v1 要求，可能需用户批准修改 v1 范围 | 本稿不把 fallback/安全模式用来掩盖必需能力缺失；“自研 provider 仍需验收”；范围变更须用户批准（04 §1.3） |
| **D09 / Q7**（Studio 首版范围） | 不影响运行期恢复；只读预览/编辑并发按 03 | 本稿只写 layout-edit/desktop-trial 与 recover 的互斥；不涉作者画布 |
| **D17**（TSF/WeaselThemePreview no-go） | 不影响桌面 worker 故障；input 可用性仍按可选/降级 | 本稿不处理；输入法异常不触发桌面 recover |

### 13.2 与 02/03/04/13 的衔接点/需 lead 统一的点

1. **可选表面是否先做有界同 route 重试（已定，14/U9）**：是；自动同 route 重启为 runtime-only、不写 Active；耗尽/循环/不可用 → Supervisor 发起 `surface.degrade`（去 binding/加 degradation/epoch+1、不改 Profile/Previous/generation/transactionId/lastHealthyAt），不进入 recover、不触发安全模式；本稿与 14 一致。
2. **可选表面若声明了 fallback 是否自动尝试（已定，14/U9）**：不自动；可选表面只重试/降级；fallback 仅用于必需表面的 `recover`；详见 14 §5/03 章。
3. **自动同 route 重启成功是否写 Active / 递增 stateEpoch**：02 §6.6 写 Active 仅由 ApplyTransaction 提交点或 LiveMutation 成功提交替换；03 §5.4 写“稳态恢复：保留 ActiveState”；13 写“清除该表面失败标记”，而用户显式 `surface.retry` 会更新 Active（stateEpoch+1 等）。本稿：自动退避重启不建事务、不换 generation、不写 Profile/Previous；**不要求**递增 stateEpoch/重写 Active；成功健康/最后健康时间等记录按 02/03 现有写模型；`surface.retry` 作为 LiveMutation 按 02 更新 Active。若 02/03 希望自动恢复也写 Active/记录，请统一说明。**待内核确认**。
4. **`recover` rollback 清空 Previous 与安全模式**：02/03 明确 recover rollback 清 Previous；13 的 G3 写“B 不成为 current、失败态不入 Previous”；13 的 UC-05 又写手动回滚失败“Previous/Baseline 不丢”。本稿按 kind 区分（手动失败保留旧 Previous；recover rollback 按规则清空 Previous）；安全模式发生在 recover rollback 失败后，Previous 已按 recover 规则清空、Baseline 保留。**建议 lead/13 明确“Previous 不丢”的范围仅指手动回滚/非 recover 场景**，避免实现误保留失败前 B/或误清手动回滚的旧 Previous。
5. **`recover` rollback 是否恢复 Previous 的 Profile 快照/外部快照**：02 §5.2 有“恢复 PreviousState 的 generation/bindings/presetId+overrides+disabledSurfaces（新 profileRevision）与外部快照”；§6.3/03 §5.4 对 recover rollback 只写“回滚到 Previous/Baseline、隔离失败代、清 Previous”。本稿按 02 §5.2 的回滚/恢复规则（Profile/外部随目标恢复，新 revision）；具体顺序/是否改 Profile 由 02/03/内核最终确认。**待确认**。
6. **用户显式停用“必需表面”（已定，14/U18）**：任意 live 表面（含 required/全部）均可 `setEnabled(false)`：只改 Profile/Active `disabledSurfaces`、移除 binding/停该表面；`Active.enabled` 不变、不触发 recover/safe mode；全部停用合法；`enabled=false` 时仍可改列表不启 worker；与 degradation 可并存。
7. **desktop-trial 期间 live worker 崩溃**：TrialHold 拒绝 live recover；预览会话有恢复点/失败隔离（UC-16）。若 live worker 在 trial 期间崩溃，是等 trial 结束再评估，还是 trial 恢复时一并修复/安全模式，03/06 未明确。本稿不绕过 TrialHold，要求 trial 结束/崩溃恢复后按本用例/UC-06 评估，不并发 recover；**待 03/06 明确**。
8. **`recover` 未提交时的启动恢复**：02/03 的通用 pre 恢复对 apply/rollback 很明确；`recover` 未提交（fallback/rollback 均可能）时，启动应回到“失败前的已提交态”（可能马上又触发故障）还是进入安全模式/自动重试，以及是否清理失败的 route/代，未完全细化。本稿只冻结“未提交不算成功、失败代不提升、不半套、避免无限重试”；**具体由 02/03/06 定**。
9. **安全模式的字段/退出/自动重试**：02/03 给 `safeMode=true` 与“不自动无限重试、用户可重试或新 apply 重置”，但安全模式下允许哪些操作（retry/rollback/restore-baseline/apply）、是否自动尝试恢复、重启后是否保持安全态、何时退出、Previous/Baseline 的确切保留由 02/03/06 定；本稿只冻结“输入可用、停非必需、壁纸静态/基线、组件/桌宠隐藏、有诊断与恢复入口、可解释”。
10. **可选表面/`input` 的“停用”与 `recover` 的交互**：用户停用失败表面发生在自动重试/`recover` 在途时，是排队、拒绝还是先取消自动恢复，需按 OpGate/UC-14 统一；本稿要求不并发、不双写、不双 worker，用户动作不被自动恢复覆盖。
11. **自动重启计数重置/窗口**：何时重置 `restartCount`/崩溃循环窗口（稳定运行多久、新 generation、用户显式重试）待 02/03/06 定；本稿要求“不因一次成功无限重置，也不因一次失败永久卡死”。

### 13.3 待数据模型/内核确认（不写死）

- **退避/重试上限/崩溃循环窗口/心跳与超时**：02/03 初始基线（1/2/4…≤30s、最多 5 次、心跳 2s×3 等）由 06 实测校准；重置条件/窗口定义、首帧/操作/健康具体超时值、挂起判定阈值、`health` 连续缺失计数、渲染卡死判据；本稿不新增/不写死。
- **检测与归因**：进程退出/Job 通知/EOF/心跳/首帧/错误事件的先后与去重；旧 bootId/generation 事件拒绝；同故障不双计；“渲染线程卡死但心跳正常”的判据/降级标注；`health` 的 `degraded/unresponsive` 映射；待 02/03/04。
- **每表面健康/读回证据**：壁纸桌面生效、组件/桌宠首帧/可见/几何、无窗口表面的等价信号（02/03/04）；input 不是 worker、不参与本用例的读回健康路径；health 证据与首帧/读回关系；待 02/03/04。
- **fallback route 清单/顺序**：除壁纸 video/gif→image 外，其他表面是否有 fallback、Plan/policy 如何声明、可选表面是否尝试、静态安全层/基线兜底的具体 target；由 02/04/05/06 定；本稿不写死。
- **`recover` 事务的 pre/补偿/提交顺序**：`recover` 的 pre 内容（是否含旧外部快照）、fallback/rollback 的提交写入、失败时 pre 恢复/隔离顺序、启动恢复；fallback 只更新该 surface 的 Active 字段是否包含 `degradations` 的清理/保留；待 02/03。
- **`recover` rollback 的 Profile/外部恢复细节与顺序**：是否恢复 Previous 的 Profile 快照并以新 revision 写回、外部快照如何恢复、`resolvedProfileDigest`/`profileRevision` 如何随目标；待 02/03（见 §13.2-5）。
- **安全模式的持久化/退出/允许操作**、`safeMode` 与 `enabled=false`/`disabledSurfaces`/`Previous` 的关系；重启后自动重试策略；`retry`/新 apply 重置的语义；待 02/03/06（见 §13.2-9）。
- **`surface.retry`/`surface.setEnabled` 的精确语义**：同 route 重试的有界次数/退避、是否只允许失败/降级表面、成功时 Active 更新字段（stateEpoch 等）、失败时保留状态；停用对必需表面的限制/展示；input 特例与恢复受管外观的失败语义；启用（重建/读回）是否属于本用例；待 02/03。
- **自动同 route 重启的 Active 写入**（§13.2-3）；`restartCount` 与 `stateEpoch` 的关系；`lastHealthyAt` 何时更新；待 02/03。
- **Supervisor 崩溃后的 Job/孤儿/状态恢复顺序**：Job 关闭语义、残留 workerId/PID 清理、绝不误杀 WeaselServer/TSF/无关进程的边界；未提交 `recover` 的恢复策略；是否自动重试/安全模式；`uninstall` 等未完成 steps 的续跑（UC-13 范围）；待 02/03/06。
- **desktop-trial/TrialHold × live 故障**（§13.2-7）；**layout-edit/EditHold × 自动恢复** 的拒绝/排队顺序（应拒绝/不并发）；Stage 与 recover 的 OpGate 串行；待 03。
- **`effects` 失败回落**：仅所属表面；不建独立 worker；`widgets.animation` 等失败退回静态/无动画的判定；待 04/06。
- **日志/指标字段、保留期、诊断脱敏**：02/03/06；本稿不定义。
- **多屏/DPI**：Q8/D08；主屏基线与其他屏安全；fallback/安全模式 wallpaper 逐屏行为；待 04/06。

### 13.4 风险

- **无限重启/日志风暴/资源耗尽**：必须退避+上限+崩溃循环停止；不因一次成功无限重置；日志/重启有界；用户可重试/停用；安全模式不自动循环。
- **故障扩散/误判整套回滚**：单表面故障不能触发整套主题事务/其他 worker 重启；只有必需表面重试耗尽才 recover；可选只停/降级；不能把 input 不可用当桌面主题失败；不能把暂停当故障。
- **worker 自切 route / fallback 后回滚错**：必须只由 Supervisor 按 policy 切；fallback 成功后重启不得误判损坏/回滚到失败 route；Previous/Profile/generation 不变。
- **失败态写入 Previous / 清错 Previous**：recover rollback 清 Previous、手动回滚成功更新 Previous、recover fallback 不动 Previous、失败态永不进 Previous；实现若混用会破坏“回到上一主题”；§13.2-4 需统一表述。
- **把未提交的 recover/fallback 当成功**：fallback 未到 Committed 不算成功；未提交不提升失败代；重启按 pre/旧态/安全态；不半恢复。
- **Supervisor 崩溃后孤儿/误杀**：Job 必须由 Supervisor 持有；`KILL_ON_JOB_CLOSE`；重启清理只限本产品 worker；绝不触碰 WeaselServer/TSF/无关进程；输入法继续可用；自启关闭时不自动拉起要说明。
- **输入法被误当 worker 重启/停用**：Supervisor 不得启停 WeaselServer/TSF/宿主；输入法异常只状态/提示；安全模式/recover 不阻塞打字；用户显式停 input 也不是停服务；部署窗口不丢已上屏文本。
- **安全模式不可用/不透明**：停非必需后必须保住输入法与 Explorer、壁纸静态/基线、无黑屏/透明拦截窗、有诊断/恢复入口；不能“安全模式反而更糟”；不无限重试。
- **用户操作与自动恢复竞态**：重试/停用/新 apply/手动回滚与自动 recover/backoff 并发 → 双写/双 worker/状态错乱；必须经 OpGate/UC-14 串行或拒绝；不交错。
- **心跳正常但渲染卡死被误判健康**：需首帧/帧龄/错误证据；避免“进程在=正常”；降级标注；必要时恢复。
- **崩溃循环阈值/退避实现与基线不一致**：需 06 实测校准；文档/UI 不写未测数字；不承诺“秒级恢复”。
- **desktop-trial/Stage/layout-edit 与 recover 冲突**：TrialHold 拒绝 live 写，不能绕过/结束试用；EditHold 拒绝写；Stage 与 recover 按 OpGate 串行；不得并发。
- **Q2/Q3 input 可用性、Q8 多屏、D04 动态壁纸、Q9 自启**等未定项被实现写死；本稿已标明待定。
- **范围漂移**：把 fallback 变成新 generation/换主题、把可选表面自动走 recover、把 worker 崩溃当 UC-03 整主题回滚、把安全模式做成停输入法，都会越过既定语义；本稿明确边界。

### 13.5 依赖

- 上游：01（UC-06/REQ-CORE-04/REQ-APPLY-03/NFR-REL-01/V1-06）、02（WorkerInstance/ApplyTransaction/recover/fallback/Active 字段/安全模式/Previous 规则）、03（检测/退避/Job/协议/recover 流程/启动恢复/超时/互斥）、04（各表面健康证据/fallback 能力/输入法特例/壁纸静态兜底）、05/06（测试矩阵/故障注入/实测校准）。
- 下游：Theme Manager/CLI 的状态/重试/停用/安全模式入口（Q9/D16）；UC-13 重启恢复；UC-03/04/05/16 的边界；06 I-04/I-31/I-10/I-34 等。
- 需用户/lead 拍板/统一：§13.2 的 1–11（尤其可选表面重试/fallback、自动重启 Active 写入、recover rollback 的 Previous/Profile 规则、必需表面停用、desktop-trial 期间 live 故障、安全模式细节、`recover` 未提交启动恢复）；Q2/D18、Q3、Q8/D08、Q9/D16、Q5、D04/D13 等。

## 14. 变更记录

| 版本 | 日期 | 变更 |
| --- | --- | --- |
| v1.0 | 2026-12-26 | 初稿：按 00 模板与 v0.3 口径，从 01 UC-06/12 J5/13 压缩稿扩写为独立详细设计；覆盖检测/归因、有界退避与崩溃循环、`recover` fallback/rollback/安全模式、可选表面停降级、input 特例、用户重试/停用、Supervisor 崩溃与 Job 回收/重启、事务/op 边界、GWT、待确认与需 lead 统一点。未改 01–13 其他文件；GWT 均未执行 |

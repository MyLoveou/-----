# 数据模型 · 运行态 JSON Schema 与夹具（v1.0）

> 2026-12-27 · 只读设计数据；不是产品代码/内核实现/协议；不构建、不安装、不运行产品、不实测。
> 配套：[14 数据模型详细设计](../14-数据模型详细设计.md) · [01 主题源与编译产物](01-主题源与编译产物.md) · [02 用户状态与偏好](02-用户状态与偏好.md) · [03 事务预览与运行态](03-事务预览与运行态.md) · [02 领域模型](../02-领域模型与数据契约.md) · [03 架构](../03-系统架构与进程协议.md)。

## 1. 本目录

| 路径 | 内容 |
| --- | --- |
| `schema/runtime-state.schema.json` | **Draft 2020-12**；`$id = https://themepack.invalid/schema/runtime-state.schema.json`；根为 `$defs` 目录（67 个定义）。覆盖运行态核心实体与辅助类型，不含 ThemeSource/pack/plan/IPC schema（作者/编译产物字段模型见 01 章，正式 schema 由 05/内核冻结）。 |
| `fixtures/*.valid.json` | **16 个有效夹具**（必交核心实体 + 额外场景）。 |
| `fixtures/invalid/*.invalid.json` | **5 个负例**（都应被拒绝）。 |
| `validate.py` | **仅校验 schema/fixtures 的文档脚本**，不是产品代码；含 48 条内存不变量探针。 |

## 2. 校验方式与真实结果

环境：Windows；Python 3.14.6；`jsonschema` 4.26.0。从工作区根 `D:\Project\灵感项目` 运行：

```powershell
python "桌面主题包/设计/数据模型/validate.py"
```

2026-12-27 实际结果（exit code 0）：

```text
schema 合法；$defs 67；本地 $ref 可解析
valid fixtures:   16/16 passed
invalid fixtures: 5/5 rejected as expected
invariant probes: 48/48 as expected
RESULT: OK
```

说明：这是对 JSON Schema 与夹具的机器校验；**不**代表产品已实现、内核已通过、性能/安全/兼容已实测。`validate.py` 生成于本次设计，仅依赖 Python 标准库 + `jsonschema`。

## 3. 校验什么、不校验什么

- **校验**：单文件/单实体形状、required、类型、枚举、格式（ID/hash/时间/路径）、`additionalProperties:false`（写入/夹具严格）、局部条件（如 Stage 不带 trial、desktop-trial 必带 trial/无 input harness/surfaces 非空、`surface.degrade` trigger 非 client、`degraded` 派生、`disabledSurfaces ∩ bindings = ∅`、Previous active 的包装/反链、Geometry 完整对象等）。
- **不校验（留给内核/校验器/状态机）**：状态迁移序列、OpGate、CAS/revision/epoch 单调、文件存在/引用完整性、package pin/GC、跨文件/跨时刻一致性、`target` 按 kind 的必填、uninstall `steps` 非空、`surfaceGenerations` 键 ⊆ `surfaces[]`、`frames[].generation` 真源、Preview 帧实际来源、外部快照/digest 算法、权限/ACL/安全策略。
- **读取兼容**：写入/夹具严格；**读取同版本时忽略未知字段**（不据此改写原文件/不丢原文件）；更高版本 → `E_STATE_VERSION_UNSUPPORTED`；pack/plan 更高 → `E_PACK_FORMAT_UNSUPPORTED`。损坏走 `.bak`/安全模式，不半解析。

## 4. 核心定义（`$defs`）与文件映射

`$defs` 共 67 个；17 个必交核心定义：`Profile`、`ActiveState`、`PreviousState`、`Baseline`、`UserPreferences`、`TransactionJournal`、`TransactionPre`、`LiveMutation`、`LiveMutationPre`、`PreviewSession`、`PreviewHarness`、`ExternalSnapshot`、`Degradation`、`ResolvedBinding`、`Geometry`、`ErrorObject`、`Diagnostic`。辅助定义：ID/hash/时间/枚举、`OptionValue`/`GeometryOffset`/`GeometrySize`、`ActiveSnapshot`、`ProfileSnapshot`、`TransactionTarget/Result/Step`、`LiveMutationRequested/Result/PreActive/PreTarget`、`PreviewImageRef/Frame/Metric`、`TrialRestorePoint/PreviewTrial`、`ActiveBindingConsistency`、`TransactionProfileChange` 等。

| 实体（文件/位置） | 定义 | 主要约束/决策 |
| --- | --- | --- |
| `profiles\<themeId>\default.json` | `Profile` | `profileFormatVersion:1`、`profileId`、`themeId`、`revision`、`presetId`、`overrides`、`disabledSurfaces`（可缺席，默认 []）、`updatedAt`；`overrides` 只允许合法 OptionId；geometry 为**完整内联对象**（v1 不支持引用）；`revision`≥0（首次写 1）。 |
| `state\active.<sessionId>.json` | `ActiveState` | `stateFormatVersion:1`、`kind:"active"`、`sessionId`、`userSidHash`、`stateEpoch`、`themeId`/`themeVersion`/`generation`、`profileId`/`profileRevision`/`presetId`/`resolvedProfileDigest`、`enabled`、`safeMode`、`disabledSurfaces`、`bindings`、`degradations`、`transactionId`、`appliedAt`、`lastHealthyAt`（可 null/可选）；`updatedAt` 仅可选兼容。`disabledSurfaces ∩ bindings = ∅`；`degradations` 与 binding 可并存（fallback）。 |
| `state\previous.<sessionId>.json` | `PreviousState` | 顶层 `stateFormatVersion:1`、`kind:"previous"`、`capturedAt`、`stateEpoch`、`replacedByTransactionId`、`active`（`ActiveSnapshot` 核心快照，含 sessionId/userSidHash，不含 `stateFormatVersion`/`kind`/`updatedAt`）、`profileSnapshot`、`externalSnapshots`；`previous.stateEpoch == active.stateEpoch`；Profile 冻结时当前值；不写失败态；不含 worker/PID/日志。 |
| `state\baseline.json` | `Baseline` | `baselineFormatVersion:1`、`kind:"baseline"`、`baselineId:"bl-<ULID>"`、`userSidHash`、`capturedAt`、`captureComplete`、`source:"first-takeover"`、`externalSnapshots[]`（`ExternalSnapshot`）、`externalDigest`（可 null；opaque，算法由 provider/内核定）、`gaps[]`；`captureComplete=true`⇒gaps 空、externalDigest 非空；v1 不可变/不更新。 |
| `state\preferences.json` | `UserPreferences` | `preferencesFormatVersion:1`、`userSidHash`、`updatedAt`、`autostart{desired,suppressedByExit}`、`motion{mode}`（follow-system/reduce/off）、`fullscreen{autoYield}`；缺失=默认（desired true、suppressed false、follow-system、autoYield true）；Q4/Q9 默认待产品确认。 |
| `transactions\<txId>.json` | `TransactionJournal` | `txFormatVersion:1`、`kind`（apply/rollback/recover/disable/restore-baseline/uninstall）、`state`（Validating/Preparing/Committing/HealthChecking/RollingBack/Committed/Aborted/RolledBack/Failed）、`txId`、`sessionId`、`target`、**`preRef`**（规范名；`target.previousSnapshotRef` 兼容同值）、`result?`、`error?`（失败终态必填；Committed 不得有）、`restoreGaps[]`、`steps[]`、`warnings[]`、`completedAt?`、`createdAt`/`updatedAt`。 |
| `transactions\<txId>.pre.json` | `TransactionPre` | `txFormatVersion:1`、`txId`、`kind`、`sessionId`、`capturedAt`、`active`/`previous`/`profile`（旧值，可为 null）、`externalSnapshots`、`configDigests`、`flags?`；Validating 写一次、只读；`preRef` 指向它；缺失按恢复错误处理。 |
| `state\ops\<opId>.json` | `LiveMutation` | `opFormatVersion:1`、`opId`、`kind`∈{profile.apply,surface.rebuild,surface.retry,surface.setEnabled,**surface.degrade**}、`trigger`（client/health/startup；缺省 client；surface.degrade 必填且仅 health/startup）、`state`、`expectedRevision?`、`targets`、`requested`、`preSnapshotRef`、`result?`、`error?`；`surface.degrade` 仅可选 worker 表面+有 binding；`surface.retry` 不改 Profile、不换 route。 |
| `state\ops\<opId>.pre.json` | `LiveMutationPre` | `opFormatVersion:1`、`opId`、`kind`、`capturedAt`、`trigger?`、`profile`（旧完整 Profile 或 null）、`active`（旧 Active 子集 `stateEpoch/enabled/disabledSurfaces/bindings/degradations/profileRevision/resolvedProfileDigest` + 可选 transactionId/lastHealthyAt）、`configDigests`、`target`；用于回滚受影响 worker/Profile/Active，不重放 Profile。 |
| `previews\<previewId>\session.json` | `PreviewSession` | `previewFormatVersion:1`、`previewId`、`sourceSessionId`、`target`（stage/desktop-trial）、`status`（preparing/active/updating/ended/failed）、`generation`（可 null）、`lastGoodGeneration?`、`pendingGeneration?`、`surfaceGenerations?`、`surfaces[]`（**仅 wallpaper/widgets/pet**）、`degradedSurfaces[]`、`harnesses[]`（U6）、`trial?`（仅 desktop-trial）、`frames[]`（含 `stale`）、`diagnostics[]`、`metrics[]`、`degraded`（派生）、`expiresAt`、`endReason?`、`endedAt?`、`createdAt`/`updatedAt`；Stage 无 trial；desktop-trial 必有 trial、harnesses 空、surfaces 非空。 |
| Preview harness | `PreviewHarness` | `harnessId`（`weasel-theme-preview` 等）、`kind:"input-preview"`、`capability:"input.preview.native"`、`status`（preparing/active/failed/unsupported）、`version?`、`generation?`、`lastGoodGeneration?`、`error?`、`reasons?[]`、`startedAt`/`updatedAt`；仅 Stage input，**不是** provider capability/WorkerInstance/target。 |
| desktop trial | `PreviewTrial` / `TrialRestorePoint` | `startedAt`、`restorePoint{capturedAt, active: ActiveState（必填非 null）}`、`pausedLiveWorkerIds?[]`；仅 `target:"desktop-trial"`；需要健康 live Active（UC-16 §4）；不写 Active/Profile/Previous。 |
| 运行态错误等 | `ErrorObject`、`Diagnostic`、`SourceRef`、`Origin`、`Degradation`、`ResolvedBinding` 等 | 沿用 02 §7.4/§8；新增错误码 `E_APPLY_BASELINE_INCOMPLETE`（APPLY，retryable=false）；其余错误码见 02 §8.1（本 schema 只校形状，不封闭错误码枚举）。 |

**其它 schema 级/契约裁决**：
- `txFormatVersion:1` 采纳；`preRef` 为 v1 规范名（旧 `previousSnapshotRef` 进 `target` 作兼容同值）；`TransactionTarget` 字段集允许按 kind 解析，**按 kind 必填由内核/14 §5/03 章保证**（schema 仅字段集/类型）。
- `userSidHash` 统一命名（`userIdHash` 不采用）；Preferences/Baseline/Active/Previous 同值（SID 的 `sha256:<hex>`）。
- `GeometryRef` 不采纳（只接受完整内联 Geometry；`disabledSurfaces` 等 schema 的宽松项按“缺失按默认/兼容”处理；写入者应写全）。
- `trial.restorePoint.active` 必填且非 null；desktop-trial 仅在已有健康 live Active 时允许；无 live/不健康只能 Stage（UC-16 §4）。
- `profileRetentionReason` 三值枚举：`removeProfile-false`/`other-generation-installed`/`active-or-previous-reference`；`profileRetained` 为 true 时给出；`removeProfile=false` 也保留并置 reason。
- `TransactionProfileChange` 允许 preset-only（`presetId` 可选、`changes`/`overrides` 二选一且不得同时）；`LiveMutationRequested`/`LiveMutation` 的 profile.apply 语义同；完整值仍由内核按 OptionSchema 校验。
- `surface.degrade` 的 `trigger` 只能 health/startup；`surface.setEnabled` 等 op 的 trigger 为 client；`surface.setEnabled(true)` 成功清 degradation、`surface.setEnabled(false)` 保留既有 degradation（可并存）；`surface.retry`/`surface.degrade` 不改 `lastHealthyAt`/`appliedAt`/`transactionId`（`stateEpoch+1` 仍写）；自动同 route 重启不写 Active。
- 预览 `generation` 可与 live 同 hash（`previewId`/worker/命名空间独立）；`pendingGeneration` 为候选、`lastGoodGeneration` 为最近确认好代；`degraded` 为派生（有 degradedSurfaces 或失败/unsupported harness 才 true）；Stage 可 surfaces=[] 仅 harness。
- preview `metrics[].surface` 允许 input（harness 采样）；`frames[].imageRef.sha256` 为裸 64 hex（无 `sha256:` 前缀）；`preRef`/`snapshotRef` 使用相对 POSIX 路径（磁盘映射由内核处理）。
- `PreviewSession.harnesses`、`disabledSurfaces`、`lastHealthyAt`、`updatedAt` 等宽松必填：**读取可缺席/为空；写入推荐写全**；schema 允许缺席以容错。严格 by-kind required（`uninstall.steps`、`target.*` 等）由内核/14 保证，schema 不据此拒绝合法早期 journal。

## 5. Fixtures

### 5.1 有效（16；全部通过）

`profile.valid.json`（Profile）、`active.valid.json`（ActiveState）、`previous.valid.json`（PreviousState）、`baseline.valid.json`（完整 Baseline）、`baseline-incomplete.valid.json`（`captureComplete:false` + gaps）、`preferences.valid.json`（UserPreferences）、`transaction-journal.valid.json`（apply journal）、`transaction-pre.valid.json`（apply pre）、`transaction-journal-restore-baseline.valid.json`（U5 flags/restore gaps）、`transaction-journal-uninstall.valid.json`（steps/Profile 保留）、`live-mutation.valid.json`（surface.degrade + health）、`live-mutation-pre.valid.json`（degrade pre）、`live-mutation-profile-apply.valid.json`（profile.apply）、`preview-stage.valid.json`（Stage + input harness）、`preview-stage-input-failed.valid.json`（harness failed/old frame stale）、`preview-desktop-trial.valid.json`（desktop-trial + trial + restorePoint Active）。

### 5.2 负例（5；全部被拒绝）

| 文件 | 拒绝原因 |
| --- | --- |
| `invalid/profile-missing-revision.invalid.json` | Profile 缺必填 `revision` |
| `invalid/active-unknown-property.invalid.json` | ActiveState 未知字段（`additionalProperties:false`） |
| `invalid/preview-input-surface.invalid.json` | `input` 进入 PreviewSession.surfaces[] |
| `invalid/preview-trial-input-harness.invalid.json` | desktop-trial 带 input harness |
| `invalid/live-mutation-degrade-client-trigger.invalid.json` | `surface.degrade` 由 client 触发 |

另有 48 条内存探针（不落盘）：重复 binding、input 入 surfaces、degrade client、stage 带 trial、Previous active 包装字段、Baseline 完整性与缺口矛盾、degraded 无原因、preRef 反斜杠、几何引用被拒、缺 `motion`、未知顶层字段、`profile.apply` 缺 expectedRevision 等。

## 6. 与 14/02/03 的关系与待同步

- **14** 是本数据模型的总览/U 裁决/追溯；01–03 章是字段级正文；本目录是运行态机器 schema。若 schema 与 14/章节冲突，以 **14 + 章节** 的裁决为准并改 schema/fixtures（重新跑 `validate.py`）；若 14 未覆盖，以 schema 的 description 为准并回写 14。
- **02/03 旧表述**：`surface.degrade`、`txFormatVersion`/`preRef`、`UserPreferences`、`PreviewSession.harnesses/trial`、`Baseline` 字段/flags、`E_APPLY_BASELINE_INCOMPLETE`、`userSidHash` 统一、GeometryRef 废弃、trial active 非 null、Stage 预览结束次序等需回写 02/03/05/01/12/UC（清单见 14 §11）。本轮已同步 01/02/03/13/00/README/决策记录中与本轮裁决直接相关的部分；未逐字改写的旧句以 14 为准。
- **未覆盖/留待内核**：ThemeSource/pack/plan/IPC schema；`LayoutEditSession` 机器 schema（字段在 03 章 §6）；`PackRecord`/status/事件 shape（02 章 §7、03 章 §7）；OpGate/TrialHold/EditHold 算法；`target`/`result` 的按 kind 必填；Preview 帧真实来源；外部快照/digest 算法；任何性能/安全/兼容实测。
- **变更流程**：改 schema 字段/约束 → 先改 14/章节裁决 → 同步 fixtures/validate.py → 重跑 → 更新 02/03/05 与受影响 UC/REQ（新增必做语义必须回 01）。本文件不授权实现/构建；内核阶段按 06 的 M0 再验证。

## 7. 版本记录

- **v1.0（2026-12-27）**：首版 schema/fixtures/校验；67 `$defs`、16 valid、5 invalid、48 探针；纳入 `txFormatVersion:1`、`preRef`、`surface.degrade`、`PreviewHarness`/`PreviewTrial`、`UserPreferences`、Baseline 字段、`E_APPLY_BASELINE_INCOMPLETE`；`userSidHash` 统一；GeometryRef 不采纳；trial active 必须 ActiveState；profileRetentionReason 三值枚举；profileChange 允许 preset-only。未做产品实现/实测。

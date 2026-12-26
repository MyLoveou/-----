# ThemePack.FakeWorker（S0 测试用 fake worker）

**这是 S0 原型用的测试替身，不是真实 provider。** 它只通过命名管道与 Supervisor 交互，并在
`THEMEPACK_FAKE_EXTERNAL_DIR` 下写 `<surface>.json` 作为“外部外观”的假替身；不接真实壁纸、桌面窗口、
输入法、注册表、系统配置或网络。管道 server、ACL、Job Object、超时与重试都由 Supervisor 负责。

- 目标框架：`net10.0-windows`；只引用 `ThemePack.Core`。
- 入口：`Program.cs`；契约常量：Core `Constants/Fake/FakeWorkerEnv.cs`、`Constants/Fake/FakeFaults.cs`。

## 目录结构

- `Program.cs`：进程入口（启动故障检查 → 加载配置 → 日志 → 连接管道 → 运行会话）。
- `Constants/`：`WorkerExitCodes`（退出码）、`WorkerStates`（状态字面量）、`FakeWorkerLimits`（超时/缓存/行长上限）、`FakeWorkerEnvironmentRequirements`（surface 正则模式与必填变量清单）。
- `Options/`：`FakeWorkerOptions`、`FakeWorkerOptionsLoader`（环境变量读取/校验/脱敏清单）。
- `Models/`：一个 DTO/快照一个文件（describe/prepare/commit/applyDelta/pause/resume/health/stop 的 payload、
  `FakeExternalState`、`GenerationSnapshot`、`ConfigSnapshot`）。
- `Protocol/`：`WorkerReply`、`OutboundEvent`、`OperationOutcome`、`RawJson`、`PayloadCodec`、
  `WireMessageFactory`（envelope/事件/成功 payload 构造）。
- `Session/`：`FakeWorkerSession`（读循环、路由、串行化状态变更与出站发送）、`HandshakeRunner`
  （hello/welcome 握手）、`TransportChannel`（写锁、sequence、stop ack、关闭清理）；
  `Session/Handlers/` 按业务动作拆分 prepare/commit/rollback/applyDelta/pause-resume。
- `State/`：`WorkerState`（状态机与覆盖式暂停原因）、`ReplyCache`（重复 messageId 的终态缓存）、
  `MutationQueue`（按接收顺序串行的异步链）。
- `Faults/`：`FaultErrors`（故障注入的固定错误对象）；`Logging/`：`WorkerLog`、`SecretRedactor`；
  `Storage/`：`ConfigReader`、`ExternalStateStore`；`Utilities/`：`EnvReader`、`WorkerErrorFactory`。
- `tools/check-function-length.py`：保守统计方法/构造函数/属性跨度（签名到闭合花括号/分号，含中间注释与空行），
  用于校验全部函数 ≤50 行。

## 构建与运行

```powershell
$env:DOTNET_ROOT = '<themepack>\.tools\dotnet'
& "$env:DOTNET_ROOT\dotnet.exe" build src\ThemePack.FakeWorker\ThemePack.FakeWorker.csproj -c Debug
```

产物：`src\ThemePack.FakeWorker\bin\Debug\net10.0-windows\ThemePack.FakeWorker.exe`。
**注意**：这是 framework-dependent apphost。本机全局 dotnet 只有 .NET 6/8 runtime，私有 .NET 10 runtime 位于
`<themepack>\.tools\dotnet`；启动 worker 的进程（Supervisor/tests）环境里必须有 `DOTNET_ROOT` 指向它
（子进程继承 env），否则 `ThemePack.FakeWorker.exe` 会在启动前因找不到 runtime 失败。

## 环境变量（`FakeWorkerEnv` 常量）

| 变量 | 必填 | 说明 |
| --- | --- | --- |
| `THEMEPACK_WORKER_PIPE` | 是 | Supervisor 预建的管道名（不含 `\\.\pipe\`）。**不进日志/消息**。 |
| `THEMEPACK_WORKER_ID` | 是 | 写入 `hello` 与所有消息的 `workerId`/`from`。 |
| `THEMEPACK_WORKER_BOOT_ID` | 是 | 写入 `hello.payload.bootId`。 |
| `THEMEPACK_WORKER_SURFACE` | 是 | `[A-Za-z0-9_-]{1,64}`；用于 capability `fake.<surface>`、外部状态文件名 `<surface>.json`。 |
| `THEMEPACK_WORKER_PROVIDER_ID` | 是 | `hello.payload.providerId` 与 `describe.providerId`。 |
| `THEMEPACK_WORKER_PROVIDER_VERSION` | 是 | `hello.payload.providerVersion` 与 `describe.providerVersion`。 |
| `THEMEPACK_WORKER_ROLE` | 是 | 必须精确为 `live`；`preview`/其它值直接退出 2（S0 不实现 preview）。 |
| `THEMEPACK_WORKER_SESSION` | 是 | 与 welcome 的 `sessionId` 核对；若 welcome 携带 `sessionId` 且不同则退出 2。S0 固定 `"1"`。 |
| `THEMEPACK_FAKE_EXTERNAL_DIR` | 是 | 外部状态目录（Supervisor 的 data root 下）；worker 只写该目录下的 `<surface>.json` 与同目录临时文件。目录缺失时在首次写入时创建。 |
| `THEMEPACK_FAKE_FAIL` | 否 | 单个故障名（见下表）；未知值不生效。 |
| `THEMEPACK_FAKE_LOG` | 否 | 追加 JSONL 日志路径（父目录可自动创建）；缺省不写文件日志。 |

缺失/非法必填 env：stderr 只输出变量名（不输出值），退出 2，不连接、不写任何外部状态。
`hello` 的 `capabilities` 固定为 `[{id:"fake.<surface>",version:"1.0.0"}]`，`configFormats` 为
`[{kind:"fake-config",versions:["1"]}]`；**不含 token/nonce/session**。

日志对每一行做脱敏：管道名与名字含 `TOKEN/NONCE/SECRET/PASSWORD/CREDENTIAL/AUTH` 的 env 值替换为
`<redacted>`；不打印 env、welcome、请求 payload、配置路径或异常 message（管道异常只记录类型名）。
stderr 只输出 warning/error 与启动/握手/故障摘要。

## 退出码

| 码 | 含义 |
| --- | --- |
| 0 | 收到 `stop` 并回 `{stopping:true}` 后关闭管道退出。 |
| 1 | 未收到 `stop` 时管道 EOF / 读写 IO 终止。 |
| 2 | 启动失败：缺 env、非法 role/surface、连接超时/失败、握手失败/超时/被拒、身份/会话不符、`crash-on-start`、`bad-json`。 |
| 4 | 握手后从 Supervisor 读到空行 / 坏 JSON / 超大行（>4M 字符）。 |
| 13 | `crash-before-commit`：不写外部状态、不回响应，直接退出。 |

`crash-on-start` 在连接前退出 2；`bad-json` 连接成功后第一行写 `{"protocolVersion":`（非法 JSON）再退出 2。

## 协议要点

- 传输：`NamedPipeClientStream(".", pipe, InOut, Asynchronous)`，连接超时约 5s；`StreamReader`/`StreamWriter`
  UTF-8 **无 BOM**、`NewLine="\n"`、`AutoFlush`；读循环用 `TpJson.Deserialize<WireEnvelope>`，写出用
  `TpJson.Options` + `TpJson.ToElement`。握手等待 welcome 的超时 10s。
- 发送：所有出站消息在同一把写锁下 `++sequence` 并写出，因此 `sequence` 严格按线上顺序 +1（hello = 1）。
  `from=workerId`、`to="supervisor"`、`workerId` 恒填；`sentAt` 填写。`messageId=Ids.NewMessageId()`；
  响应 `kind=response, replyTo=<request.messageId>, correlationId=<request.correlationId>`；
  事件 `kind=event, event=..., generation=<相应 generation>`。
- 并发：读循环对每个请求异步处理。`health`/`describe`/未知方法/`stop` 不进状态队列，始终可响应；
  `prepare/commit/rollback/applyDelta/pause/resume` 按**接收顺序**串成一条异步链并持有
  `SemaphoreSlim(1,1)`，因此流水线发送的 prepare→commit 不会乱序，hang 也不会阻塞 health/stop。
- 状态：`Idle` → prepare 成功 → `Ready` → commit 成功 → `Active`；`pause/resume` 按原因集合推导 `Paused`
  或 `Active`/`Ready`/`Idle`；`rollback(restore)` → `Active`，`rollback(null)` → `Idle`。
  prepare/commit 成功按字面将状态置为 Ready/Active（包括此前已有 pause reasons 的简化边界情形）。
- 事件：`state` 只在成功迁移后发（commit 成功必发 Active）；`firstFrame` 仅 commit 成功后、且在响应与
  state Active 之后发（`first-frame` 故障时不发）；**不主动发心跳 health/metrics/log/error 事件**，也不重复
  发 `error` 事件。请求失败只走 `response.error`。未知事件/响应来向被忽略并记日志。
- 重复 `messageId`：对 6 个状态变更方法缓存最近 128 个**已完成**终态响应；重放同一 messageId 只重发原
  响应（新 messageId/sequence，不重新执行、不重发事件）。挂起中的重复请求不保证合并。只读方法不缓存。

### 方法一览

| 方法 | 行为 |
| --- | --- |
| `describe` | 固定描述：`{providerId,providerVersion,node:"fake",capabilities:[{id:"fake.<surface>",version:"1.0.0"}],modes:["live","preview"],reloadMode:"new-worker",applyModes:["in-place","rebuild"],layoutEdit:false,outputs:["fake"],a11y:false}`。不受 fault 影响。 |
| `prepare` | 先判注入故障；再要求 envelope `generation` 非空、`payload.mode` 为空或 `live`、`routeId`/`configDigest`/`configPath` 非空、`configPath` 存在且可解析为 **JSON object**（不校验 configDigest 与文件内容一致，不解释 options）。成功发 `state Ready` 再回 `{prepared:true,generation,routeId,configDigest,loadedAssets:[]}`。失败不改变已有 prepared/active。 |
| `commit` | 先判注入故障；再要求存在 prepared 且 `generation`/`routeId`/`configDigest` 全部匹配。成功后**先写外部状态**，回 `{committed:true,generation,routeId,configDigest,visible:true}`，发 `state Active`，再发 `firstFrame`（`monitor-1`, `frameTimeMs:1.0`）。 |
| `rollback` | `payload.restore` 存在：用 restore 的 `generation/routeId/configDigest` 更新当前值并写外部状态（`themeId/themeVersion` 从 restore.ConfigPath 可读时读取，否则空）；回 `{restored:true,generation:<restore gen>,visible:true}`。`restore` 为 null/缺省：写 cleared 外部状态；回 `{restored:true,generation:null,visible:false}`；清空当前状态到 Idle。保持进程。 |
| `applyDelta` | 要求有 active 或 prepared；按 payload（缺失时用 envelope）generation 匹配当前 generation，否则 `E_APPLY_STALE_GENERATION`。`rebuild:true`：不要求 base；`configDigest` 非空；成功回 `{rebuilt:true,configDigest}`。in-place：`baseConfigDigest == 当前 configDigest`；成功回 `{applied:true,configDigest}`。成功后把当前 digest 更新为新值并同步更新外部 JSON 的 `configDigest`（保留 generation/routeId/themeId）；失败不写外部、不改内存。**fake 不真正应用值/不解析 pointer**。 |
| `pause` / `resume` | **覆盖式**：两者都把 effective 原因集合替换为 `payload.reasons`（去重）。`pause` 回 `{paused:<reasons 非空>,effectiveReasons:[...]}`；`resume` 回 `{resumed:<reasons 为空>,effectiveReasons:[...]}`。`effectiveReasons` 按 ordinal 排序。幂等。envelope 带 generation 且与当前不符时回 `E_IPC_STALE_GENERATION`（不修改集合）。 |
| `health` | 恒 `{status:"healthy",generation?,routeId?,lastHeartbeatAt:<now>,missedHeartbeats:0}`；无 prepare 时也 healthy（generation/routeId 省略）。不写外部。 |
| `stop` | 回 `{stopping:true}` 后关闭管道并退出 0；绕过状态队列，hang 中也能立即响应；重复 stop 不再回第二个 ack。 |
| 其它 | 回 `ok:false`，`error.code="E_IPC_METHOD_UNSUPPORTED"`，`surface` 填写；不发事件。不实现 `layout.*`。 |

`generation` 采用“当前生效代”：`active` 优先，否则 `prepared`。commit 要求 `prepared` 存在。rollback restore
会同时把 prepared/active 设为 restore 快照，因此 rollback 后可继续对该代 applyDelta。

### 故障注入（`THEMEPACK_FAKE_FAIL`，精确匹配 `FakeFaults` 常量；均先于状态校验）

| 值 | 行为 |
| --- | --- |
| `crash-on-start` | 不连接，退出 2。 |
| `bad-json` | 连接后第一行写非法 JSON，退出 2。 |
| `prepare` | 回 `E_WORKER_PREPARE_FAILED`，message `"fake prepare failure"`，stage `prepare`，surface，retryable false。 |
| `stale-generation` | `prepare` 回 `E_APPLY_STALE_GENERATION`（stage `prepare`）。 |
| `prepare-hang` | 不回复；持状态队列等待 60s 或取消；health/describe/stop 仍响应。不写外部。 |
| `commit` | 回 `E_WORKER_COMMIT_FAILED`，message `"fake commit failure"`，stage `apply`，surface，retryable false。不写外部。 |
| `commit-hang` | 不回复；等待 60s 或取消；health/stop 仍响应；不写外部。 |
| `crash-before-commit` | 不校验、不回响应、不写外部，立即退出 13。 |
| `first-frame` | commit 正常成功（响应 + state Active + 写外部），但不发 `firstFrame`。 |
| `apply-delta` | `applyDelta` 无论 in-place/rebuild 都回 `E_PROFILE_DELTA_FAILED`；不写外部。 |
| `rebuild` | 仅 `applyDelta` 且 `payload.rebuild==true` 时回 `E_PROFILE_REBUILD_FAILED`；in-place 正常执行。 |
| `rollback` | 回 `E_APPLY_ROLLBACK_FAILED`，message `"fake rollback failure"`，stage `apply`，surface，retryable false。 |

失败响应一律 `ok:false` + `error`（无 `payload`）；`error.details.reason` 给出稳定小写原因（如
`config-not-found`、`config-invalid-json`、`config-not-object`、`missing-generation`、`missing-route-id`、
`missing-config-digest`、`missing-config-path`、`unsupported-mode`、`invalid-payload`、
`base-config-digest-mismatch`、`no-active-or-prepared`、`route-mismatch`、`config-digest-mismatch`、
`generation-mismatch`、`envelope-generation-mismatch`）。错误 message 与 details 不含绝对路径、pipe、token。

## 外部状态（fake 的“外观”替身）

仅写 `<THEMEPACK_FAKE_EXTERNAL_DIR>\<surface>.json`；写入方式：同目录临时文件
`<surface>.<pid>.<guid>.tmp`（`FileOptions.WriteThrough` + `Flush(true)`）→ `File.Move(tmp, target, overwrite:true)`，
异常时清理临时文件。临时文件后缀是 `.tmp`，不会被 Supervisor 的 `*.json` 快照枚举抓到。

正常（commit / rollback restore / applyDelta 成功后）：

```json
{
  "surface": "wallpaper",
  "generation": "sha256:…",
  "routeId": "fake",
  "configDigest": "sha256:…",
  "themeId": "dev.themepack.s0.aurora",
  "themeVersion": "1.0.0",
  "writtenBy": "fake-worker",
  "writtenAt": "2026-12-27T02:00:00.000Z"
}
```

`themeId`/`themeVersion` 取自 prepare 时读取的 config 顶层字段（另兼容 `theme.id/version`、
`meta.themeId/themeVersion`）。applyDelta 只更新 `configDigest` 与 `writtenAt`，保留前述 generation/routeId/themeId。

`rollback` 且 `restore == null` 时写 cleared 文件（显式 `null`）：

```json
{
  "surface": "wallpaper",
  "generation": null,
  "routeId": null,
  "configDigest": null,
  "themeId": "",
  "themeVersion": "",
  "writtenBy": "fake-worker",
  "writtenAt": "2026-12-27T02:00:00.000Z",
  "cleared": true
}
```

首次 commit 前 / prepare、commit 失败 / prepare-hang、commit-hang、crash-before-commit / applyDelta 失败均不写
外部状态；`first-frame` 故障下 commit 已写（由 Supervisor 用 pre 快照恢复）。

## S0 边界与已知限制

- 仅 `role=live`；`preview` 不实现。`describe.modes` 仍按契约声明 `["live","preview"]`。
- 不实现真实渲染/首帧：`firstFrame` 只是 commit 成功后的协议事件（`frameTimeMs:1.0`）。
- 不加载 assets、不解析 theme tokens/options/pointer；`applyDelta` 只做代/摘要校验并记录新 digest。
- 不校验 `configDigest` 是否是 config 文件内容的哈希（Supervisor 负责物化与摘要）；只要求 configPath 是
  存在且可解析的 JSON object。
- 不发起后台心跳/health/metrics 事件；`health` 只响应请求，`lastHeartbeatAt` 为响应时刻。`missedHeartbeats` 恒 0。
- prepare/commit 在暂停原因存在时仍按字面进入 Ready/Active（S0 简化状态机；pause/resume 按覆盖式集合）。
- hang 故障等待 60s 后释放状态队列但**仍不回复**；期间 health/describe/stop 可响应，后续状态变更排队等待。
- 重复 messageId 只覆盖 6 个状态变更方法的已完成终态（最近 128 个）；不缓存 describe/health，亦不合并进行中的重复。
- 未接收 Supervisor 的 `deadlineMs` 做主动取消（超时由 Supervisor 判定并 stop/关 Job）。
- 不做管道/ACL/Job Object/客户端认证（Supervisor 侧职责）；不读取任何 token/nonce，管道名只用于连接与日志脱敏。
- 未在 FakeWorker 内写任何测试项目文件；开发期临时 smoke harness 放在系统 temp（不进仓库）。

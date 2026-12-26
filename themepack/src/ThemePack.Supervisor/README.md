# ThemePack.Supervisor（S0 Supervisor 基础设施）

本目录是 S0 Supervisor 的独立宿主、Worker 进程监管、控制管道、状态存储与进程/文件工具集。
`SupervisorRuntime`（写模型、事务、恢复、监控、控制处理）位于 `Runtime/`，本 README 只描述基础设施部分。

## 目录结构

| 目录 | 内容 |
| --- | --- |
| `Runtime/` | `SupervisorRuntime` 的 partial 分片（Core、Control、Transactions、Mutations、Recovery、Status、Workers、Observability 等）。 |
| `Hosting/` | 独立宿主：`Program.cs`（顶级语句入口）、`HostArguments.cs`（`--data-root` / `--faults` 解析）、`SupervisorHost.cs`（就绪输出、Ctrl+C/退出等待、启动停止流程）。 |
| `Options/` | `SupervisorOptions`：数据根目录、超时、控制面开关与 S0 故障注入表。 |
| `Workers/` | `WorkerPlan`；`WorkerProcess`（主文件 + `Handshake` / `Messaging` / `Protocol` / `ReadLoop` / `Lifecycle` 分片）；`WorkerStartEnvironment`（启动环境与进程信息）、`WorkerHelloValidator`（hello 校验）、`WorkerEnvelopeFactory`（请求/响应信封工厂）。 |
| `Control/` | `ControlServer`（当前用户命名管道服务端、token 认证、请求分派）与 `ControlClient`（连接、认证、串行请求）。 |
| `State/` | `StateStore`（主文件 + `Persistence` / `External` / `Baseline` 分片）：路径布局、状态/Profile/事务日志读写、伪外部快照、基线、解析配置寻址。 |
| `Utilities/` | `AtomicFile`、`JsonlLog`、`LocalIdentity`、`PathLocator`、`ProcessTree`、`ProcessMetric`、`ProcessMetrics`、`NativeJob`、`JobObject`、`PipeText`、`TokenComparer`。 |

所有文件仍使用 `namespace ThemePack.Supervisor`（`Hosting/Program.cs` 为顶级语句入口，不含 namespace），
因此 `SupervisorRuntime`、`ThemePack.S0Harness` 与测试的 `using ThemePack.Supervisor;` 无需改动。

## 约定

- **一文件一类型**：每个文件只声明一个类型；`WorkerProcess` 与 `StateStore` 使用 `partial` 按阶段分片，
  每片仍位于各自目录并以主文件为入口。`JobObject` 的 P/Invoke 结构保留为私有嵌套结构。
- **中文 XML 文档**：每个类型、字段（含私有字段）、常量、属性、构造函数与方法都有中文 `<summary>`；
  公开成员补齐 `<param>` 与 `<returns>`。构建开启 `GenerateDocumentationFile` 时零警告。
- **函数长度**：所有函数（含构造函数、表达式体属性、访问器与 lambda）从签名首行到闭合花括号/分号
  ≤ 50 行；当前最大 30 行（`WorkerProcess.ReadLoop.cs` 的 `HandleEvent`）。
- **工具集中**：路径/文件/进程/JSON 辅助统一放在 `Utilities/`；命名管道文本流的 UTF-8/缓冲/换行参数由
  `PipeText` 统一，token 定长比较由 `TokenComparer` 统一，Worker 启动环境与协议信封分别由
  `WorkerStartEnvironment`、`WorkerEnvelopeFactory` 统一，StateStore 的删除统一走 `AtomicFile.DeleteIfExists`。
- **契约不变**：公共类型/成员签名、namespace、日志事件名、JSON 字段顺序、超时、错误码与退出码均保持原样；
  新增辅助类型（`PipeText`、`TokenComparer`、`WorkerStartEnvironment`、`WorkerHelloValidator`、`WorkerEnvelopeFactory`、
  `HostArguments`、`SupervisorHost`）均为 `internal`，不扩大公共 API。

## 构建与测试

```powershell
$env:DOTNET_ROOT = '<themepack>\.tools\dotnet'
& "$env:DOTNET_ROOT\dotnet.exe" build src\ThemePack.Supervisor\ThemePack.Supervisor.csproj -v:minimal
& "$env:DOTNET_ROOT\dotnet.exe" test tests\ThemePack.S0.Tests\ThemePack.S0.Tests.csproj --nologo
```

独立宿主产物为 `src\ThemePack.Supervisor\bin\Debug\net10.0-windows\ThemePack.Supervisor.exe`，
就绪后向 stdout 输出一行 JSON（`ready`、`pid`、`dataRoot`、`controlPipe`、`controlPipeFile`、`controlTokenFile`、`note`）。

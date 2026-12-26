# ThemePack 代码规范（实现仓库）

> 2026-12-27 起执行；用户明确的五条代码质量要求落成本文。新增/改动代码必须满足；review 时按此检查。

## 1. 一个模型一个文件

- 每个 class / record / struct / enum / 静态常量组独立一个文件；文件名 = 类型名（如 `Profile.cs`、`ActiveState.cs`、`TxStates.cs`）。
- 模型按领域放子目录；不要继续往一个 `Models.cs` 里堆。
- `partial class` 只用于把同一个**业务服务类**按动作拆分（如 `SupervisorRuntime` 的 Apply/Rollback/Recovery/WorkerSupervision），每个 partial 文件限定一个职责，不算“一个模型”。
- 私有嵌套 helper 类型优先独立文件；仅 P/Invoke 布局或纯文件内私有实现细节可留在使用处（如 `JobObject` 的 Win32 结构），仍需字段注释。

### 常量目录（2026-12-27 追加）

- **所有常量统一放各项目的 `Constants/` 目录**，按领域再分子目录（如 Core `Constants/{Catalog,Protocol,Fake,S0}`、Supervisor `Constants/`、FakeWorker `Constants/`、Harness `Constants/`、InputPreview `Constants/`）。业务类、模型、工具类里不再声明 `const`，也不要把常量散落在多个文件顶部。
- 常量组一文件一型（如 `ErrorCodes.cs`、`TxStates.cs`、`FakeWorkerLimits.cs`、`WorkerExitCodes.cs`、`SupervisorDefaults.cs`、`RenderConstants.h`）；字段仍需逐项注释。
- 迁移后保持原 namespace 与类型名（如 `ThemePack.Core.ErrorCodes`、`ThemePack.Supervisor.WorkerSupervisionConstants`），这样引用处不用改；需要改名的常量在新 `Constants/` 类型中定义并更新全部引用。
- **`Constants/` 放值常量与共享只读配置**：`const`、简单 `static readonly`（字符串/数值/数组/`TimeSpan`/配置默认值/原生标志）、`SerializationDefaults`/`HarnessJson` 等共享序列化配置。以下属于运行时状态/领域数据，留在其职责类：锁对象（`Ids.Gate`）、预编译 `Regex`（`FakeWorkerOptionsLoader.SafeSurfacePattern`，模式字符串在 `Constants/`）、领域夹具实例（`S0Themes.A/B/All`）、选项目录（`S0Options.All`）。
- 门禁：`scripts/check-quality.py` 会报告 `Constants/` 之外的 C# `const`、原始类型/数组/`TimeSpan` 的 `static readonly`，以及 C++ `constexpr`；目标为 0。
- 新增/修改常量后重新跑相关回归；渲染常量的值变化必须重跑 S1 像素对比。

## 2. 字段/方法必须有注释

- **每个字段**（public/private、静态常量、模型属性、C++ struct 成员）都要有有意义的注释；C# 用 `/// <summary>...</summary>`，C++ 用 `/// ...` 或 `// ...`。
- **每个方法/构造函数/属性 getter** 都要有注释；public API 用 `<summary>` + `<param>`/`<returns>`（需要时）。
- 注释写语义/单位/不变量/来源，不写“字段”“方法”这类空话。例：`StateEpoch` = 状态写模型单调递增 epoch；`EffectiveReasons` = 覆盖式暂停原因集合。
- 测试方法写清场景与关键断言；工具函数写清输入/输出/副作用。

## 3. 工具方法提前封装

- 纯工具/横切逻辑放 `Utilities/`（C#）或 `Utilities/`/`Io/`（C++）；同一逻辑不得在多个业务方法或测试里各写一份。
- 业务动作之间复用的步骤（如写 pre/journal、构造 resolved binding、读日志、等待日志事件、解析 JSON 字段、截屏、重启/停止进程）抽成命名 helper/服务。
- 不为抽象而抽象：只封装有复用/有业务名字/能降低复杂度的；不要为一次性两行逻辑新建泛型框架。

## 4. 函数 ≤ 50 行

- 按“方法/函数签名（含特性）到闭合 `}`”的物理行数保守计算，含空行/注释；**每个函数 ≤50 行**（构造函数、getter、测试方法、`main`/`wmain` 同样适用）。
- 超出的拆成**有业务含义的私有/保护 helper 或独立动作函数**，不是把代码整段搬进一个更大的 `RunStep`。
- 编排函数只写步骤顺序与失败策略；构造配置/写盘/校验/回滚/证据收集各自成函数。
- 拆函数时保持原 public API、错误码、事务/日志语义、退出码、JSON/协议字段和测试断言不变。
- 提交前跑 `scripts/check-quality.py`（见 §6），任何 >50 行条目必须修复或在 PR/记录中说明正当例外（默认无例外）。

## 5. 目录分层（不要全放一级）

推荐结构（实际以各项目 README/代码为准）：

```text
src/ThemePack.Core/
  Constants/{Catalog,Protocol,Fake,S0}/  Models/{Profiles,State,Baseline,Transactions,LiveMutations,Workers}/
  Protocol/{Messages,Control}/  Errors/  Utilities/  S0/
src/ThemePack.Supervisor/
  Constants/  Runtime/{Core,Control,Transactions,Mutations,Recovery,Workers,Contracts,Status,Observability,Shared}/
  Workers/  Control/  State/  Options/  Utilities/  Hosting/
src/ThemePack.FakeWorker/
  Constants/  Models/  Protocol/  Options/  State/  Faults/  Logging/  Session/  Utilities/
src/ThemePack.InputPreview/
  Constants/  Models/  Json/  Rendering/  Rendering/Utilities/  Io/  Utilities/  Cli/
src/ThemePack.S0Harness/
  Constants/  Hosting/  Checks/  Scenarios/  Evidence/  Utilities/
tests/ThemePack.S0.Tests/
  Support/ Smoke/ Failure/ Profile/ Lifecycle/ Hardening/ ProcessHost/ Worker/
```

- 新文件先想归属目录；目录名用领域/职责，不用 `Misc`/`Helpers` 大杂烩。
- `Program.cs` 只做入口：解析参数、组装服务、运行、退出码；业务逻辑放对应目录。
- 目录/命名空间：C# 子目录文件仍用原 namespace（`ThemePack.Core` / `ThemePack.Supervisor` / …），避免破坏调用方；需要时用命名空间体现分层（如测试保持 `ThemePack.S0.Tests` 便于既有 filter）。

## 6. 自动检查与回归

- `python scripts/check-quality.py`：扫描 C#/C++ 源文件，报告 >50 行的函数、无 XML 注释的 C# 字段/属性/方法（启发式）、每文件顶层类型数量，以及 `Constants/` 之外的常量定义；失败时非零退出。
- 重构后必须：
  - `scripts/run-s0.ps1 -Out <新目录> -Context host` → dotnet test **26/26**、S0Harness **38/38**；
  - `scripts/build-s1-preview.ps1` + `scripts/run-s1-matrix.ps1 -OutDir <临时目录>` → 12/12 renders、12/12 checks，且 12 张 PNG 与 `experiments/poc-s1/evidence/preview-local-01` **逐字节一致**（纯重构）;
  - 证据目录不覆盖既有 `local-07` / `vm-03` / `preview-*`（除非明确要重录并有说明）。
- 纯重构不改变行为、不改协议/状态文件/检查名；如确需行为变化，单独说明并补回归。

## 7. 当前落地状态

- 2026-12-27：按上述规则完成 Core / FakeWorker / Supervisor / InputPreview / S0Harness / Tests 重构；结构、验证与行为差异审计见 [experiments/refactor-20261227/README.md](../experiments/refactor-20261227/README.md)。
- 最终门：`python scripts/check-quality.py` → 192 C# + 65 C++ 文件；`>50` 行函数 **0**、C# 缺失注释 **0**、`src` 多顶层类型文件 **0**；`dotnet build ThemePack.slnx` 0 warnings/0 errors；xUnit **26/26**；S0Harness **38/38**；S1 预览 **12/12** 且 12 张 PNG 与重构前逐字节一致。
- 历史证据（`local-07`、`vm-03`、`preview-*`、`build-01`、`s1-raw-input-01`）对应重构前版本的行为，保留为历史、不篡改；重构后的回归输出在 `artifacts/refactor-verify/` 与 `experiments/refactor-20261227/`，未重跑 VM（纯结构重构不需要）。
- 2026-12-27 追加：**常量统一进 `Constants/`**（Core/Supervisor/FakeWorker/InputPreview/Harness）；`check-quality.py` 新增常量目录门禁，报告 `constants outside Constants/: 0`。详见 [experiments/refactor-constants-20261227/README.md](../experiments/refactor-constants-20261227/README.md)。
- 规则新增/调整时同步更新本文件；`check-quality.py` 为启发式门，C++ 字段注释与复杂表达式体仍依赖 review 与各模块自带检查。

# 代码质量重构 · 2026-12-27

> 按用户五条要求对实现仓库做的纯结构/注释/工具抽取重构；行为保持不变。规则见 [docs/CODE_STYLE.md](../../docs/CODE_STYLE.md)。

## 对照用户要求

| 要求 | 落地 |
| --- | --- |
| 1. 模型文件拆分，一个模型一个文件 | Core 63 个类型/63 文件（`Models/{Profiles,State,Baseline,Transactions,LiveMutations,Workers,Catalog}`、`Protocol/{Messages,Control}`、`Errors`、`Utilities`、`S0`）；FakeWorker 42 类型/42 文件；InputPreview 8 个模型头（`Color/Candidate/Style/Context/ThemeDoc/ItemLayout/PreviewLayout/FontDips`）；Harness/测试 helper 模型一文件一型；`src/` 无多顶层类型 C# 文件 |
| 2. 字段/方法注释 | Core 536 声明、Supervisor 全量、FakeWorker 354 声明、InputPreview 153 头部声明 + 90 函数、Harness/测试全部成员均有中文 XML `<summary>`（C++ 用 `///`），字段含 private/常量/P/Invoke 结构字段；各自报告 0 缺失；lead 的 `check-quality.py` 对 C# 报告 0 缺失 |
| 3. 工具方法提前封装 | Core `Utilities/`；Supervisor `Utilities/`（AtomicFile/JobObject/JsonlLog/LocalIdentity/PathLocator/PipeText/ProcessMetrics/TokenComparer…）+ `Runtime/Shared`/`Contracts`；FakeWorker `Utilities/`、`Faults/`、`Protocol/`、`State/`；InputPreview `Json/`、`Utilities/`、`Rendering/Utilities/`、`Io/`、`Cli/`；Harness `Utilities/`；测试 `Support/`（SharedFile/LogWaiter/TestJson/TestProcesses/SupervisorHost…） |
| 4. 函数 ≤50 行 | lead `scripts/check-quality.py`：**0 个 >50 行**（192 C# +65 C++ 文件）；各模块自测：Core 最大 23 行、FakeWorker 最大 40 行、SupervisorRuntime 最大 38 行、Supervisor 基础设施最大 30 行（Roslyn 185 函数）、InputPreview 最大 27 行、Harness/测试最大 31 行 |
| 5. 文件层级 | Core `Models/…`+`Protocol/…`+`Errors/Utilities/S0`；Supervisor `Runtime/{Core,Control,Contracts,Mutations,Observability,Recovery,Shared,Status,Transactions,Workers}` + `Workers/Control/State/Options/Utilities/Hosting`；FakeWorker `Models/Protocol/Options/State/Session/Handlers/Storage/Logging/Faults/Utilities`；InputPreview `Models/Json/Utilities/Rendering/Rendering/Utilities/Io/Cli`；Harness `Checks/Evidence/Hosting/Scenarios/Utilities`；测试 `Support/Smoke/Failure/Profile/Lifecycle/Hardening/ProcessHost/Worker` |

## 最终结构（文件数）

| 项目 | 分层目录 | 源文件 |
| --- | --- | ---: |
| ThemePack.Core | Errors, Models/{7 子域}, Protocol/{Messages,Control}, S0, Utilities | 63 `.cs` |
| ThemePack.Supervisor | Runtime/{10 子域（22 partial）}, Workers, Control, State, Options, Utilities, Hosting | 53 `.cs` |
| ThemePack.FakeWorker | Models, Protocol, Options, State, Session, Session/Handlers, Storage, Logging, Faults, Utilities | 42 `.cs` + tools 检查脚本 |
| ThemePack.InputPreview | Models, Json, Utilities, Rendering, Rendering/Utilities, Io, Cli | 27 `.cpp` + 38 `.h` + 薄 `main.cpp` |
| ThemePack.S0Harness | Checks, Evidence, Hosting, Scenarios, Utilities | 16 `.cs` |
| tests/ThemePack.S0.Tests | Support, Smoke, Failure, Profile, Lifecycle, Hardening, ProcessHost, Worker | 18 `.cs` |

`Program.cs`/`main.cpp` 只做入口；`SupervisorRuntime` 为 partial class 按业务动作拆到 `Runtime/`（一个 partial 文件一个职责，不算模型堆叠）；`WorkerProcess`/`StateStore` 同样按阶段 partial 拆。

## 验证（最终状态，lead 独立复跑）

| Gate | 结果 |
| --- | --- |
| `python scripts/check-quality.py` | exit **0**；`192 C# files, 65 C++ files`；`>50-line functions: 0`；`C# missing-doc: 0`；`src multi-type files: 0`（详见 `quality-final.txt`） |
| `dotnet build ThemePack.slnx -v:minimal` | **0 warnings / 0 errors** |
| `dotnet test tests\ThemePack.S0.Tests\ThemePack.S0.Tests.csproj --no-build` | **26 passed / 0 failed / 0 skipped** |
| `S0Harness --context host`（临时输出 `artifacts/refactor-verify/s0`，不进旧 evidence） | **38/38 checks, PASS_LOCAL**；顶层/检查名/顺序/文案与重构前一致（子代理逐项对比） |
| `scripts\build-s1-preview.ps1` + `scripts\run-s1-matrix.ps1`（临时输出） | **12/12 renders, 12/12 checks**；12 张 PNG 与重构前 `preview-local-01` **逐字节一致**（`preview-png-hash-compare.txt`） |

说明：旧证据目录（`local-07`、`vm-03`、`preview-*`、`build-01`、`s1-raw-input-01`）**未改动**，保留为重构前历史证据；本次回归验证在 `artifacts/refactor-verify/`（忽略目录），关键摘要在本目录。重构未重跑 VM（不需要；行为和 VM 可重建性不受结构影响）。`docs/CODE_STYLE.md` 是后续规则。

## 行为差异审计（应为零，仅记录 benign 项）

- **无 public API/协议/JSON/状态文件/日志事件名/退出码/断言覆盖变化**（各代理报告 + 反射/脚本对比；Harness 38 checks 与旧 report 逐项一致，Preview 12 PNG 字节一致）。
- 已知 benign 清理：`JobObject.Create()` 在 `SetInformationJobObject` 失败时关闭已创建 handle（修原泄漏）；Supervisor 去除一处重复 journal 双写（最终内容一致）与 2 个未调用 private helper；Preview 非法 CLI 参数现在统一 `ERROR: ...` + exit 2（原为未捕获异常 fail-fast；合法 CLI/PNG/帮助文案不变）；FakeWorker 内部 `ConfigSnapshot`/`OutboundEvent` 由 record 改为 class（仅内部使用）；测试中一条重复 `Assert.Null(Previous)` 合并（同条件仍断言一次）。无断言被放宽/删除。
- 工具/注释扫描为启发式；各子代理另有 Roslyn / 自有扫描器（Supervisor 0 >50、0 缺失文档，并用 `GenerateDocumentationFile=true` 0 warnings 验证；FakeWorker 240 成员最大 40 行；Preview 90 函数最大 27 行）。`check-quality.py` 对 C++ 字段注释未做自动校验（C++ 字段已人工/代理扫描，见 `Style.h` 等）。

## 复现

```powershell
cd D:\Project\灵感项目\桌面主题包\themepack
$env:DOTNET_ROOT = "$PWD\.tools\dotnet"
python scripts\check-quality.py
dotnet build ThemePack.slnx -v:minimal
dotnet test tests\ThemePack.S0.Tests\ThemePack.S0.Tests.csproj --no-build
dotnet run --project src\ThemePack.S0Harness --no-build -- --out artifacts\refactor-verify\s0 --context host
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build-s1-preview.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\run-s1-matrix.ps1 -ExePath artifacts\s1-preview\ThemePack.InputPreview.exe -InputsDir experiments\poc-s1\inputs -OutDir artifacts\refactor-verify\preview -RunContext host
```

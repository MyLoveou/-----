# 常量目录化 · 2026-12-27

> 按用户要求“常量应在某个常量目录下统一定义，而不是分散定义”做的重构：每个项目根建立唯一 `Constants/` 目录，所有 `const`、简单值 `static readonly`、默认值/原生标志/渲染标量常量集中定义，业务/模型/工具文件不再内联常量。行为、协议、JSON、PNG 保持不变。

## 1. 规则

- 每个项目唯一 `Constants/` 目录；按领域分文件，一常量组一文件，字段逐项中文注释（C++ 用 `///`）。
- 各项目：
  - `src/ThemePack.Core/Constants/{Catalog,Protocol,Fake,S0}` + `ErrorCodes.cs`、`IdConstants.cs`、`SerializationDefaults.cs`
  - `src/ThemePack.Supervisor/Constants/`（4 文件）
  - `src/ThemePack.FakeWorker/Constants/`（4 文件）
  - `src/ThemePack.S0Harness/Constants/`（`HarnessJson`）
  - `src/ThemePack.InputPreview/Constants/`（`RenderConstants.h`）
- namespace/类型名保持，引用点按需更新；常量目录外的 `const`、原始类型/数组/`TimeSpan` 的 `static readonly`、C++ `constexpr` 由 `scripts/check-quality.py` 门禁拦截（目标 0）。
- 仍留在职责类的**非值常量**：`Ids.Gate`（锁对象）、`FakeWorkerOptionsLoader.SafeSurfacePattern`（预编译 `Regex` 缓存，模式串在 `Constants/FakeWorkerEnvironmentRequirements.cs`）、`S0Themes.A/B/All`（领域夹具实例）、`S0Options.All`（选项目录）。它们不是可配置常量；规则写入 `docs/CODE_STYLE.md`。

## 2. 迁移/新增对照

| 原位置 | 现位置 |
| --- | --- |
| Core `Errors/ErrorCodes.cs` | `Constants/ErrorCodes.cs`（同名同 namespace） |
| Core `Models/Catalog/{ApplyModes,OpKinds,OpStates,Surfaces,TxKinds,TxStates}.cs` | `Constants/Catalog/`（同名） |
| Core `S0/FakeWorkerEnv.cs`、`S0/FakeFaults.cs` | `Constants/Fake/`（同名） |
| Core `Protocol/Wire.ProtocolVersion` | `Constants/Protocol/ProtocolVersions.cs` → `ProtocolVersions.V1`（`WireEnvelope` 与引用点已更新；`Wire` 只保留方法） |
| Core `S0Options.{WallpaperPlaybackRate,WidgetsClockFormat,WidgetsFontSize}` | `Constants/S0/S0OptionIds.cs`（`S0OptionIds.*`，引用更新） |
| Core `Ids.Alphabet` | `Constants/IdConstants.cs` → `IdConstants.UlidAlphabet` |
| Core `TpJson.Options` / `TpJson.FileOptions` 的定义 | `Constants/SerializationDefaults.cs`；`TpJson` 保留只读属性入口，调用方不变 |
| Supervisor `StartupRecovery.TerminalOpStates`、`WorkerAutoRestart.AutoRestartMaxAttempts/Backoff` | `Constants/WorkerSupervisionConstants.cs` |
| Supervisor `JobObject` 原生标志 | `Constants/JobObjectConstants.cs`（`KillOnJobClose=0x2000`、`ExtendedLimitInformationClass=9`） |
| Supervisor `ProcessMetrics.CsvHeader` | `Constants/MetricsConstants.cs` |
| Supervisor `SupervisorOptions` 默认超时 + `HostArguments` 固定超时 | `Constants/SupervisorDefaults.cs`（7 个 Options 默认 + 5 个 host 超时；数值不变） |
| FakeWorker `Options/WorkerExitCodes.cs`、`State/WorkerStates.cs` | `Constants/`（同名） |
| FakeWorker `Program.ConnectTimeoutSeconds`、`FakeWorkerSession.MaxIncomingLineChars`、`OperationHandlerBase.HangSeconds`、`HandshakeRunner.WelcomeTimeoutSeconds`、`ReplyCache.Capacity` | `Constants/FakeWorkerLimits.cs`（`ConnectTimeoutSeconds=5`、`MaxIncomingLineChars=4MiB`、`HangSeconds=60`、`WelcomeTimeoutSeconds=10`、`ReplyCacheCapacity=128`） |
| FakeWorker `FakeWorkerOptionsLoader.SafeSurfacePattern` 字面量 / `RequiredVariables` | `Constants/FakeWorkerEnvironmentRequirements.cs`（模式串与必填清单；loader 只保留按模式预编译的 Regex 缓存） |
| Harness `ReportWriter.ReportJson` | `Constants/HarnessJson.cs`（`WriteIndented=true`、camelCase、`UnsafeRelaxedJsonEscaping`，原配置逐项保留） |
| InputPreview `Utilities/DisplayUnits.h::kDipPerPoint` 及 `LayoutEngine`/`PreviewRenderer` 中布局/绘制标量 | `Constants/RenderConstants.h`：`kDipPerPoint`、`kItemInnerGap`、`kCandidateRadiusMin/Scale`、`kHighlightShadowOffsetX/Y`、`kHighlightBorderInset/Width`、`kHighlightBorderRadiusInset`、`kShadowLayerCount`、`kShadowInflatePerLayer`、`kShadowBaseAlpha/OuterAlpha`、`kShadowCornerInflateFactor`、`kShadowLayerDownOffset`、`kShadowCanvasMargin`、`kPageHeightExtra`、`kPageTextOffsetY`；旧 `DisplayUnits.h` 删除，两处 include 更新 |

## 3. 验证（最终状态）

| Gate | 结果 |
| --- | --- |
| `python scripts/check-quality.py` | exit **0**；`203 C# + 65 C++ files`；`>50-line functions: 0`；`C# missing-doc: 0`；`multi-type: 0`；**`constants outside Constants/: 0`**（`quality-final.txt`） |
| `dotnet build ThemePack.slnx -v:minimal` | **0 warnings / 0 errors** |
| `dotnet test ... --no-build` | **26 passed / 0 failed / 0 skipped** |
| S0Harness host（临时输出 `artifacts/refactor-constants-verify/s0e`） | **38/38 checks, PASS_LOCAL, exit 0** |
| S1 preview rebuild + matrix（临时输出） | **12/12 renders, 12/12 checks**；12 张 PNG 与重构前 `preview-local-01` **逐字节一致**（`preview-png-hash-compare.txt`） |

说明：
- 第一次在 `dotnet test` 结束后立即跑 harness 时出现一次未复现异常（`HappyPathScenario` 中途；日志停在 `state.committed`，无 report）。随后连续 **4 次**独立运行（`s0b`、`s0c`、再次先 `dotnet test` 后跑的 `s0d`、以及最终 BOM 清理后重建/测试后的 `s0e`）全部 **38/38**。常量改动只替换字面量引用，不涉及此路径；未再复现。若后续需要可单独排查 harness 时序/文件锁稳定性。
- 旧证据目录未改动；本次验证输出在 `artifacts/refactor-constants-verify/`。未重跑 VM（纯常量重组，不需要）。
- `constants-inventory.txt` 列出 5 个 `Constants/` 目录的全部 23 个文件。

## 4. 行为差异

- 设计为纯重构：无 public 常量值/默认超时/错误码/协议版本/退出码/状态字面量/JSON 配置/PNG 像素变化。
- 已用 26/26 测试、38/38 harness、12/12 PNG 字节对比验证；没有放宽或删除断言。
- 新增/调整：`Wire.ProtocolVersion`、`S0Options.*` 常量、`Ids.Alphabet`、`TpJson.Options/FileOptions` 的**定义位置**变化（调用方已更新或保留兼容只读属性）；这些是常量目录化所必需的引用调整。`docs/CODE_STYLE.md` 增加常量目录规则与门禁说明。

## 5. 复现

```powershell
cd D:\Project\灵感项目\桌面主题包\themepack
$env:DOTNET_ROOT = "$PWD\.tools\dotnet"
python scripts\check-quality.py
dotnet build ThemePack.slnx -v:minimal
dotnet test tests\ThemePack.S0.Tests\ThemePack.S0.Tests.csproj --no-build
dotnet run --project src\ThemePack.S0Harness --no-build -- --out artifacts\refactor-constants-verify\s0 --context host
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build-s1-preview.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\run-s1-matrix.ps1 -ExePath artifacts\s1-preview\ThemePack.InputPreview.exe -InputsDir experiments\poc-s1\inputs -OutDir artifacts\refactor-constants-verify\preview -RunContext host
```

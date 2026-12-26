# themec v0 · Theme Source → ThemePack → verify（M1 首切片）

> **状态：v0 PoC/正式骨架（pre-G1，M1 进行中）**：`init / validate / compile / export / verify` 可跑；覆盖 Source v0.1 → IR → 确定性 pack / `.themepack` → integrity/generation 校验。**不是完整 M1**：真实 FakeWorker/ApplyTransaction 六 kind、LiveMutation 四 op、Baseline 顺序、uninstall 续跑等仍由既有 S0 Supervisor/FakeWorker 承担并待 M1/E2E 串联；`contracts/schema/ipc`、ops/tx 预日志 schema、真实 provider 生成器（Weasel 22 色 YAML 完整版）未完成。

## 构建 / 运行

```powershell
$env:DOTNET_ROOT = '<themepack>\.tools\dotnet'
& "$env:DOTNET_ROOT\dotnet.exe" build themec\ThemePack.Themec.csproj -c Release
& themec\bin\Release\net10.0\themec.exe --help
```

- 位置：`themepack/themec/`（.NET 10；独立项目，未加入 `ThemePack.slnx`，避免在 G1 前影响 src 质量门；**不是**最终安装包位置）。
- CLI：
  - `themec init <dir> [--force]`：写出内置 `aurora-mini` 模板（与 `samples/aurora-mini` 逐字节一致）。
  - `themec validate <source> [--json]`：结构/语义校验；exit 0=无 error（warning 允许），1=有 error，2=用法/异常。
  - `themec compile <source> --out <pack-dir> [--emit-ir <file>] [--json]`：校验 → IR → 产物 → plan/manifest/sourcemap/assets/integrity；`--emit-ir` 写调试 IR（不入 pack）。
  - `themec export <source> --out <file.themepack> [--json]`：compile 到临时目录 → 确定性 ZIP（条目字典序、`LastWriteTime=1980-01-01Z`）→ verify；不写 live。
  - `themec verify <pack-dir | file.themepack> [--json]`：integrity/哈希/路径安全/禁止可执行/plan 引用/generation 复算。
  - `themec catalog [--json]`：v0 目标 catalog（win-x64-26300/catalog-1）。
- 诊断：`{severity,code,message,sourceRef}`；退出码稳定，`--json` 输出 `{ok,command,themeId,generation,diagnostics[]}`。

## Source v0.1 / 模板

模板在 `samples/aurora-mini/`（`themec init` 生成同内容）：

- `theme.json`：schemaVersion 0.1、反向 DNS id、SemVer、metadata、compat、tokens 入口/模式、surfaces（wallpaper 必须 / widgets 必须 / input 可选）、components `clock-01`、options、presets dark/light、defaultPreset、assets、capabilities（require wallpaper.image+widgets.clock；prefer wallpaper.video）。
- `tokens/base.json` + `tokens/modes/{dark,light}.json`：leaf `{$type,$value}` 或 `{$ref}`；支持 color/font/number/duration/string；解析循环/未解析 → `E_CMP_TOKEN_CYCLE` / `E_CMP_TOKEN_UNRESOLVED`。
- `surfaces/{wallpaper,widgets,input}/spec.json`：requirements（need required/preferred/optional）、wallpaper `content{kind:image,asset:bg-aurora}`、input candidate layout。
- `options.json`：wallpaper.fit（enum）、widgets.clock-01.show-seconds（boolean）、widgets.clock-01.geometry（geometry）、input.candidate.font-size（number, rebuild）。
- `presets/{dark,light}.json`：mode + 可选 tokens/options 覆盖（light 覆盖 geometry/fit/show-seconds/font-size）。
- `components/clock-01.json`、`assets.json`（alias→path/mediaType/license/width/height）、`assets/bg-aurora.png`、`previews/cover.png`。

**校验器 v0 覆盖**：theme/元数据/ID/SemVer、未知顶层字段、路径逃逸（`..`/绝对/盘符/reparse）、token 类型与引用/循环、surface/component/kind、capability 已知/可用（目录路由），preferred/optional 缺失警告（`W_CMP_CAPABILITY_FALLBACK`/`W_CMP_CAPABILITY_OPTIONAL_DROPPED`，optional surface 不可用 → drop 警告）、options 类型/约束/geometry 结构、preset 引用/覆盖值、assets 存在/扩展/未用警告、previews。**未做**：完整 JSON Schema 由 Python jsonschema 单独验证（见 `scripts/validate-contracts.py`）；`extensions` 语义、token 类型与 route 映射的完整目录校验、semver range 计算、FakeWorker 能力协商等仍后置。

## Pack v0 布局（`contracts/schema/pack/`）

`manifest.json`、`plan.json`、`artifacts/{wallpaper/native/static.<preset>.json, widgets/native/widgets.<preset>.json, input/weasel/candidate.<preset>.yaml}`、`assets/sha256/<2hex>/<64hex>.<ext>` + `assets/index.json`、`previews/cover.png`、`sourcemap.json`、`integrity.json`。

- `plan`：route 静态（wallpaper.native/static / widgets.native/native / input.weasel/weasel）；`artifacts[preset][]{kind,path,sha256}`；`optionBindings` 对每个 preset 给出 `targets[{routeId,presetId,artifactPath,pointer}]`（如 `/fit`、`/widgets/0/props/showSeconds`、`/widgets/0/geometry`、`/font/size`）；`warnings` 记录降级提示；`target` catalog。
- `manifest`：metadata/compat/target/capabilities/presets/defaultPreset/previews/generation/build{compilerVersion,catalogDigest,adapterVersions}。
- `assets/index.json`：`assets["sha256:<hex>"]{mediaType,size,sha256,width?,height?,license?}`；未用素材不打包（warning `W_ASSET_UNUSED`）。
- `sourcemap.json`：`artifacts[path]{pointer:sourceRef}`（如 `/tokens/accent → tokens/base.json#color.accent`、`/fit → options.json#wallpaper.fit`、`/font/size → options.json#input.candidate.font-size`）。
- `integrity.json`：`{integrityVersion:"1",generation,files[{path,size,sha256}]}`；**不列自身**；verify 拒绝缺件/多件/篡改/可执行/路径逃逸/plan 引用缺失。

### generation v0 公式（实现口径；02 §3.3 的循环字段处理）

02 规定 `plan.generation` 与 `generation` 互含；v0 采用：

```
generation = "sha256:" + hex(SHA256(UTF8(
  "themepack-generation/v1\n" +
  H(canonical(manifest 去掉 generation/build)) + "\n" +
  H(canonical(plan 去掉 generation)) + "\n" +
  H(canonical(sourcemap.json)) + "\n" +
  H(canonical(assets/index.json)) + "\n" +
  Σ_{p ∈ pack files 去掉 manifest/plan/sourcemap/assets/index/integrity，按 p 字典序} H(p+"\n"+size+"\n"+sha256Hex(bytes)) + "\n"
))))
```

`H(text) = "sha256:" + hex(SHA256(UTF8(text)))`。`canonical` = 递归键排序、无空白、UTF-8、LF。`manifest.build` 不入 generation；`integrity.json` 不参与。同一源 + 同 compiler/catalog/adapters 重建两次：13 个文件逐字节相同、`.themepack` SHA-256 相同（见 `experiments/poc-m1/evidence/m1-01/`）。

## 本轮结果 / 证据

- `experiments/poc-m1/run-m1.ps1` → `evidence/m1-01/summary.txt`：**25 PASS / 0 FAIL**。
  - init 与 `samples/aurora-mini` 14 文件逐字节一致；validate OK（2 个 warning 为设计内 preferred fallback）。
  - compile generation **`sha256:27f3ecd50781dd5ccce14f311ba639cc17f45620d350b0cf9bc551320a9e780a`**；pack-b 与 pack 13 文件全字节相同；与 `contracts/fixtures/golden-pack-aurora-mini` 全字节相同。
  - export zip SHA-256 **`c77174d608d0a3ba915e26004a681b9cc3ed689c166bae9048c0156ff50f5c78`**，两次一致；verify pack 与 zip 均 OK。
  - 负例：token 未解析/循环、未知 capability、不可用 capability、篡改 artifact、额外 exe、manifest generation 不一致 → 对应错误码、exit 1。
  - JSON Schema 合约校验（`scripts/validate-contracts.py`）：source 12 + pack 5 + catalog + profile/active + **S0 state 真实样本 7** + IPC 信封示例 3 + **worker 载荷示例 11** + **控制通道示例 18** + **控制 result 示例 9** = **68 项全部 CONTRACTS_OK**。
- **未做 / 后续**：`describe/resume` 载荷与 result 的严格嵌套 schema、真实 `ThemePack.FakeWorker` 集成（themec plan → Supervisor apply → fake workers）、ApplyTransaction 六 kind/LiveMutation/ops/Baseline/uninstall 的 M1 E2E（S0 Supervisor 已有部分实现，需接线与补齐）、IPC/state/ops/tx schema 的完整正式化、`WeaselThemePreview`、真实 provider 生成器、source→route 能力版本区间计算、增量编译/缓存、迁移、Studio。**不是 M1 完成，不是 G1。**

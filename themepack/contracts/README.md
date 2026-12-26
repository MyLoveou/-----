# contracts · M1 v0 正式契约草稿（pre-G1）

> 状态：**v0 草稿**，与 02/05 的字段口径对齐；部分 schema 尚缺（见末尾）。G1 通过前不冻结。

## 目录

- `schema/source/`：`theme-0.1.json`、`tokens-0.1.json`、`options-0.1.json`、`preset-0.1.json`、`surface-spec-0.1.json`、`assets-0.1.json`、`component-0.1.json`。
- `schema/pack/`：`manifest-1.json`、`plan-1.json`、`sourcemap-1.json`、`assets-index-1.json`、`integrity-1.json`。
- `schema/capabilities/catalog-1.json`：目标 catalog 形状（win-x64-26300/catalog-1）。
- `schema/state/`：`profile-1.json`、`active-1.json`、`previous-1.json`、`baseline-1.json`、`tx-pre-1.json`、`tx-journal-1.json`、`op-pre-1.json`、`op-journal-1.json`（02 §5 + S0 实际持久化样本的 v0 草稿）。
- `schema/ipc/envelope-1.json`：worker/控制信封（来自 `ThemePack.Core` `WireEnvelope`；kind request/response/event、method/event 词表、ErrorObject、correlationId 规则）。
- `schema/ipc/payloads-1.json`：**11 个 worker 消息载荷**（`$defs`：hello、welcome、prepare、commit、applyDelta、rollback、pause、stop、firstFrame、health、state；来自 `ThemePack.Core.Protocol.Messages`；additionalProperties 保留前向兼容）。
- `schema/ipc/control-1.json`：**控制通道 JSONL 帧 + 9 个 method 的 result 载荷**（`$defs` 18 个：auth、request（9 个 method：status.get/debug.ping/apply.start/rollback.start/theme.disable/theme.restore-baseline/theme.uninstall/profile.apply/app.exit）、response、applyParams、rollbackParams、restoreBaselineParams、uninstallParams、optionChange、profileApplyParams、statusResult、debugPingResult、applyResult、rollbackResult、disableResult、restoreBaselineResult、uninstallResult、profileApplyResult、appExitResult；来自 ControlRequest/ControlResponse/ControlAuth、ControlHandlers、ApplyTransaction/Rollback/Disable/RestoreBaseline/Uninstall/ProfileApply 的返回对象）。
- `fixtures/golden-pack-aurora-mini/`、`fixtures/golden-aurora-mini.themepack`：themec v0 对 `samples/aurora-mini` 的黄金产物（generation `sha256:27f3ecd5…`；zip sha `c77174d6…`）。
- `fixtures/catalog-win-x64-26300.json`、`profile.example.json`、`active.example.json`：示例实例。
- `fixtures/s0-state/`：从 `experiments/poc-s0/evidence/local-07/data-root` 复制的真实 S0 样本（active/previous/baseline/tx.pre/tx.journal/op.pre/op.journal）。
- `fixtures/ipc/`：hello request / welcome response / firstFrame event 三个示意实例（按 WireEnvelope 字段合成；非抓包）；`fixtures/ipc/payloads/` 11 个载荷示例；`fixtures/ipc/control/` 18 个控制帧/参数示例（token 为 `<redacted-control-token>` 占位）；`fixtures/ipc/control/results/` 9 个 result 示例。
- `samples/aurora-mini/`（在 `themepack/samples/`）：示例 Source。

## 验证

```powershell
python themepack\scripts\validate-contracts.py
```

- 使用 Python `jsonschema`（draft 2020-12）验证：source 示例（12）+ golden pack（5）+ catalog + profile/active 示例 + **S0 state 真实样本（7）** + IPC 信封示例（3）+ **worker 载荷示例（11）** + **控制通道示例（18）** + **控制 result 示例（9）** = **68 项**；要求 `CONTRACTS_OK`。
- `themec` 自己另有独立语义校验（token 引用/循环、路径安全、asset/option/capability、preset 覆盖、plan 引用等），两者分工：schema 管形状，themec 管语义与生成。
- 证据：`experiments/poc-m1/evidence/m1-01/contracts-validation.txt`、`summary.txt`。

## 与 02/05 的差异 / 约定

- **generation 循环字段**：v0 规定 `plan`/`manifest` 的 generation 字段在哈希时去掉（见 `themec/README.md`），`integrity.json` 不参与自身哈希；02 之外的实现口径已记录，待 G1 评审确认。
- `plan.optionBindings.targets` 在 v0 按 **每个 preset 各一条**（`presetId` 具体值），避免 `*` 与具体 artifactPath 的歧义；02 示例是 `*` 示意。
- `assets/index.json` 为 `{assetsVersion:"1", assets:{"sha256:<hex>":{...}}}`（02 §3.1 的 assetDigest→entry 形状；加外层 version）。`integrity.files` 大小写/排序按 path 字典序（canonical JSON 键排序，数组保持写入顺序：files 按 path 升序）。
- `manifest.build` 无 `builtAt`（保证整包字节确定；build 不入 generation）；若要记录 builtAt 需移出 pack 或接受 pack 字节不确定。
- `sourcemap` 当前为 `artifacts[path]{pointer:sourceRef}`；更细的来源/实体引用待扩展。
- v0 只实现 wallpaper static / widgets clock / input weasel 的 fake 生成器；pet 路由为空；`wallpaper.video` 仅作为 preferred fallback 警告；`input` 可选面在本目标有 route，不触发 drop。

## 尚未覆盖（M1 后续）

- `schema/ipc/*`（wire envelope / hello / welcome / describe / prepare / commit / rollback / applyDelta / pause / resume / health / stop / events；S0 `ThemePack.Core` 的 Protocol DTO 为真实来源，待导出正式 schema）。
- 控制 result 为 **宽松核心字段 schema**（嵌套 active/profile/baseline 等未逐字段强制；`result` 与 method 的对应关系未由 schema 强制，靠 examples/文档）；控制通道 **首个 auth 帧** 与 token 不入日志的约束已有 schema，但未在 themec 中消费；worker 载荷 `describe`/`resume` 尚无独立 payload 类（当前按空载荷/既有 pause 语义），错误对象内联在信封/state；载荷 schema 允许 additionalProperties（draft，未冻结）。
- `profile.apply`/LiveMutation 变更载荷 schema；`capabilities` 版本区间语义（semver range 计算）与 route 能力矩阵机器可读化；tx/op journal 的 state 枚举仍宽松（`type:string`，未逐状态收窄）；S0 样本的 `kind` 在 v0 词表外若有新增需同步。
- 完整 provider 生成器契约（22 色 Weasel YAML、四态图标、widgets 完整 kind、pet 帧/APNG）；真实 `ThemePack.FakeWorker`/Supervisor 端到端；Studio/预览。

**不是最终冻结，不是 G1 通过。**

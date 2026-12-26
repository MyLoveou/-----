# contracts · M1 v0 正式契约草稿（pre-G1）

> 状态：**v0 草稿**，与 02/05 的字段口径对齐；部分 schema 尚缺（见末尾）。G1 通过前不冻结。

## 目录

- `schema/source/`：`theme-0.1.json`、`tokens-0.1.json`、`options-0.1.json`、`preset-0.1.json`、`surface-spec-0.1.json`、`assets-0.1.json`、`component-0.1.json`。
- `schema/pack/`：`manifest-1.json`、`plan-1.json`、`sourcemap-1.json`、`assets-index-1.json`、`integrity-1.json`。
- `schema/capabilities/catalog-1.json`：目标 catalog 形状（win-x64-26300/catalog-1）。
- `schema/state/`：`profile-1.json`、`active-1.json`（02 §5 核心字段的 v0 草稿；`previous`/`baseline`/ops/tx 未建）。
- `fixtures/golden-pack-aurora-mini/`、`fixtures/golden-aurora-mini.themepack`：themec v0 对 `samples/aurora-mini` 的黄金产物（generation `sha256:27f3ecd5…`；zip sha `c77174d6…`）。
- `fixtures/catalog-win-x64-26300.json`、`profile.example.json`、`active.example.json`：示例实例。
- `samples/aurora-mini/`（在 `themepack/samples/`）：示例 Source。

## 验证

```powershell
python themepack\scripts\validate-contracts.py
```

- 使用 Python `jsonschema`（draft 2020-12）验证：source 示例（12）+ golden pack（5）+ catalog + profile/active 示例；要求 `CONTRACTS_OK`。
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
- `state/previous`、`baseline`、`ops`/`tx` 预日志 schema；`profile.apply`/LiveMutation 变更载荷；`capabilities` 版本区间语义（semver range 计算）与 route 能力矩阵机器可读化。
- 完整 provider 生成器契约（22 色 Weasel YAML、四态图标、widgets 完整 kind、pet 帧/APNG）；真实 `ThemePack.FakeWorker`/Supervisor 端到端；Studio/预览。

**不是最终冻结，不是 G1 通过。**

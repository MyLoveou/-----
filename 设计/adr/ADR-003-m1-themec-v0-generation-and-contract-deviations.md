# ADR-003 · M1 `themec` v0 generation 公式、pack 布局与契约偏差

> 状态：**Proposed（v0 草稿；待 G1 评审/冻结）** · 2026-12-27 · 关联 M1。

## 背景

- 02 §3.3 的 generation 公式包含 `plan.json` 自身，而 `plan.generation` 又是其字段（循环）；`manifest.generation` 同样在 manifest 内；`integrity.json` 不参与自身哈希。
- 02 示例 `optionBindings.targets` 用 `presetId:"*"` 但 `artifactPath` 指向具体 preset 文件；需要明确。
- M1 在 G1 尚未通过时由用户目标授权先行推进（pre-G1 slice）；实测契约/工具需在 G1 评审后冻结。

## 提议 v0 口径（已在 `themec v0` 实现并验证）

1. **generation**：manifest 去掉 `generation`/`build`；plan 去掉 `generation`；加 sourcemap、assets/index、其余 pack 文件（排除 manifest/plan/sourcemap/assets-index/integrity）按 `H(path+"\n"+size+"\n"+sha256Hex(bytes))`；前缀 `themepack-generation/v1\n`。`integrity.json` 不参与自身。`build` 无 `builtAt`（保证整包字节确定）。
2. **optionBindings**：每个 preset 一条具体 target（`presetId` 具体值 + artifactPath 具体路径 + pointer），避免 `*` 歧义。
3. **assets/index.json**：`{assetsVersion:"1", assets:{"sha256:<hex>":{mediaType,size,sha256,width?,height?,license?}}}`。
4. **sourcemap**：`artifacts[path]{pointer:sourceRef}`（如 `/fit → options.json#wallpaper.fit`）。
5. v0 只生成 wallpaper static / widgets clock / input weasel fake 产物；`wallpaper.video` 仅 preferred fallback 警告；pet 路由空。
6. `themec` 置于 `themepack/themec/` 独立项目（未入 `ThemePack.slnx`/`src`），G1 前不影响 src 质量门；G1 后需决定是否移入 src/加入 sln。

## 验证

- `experiments/poc-m1/run-m1.ps1` → **25 PASS / 0 FAIL**；generation `sha256:27f3ecd50781dd5ccce14f311ba639cc17f45620d350b0cf9bc551320a9e780a`；zip sha `c77174d6…`；两次构建逐字节一致；负例/篡改正确拒绝。
- `scripts/validate-contracts.py` → 30 项 `CONTRACTS_OK`（source 12 + pack 5 + catalog + profile/active + S0 state 7 + IPC 3）。

## 未定 / 需要 G1 或后续

- 上述偏差需 G1 评审；若不同意需改 02/05 或实现（改动将改 generation/黄金值）。
- `build.builtAt`/来源追溯是否要移到包外；`sourcemap` 需要更细的实体/来源引用；`ipc` 各 method/event 载荷级 schema；tx/op `state` 枚举；semver range/route 能力矩阵；真实 `ThemePack.FakeWorker`/Supervisor E2E、themec pack→ApplyTransaction 六 kind/LiveMutation 四 op/Baseline/uninstall 串联、真实 Weasel 生成器、Studio/预览。
- **M1 未完成，G1 未通过。**

## 关联

- `themepack/themec/README.md`、`themepack/contracts/README.md`、`themepack/experiments/poc-m1/README.md`、`themepack/experiments/poc-m1/evidence/m1-01/summary.txt`。

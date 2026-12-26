# M1 first slice · `themec` v0 + Source/Pack contracts + golden fixtures

> 2026-12-27 · host sandbox（repo 内；无 VM/注册表/输入法/壁纸写入）· **M1 进行中，非 M1 完成，非 G1**。

- **contracts**：`themepack/contracts/schema/{source,pack,ipc,capabilities,state}` + `contracts/fixtures/{golden-*,s0-state,ipc}`；41 项 JSON Schema 校验（source 12 + pack 5 + catalog + profile/active + S0 state 7 + IPC 信封 3 + worker 载荷 11 + 控制通道 18 + 控制 result 9）（见 `contracts/README.md`）。
- **themec v0**：`themepack/themec/`（.NET 10）：`init / validate / compile / export / verify / catalog`；模板 `samples/aurora-mini/`；无 UI、无真实 provider、无 live 写入。
- **证据**：`evidence/m1-01/summary.txt`（**25 PASS / 0 FAIL**）、`pack/`、`pack-b/`、`aurora-mini.themepack`、`ir.json`、负例 `negative-*.json`、`validate.json`、`contracts-validation.txt`。
- **关键数字**：generation `sha256:27f3ecd50781dd5ccce14f311ba639cc17f45620d350b0cf9bc551320a9e780a`；zip sha256 `c77174d608d0a3ba915e26004a681b9cc3ed689c166bae9048c0156ff50f5c78`；pack 13 文件；两次 compile/export 全字节一致；golden 对比一致。
- **复跑**：`powershell -File themepack\experiments\poc-m1\run-m1.ps1`；契约 schema：`python themepack\scripts\validate-contracts.py`。
- **未做**：真实 FakeWorker/Supervisor E2E、ApplyTransaction/LiveMutation/ops/Baseline 的 M1 串联、describe/resume 载荷与 result 严格嵌套（控制帧/参数/响应信封/9 个 result 核心字段与 worker 11 个载荷已有草稿 schema）、真实 Weasel 生成器、Studio/预览、M1 DoD 的其他项；**不虚报 G1**。

# M0 S0 · Fake-worker 控制面原型（本地 + 隔离 VM 证据）

> **状态：S0 第一批 + hardening，主机本地与隔离 VM 均通过；S0 仍未全项收口，G1 未评审。**
> 2026-12-27 · 对应 [06 落地方案与验证计划](../../../设计/06-落地方案与验证计划.md) **M0 S0**。
> 不是产品可发布实现；没有真实壁纸/WPF/输入法/librime；未改主机配置；未触碰 `小狼毫皮肤/`。

## 1. 本次实际运行

| 运行 | 环境 | 结果 | 证据 |
| --- | --- | --- | --- |
| `local-07` | 主机 `DESKTOP-6E6TFQ9`（Windows NT 10.0.26300.0 / build 26300.10251）、.NET SDK 10.0.405、Debug | build 0 warnings/0 errors；**26/26 xUnit**；**38/38 harness checks**；`PASS_LOCAL` | `evidence/local-07/` |
| `vm-03` | Hyper-V guest `THEMEPACKLAB`（Windows 11 专业版 26H2，**build 26300.9457**，4 vCPU / 8GB，无真实 GPU）、.NET SDK 10.0.405、Debug；PowerShell Direct | build 0 warnings/0 errors；**26/26 xUnit**；**38/38 harness checks**；`PASS_VM_S0_SCOPE` | `evidence/vm-03/`（+ `vm-context.json`、restore log、after-restore probe） |

- 本轮 **先在 VM 复跑 S0，再实现 hardening，再在主机与 VM 各重跑一次**；`local-07`/`vm-03` 是 hardening 后的最终证据。
- **VM 已恢复 `clean` 并核对**：`Dotnet: not installed`、C: 空闲 ≈102 GB、IP 回到 `172.31.174.196`、checkpoint 仅 `clean`（见 `vm-03/vm-context.json`、`vm-03/vm-after-restore-probe.txt`）。下次 VM 阶段需重新安装 SDK（约 2–3 分钟；见 [vm/README.md](vm/README.md)）。
- 复现命令：

  ```powershell
  cd D:\Project\灵感项目\桌面主题包\themepack
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\run-s0.ps1 -Out <新evidence目录> -Context host
  # VM：按 vm/README.md 的 stage → install-dotnet-guest → run-s0-guest(-Context vm) → collect → restore-clean
  ```

  或手动：设 `DOTNET_ROOT=<themepack>\.tools\dotnet` → `dotnet build ThemePack.slnx -v:minimal` → `dotnet test tests\ThemePack.S0.Tests\ThemePack.S0.Tests.csproj --no-build` → `dotnet run --project src\ThemePack.S0Harness\ThemePack.S0Harness.csproj --no-build -- --out <dir> --context host`。

### VM 本次执行事实

- 由主机 elevated PowerShell 通过 `New-PSSession -VMName`/`Copy-Item -ToSession` 投送源码（每次约 140 KB，无 `.tools`）；guest 用 `dotnet-install.ps1 -Version 10.0.405` 安装到 `C:\ThemePack\themepack\.tools\dotnet`（下载 303,609,984 bytes）；`run-s0.ps1 -Context vm` 在 guest 执行；证据经 `Copy-Item -FromSession` 拉回；`Restore-VMCheckpoint -Name clean` 后 probe 核对。
- 首次 staging 曾因递归删整个 repo 导致 `.tools` 被部分删除，随后修复（保留 `.tools`，就地覆盖；重装 SDK；详见 [vm/README.md](vm/README.md) 踩坑）。`vm-03` 是修复后干净重跑。
- VM 无真实 GPU；所有 VM 耗时只说明原型可跑，**不是性能结论**。

### Harness 路径（`vm-03`；单次 Debug，**非性能结论**）

| step | 本地 VM 耗时 | 关键观察 |
| --- | ---: | --- |
| status.initial | 11.7 ms | 无 Active/Previous；baseline 未捕获 |
| apply.A | 506.1 ms | 2 个真实 fake worker 子进程；baseline 在首帧/外部写入前捕获；A 生效；Profile rev=1 |
| apply.B | 482.2 ms | A→B；Previous=A；workers=2 |
| rollback.A | 462.0 ms | Active=A；Previous=B（可往返）；A 的 Profile 以新 revision 写回 |
| disable | 84.2 ms | Active 保留但 `enabled=false`；workers=0；Profile/Previous/Baseline 保留 |
| re-enable.apply.A | 397.7 ms | A 重新 `enabled=true`；workers=2 |
| profile.apply wallpaper.playback-rate=1.25 | 94.1 ms | 新 Profile revision；`stateEpoch+1`；worker PID 不变（in-place，无重启） |
| worker.auto-restart（杀 widgets worker） | — | 新 PID、workerCount=2；Active epoch/profile/tx 不变；`worker.auto-restarted` 落日志 |
| fault.first-frame.apply.B | 1412.0 ms | 注入 first-frame 超时：B 未提交，A 仍 Active，Previous=null，外部恢复 A，A 两个 worker 仍在 |
| 数值仅供参考 | | 单次 Debug VM run；没有 PSS、没有 Job 记账；不是性能评估 |

`vm-03/metrics-after-auto-restart.csv` 示例（**单次 Debug 采样；非性能结论**）：supervisor CPU 625 ms / WS 59.0 MB / Private 25.7 MB / handles 316 / threads 16；两个 worker CPU 171.875 / 125 ms，Private ≈ 10.5 / 10.1 MB，WS ≈ 35.9 / 35.3 MB，threads 15。指标为 `Process` 级读取，不是 PSS/Job 聚合。

## 2. 26 个自动化测试

| 类别 | 数量 | 覆盖 |
| --- | ---: | --- |
| 首次应用/基线顺序/切换/回滚 | 2 | A 首次应用；baseline 捕获早于 worker hello/外部写入；A→B→A 往返；Previous 轮换 |
| 故障/超时/坏数据 | 5 | prepare 失败；firstFrame 超时；commit 失败；commit 前 crash；prepare-hang 超时；坏 JSON 握手；stale generation |
| Profile / LiveMutation | 4 | in-place 成功（effect-first、pre/op 日志、no restart）；rebuild 成功（只影响目标表面）；delta 失败时 Profile/Active 不变；revision 冲突 |
| 控制面/并发/三出口/重启 | 7 | 控制管道错误 token 拒绝、正确 token 可用、token/pipe 不入 supervisor 日志；并发第二 apply 得 `E_APPLY_BUSY`；disable/re-enable；restore-baseline 冲突需确认再覆盖；uninstall `removeProfile` 两分支；重启后 Active/Previous/baseline 重载 + **自动拉起 B workers** + rollback；进程指标 |
| Worker 直接协议 / 独立 host | 2 | Worker 直连：prepare→commit→firstFrame→pause→resume→rollback(cleared)→stop；独立 `ThemePack.Supervisor.exe` 经控制管道 apply、app.exit、退出码 0 |
| **Hardening（本轮新增）** | **4** | **Job Object** 关闭杀长跑子进程；worker 被杀后**自动重启**且 Active 不变；重启 3 次耗尽 → **SafeMode** 并停止重试；**commit-hang 中只强杀 supervisor** → Job 收走 workers → 重启**自动恢复 A**、旧 tx 标 RolledBack/Recovered、Profile B 未落盘、再 apply B 成功 |
| **合计** | **26** | |

> FakeWorker 的 12 种故障/重复 messageId/暂停语义的详细 smoke 由实现者跑过（22 场景/670 断言，未入仓库）；本仓库最终以 26 个 xUnit + 38 个 harness checks 为准。Supervisor 仍未调用 pause/resume/rollback 方法（rollback 事务用新 worker prepare/commit）；worker 直连测试覆盖它们。

## 3. 本轮 hardening（Supervisor）

- **Job Object**（`src/ThemePack.Supervisor/Utilities/JobObject.cs`）：每个 worker 分配独立 Job，`JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`；`Stop`/`Kill` 用 `TerminateJobObject`，正常 stop 后也清理后代；**supervisor 进程消失时 OS 自动关闭 Job handle → 杀 worker 树**。xUnit 直测无关长跑 `cmd.exe /c ping -t` 的 Job 关闭杀进程；崩溃测试中只 `Kill()` host、worker PIDs 全部消失。仍缺：DACL 审计、对端 PID/SID 校验、Job 级资源记账。
- **启动恢复**：`StartAsync` 先扫描非终态 `transactions/*.json` 与 `state/ops/op-*.json`：恢复 pre 外部快照，恢复 Active/Previous，恢复目标/当时主题 Profile（`TargetProfileBefore` 为新增记录），把 tx 标 `RolledBack`（若已到 Committing/HealthChecking）或 `Aborted`，把 op 标 `RolledBack`/`Aborted`，带 `Recovered=true`、`E_STATE_RECOVERED_ON_START`、`tx.recovered`/`op.recovered` 日志；恢复失败会中止启动（避免带不一致状态继续）。新增 `TransactionPre.TargetThemeId/TargetProfileBefore`、`Recovered` 记录字段。
- **重启自动拉起 workers**：clean 或 crash restart 后若 Active `enabled=true`，按持久化 Profile 重新 spawn/prepare/commit/firstFrame/health 全部 surfaces；`workers.restored` 日志；失败则 SafeMode。因此 restart 后 status `workerCount=2`（测试已更新）。
- **worker 自动重启**：后台 monitor（150 ms；仅无写事务时拿 Gate）发现非预期退出（`!IsAlive && !IsStopping`）→ 重建同一 surface 的 plan，最多 **3 次**，固定退避 120/240 ms；成功后替换 worker、无 Active 写入、不推进 epoch/profileRevision/txId，`worker.auto-restarted`；耗尽则写入 Active `safeMode=true`、日志 `state.safe-mode`/`worker.auto-restart.exhausted`，抑制后续重启。
- **真实崩溃验证**：host 带 `widgets@B=commit-hang` 启动 → apply A → apply B 挂起（B wallpaper 已写 external，supervisor 仍 A）→ 强杀 host → 重启 → 恢复 A/Previous=null/external A/B Profile 不存在/2 个 A workers → 再 apply B 成功。用第二控制连接观察 in-flight 状态（`ControlClient` 同连接串行，已写入踩坑）。
- **仍未做到的 recover 语义**：worker 重启耗尽后**只进入 SafeMode**，不会自动回退到 Previous、不会把 required 失败降级为可选或发起 `recover` fallback；没有定期 health 探测（只监测进程退出）；op 恢复会把 Active/Profile 回滚并在启动时由 workers 重写 external，但没有独立 external 快照恢复；未做真实断电/蓝屏证据。以上留 S0 收尾/M1。

## 4. 实现事实（S0 原型）

- **真实命名管道**：每 worker 一条独立、单实例、`PipeOptions.CurrentUserOnly` 的 Windows named pipe；worker 为独立子进程；控制面另有一条 `CurrentUserOnly` 控制管道，首连需 token（`state/control.token`）。
- **两个 fake worker**：wallpaper + widgets；真实 JSONL 协议：hello/welcome、describe、prepare、commit、rollback、applyDelta（in-place/rebuild）、pause/resume、health、stop；state/firstFrame/health 事件；12 种故障；假外部状态文件。
- **SupervisorRuntime**：单写者 Gate（并发第二写立即 `E_APPLY_BUSY`）；apply/rollback/disable/restore-baseline/uninstall；journal+pre；baseline 首先捕获；Previous 冻结；Profile 仅成功提交后写；effect-first `profile.apply`；控制管道 `status.get/apply.start/rollback.start/theme.*/profile.apply/app.exit`；独立 host `ThemePack.Supervisor.exe --data-root <dir> [--faults ...]`。harness 内嵌 runtime；host 另有 app.exit smoke。
- **可复现**：全部路径在 evidence/临时 data root 内；fake worker 只写指定 `external\` 假状态；不动真实桌面/输入法/注册表/主机配置。

## 5. 对照 06 M0-S0 的完成度（诚实）

| 06 S0 要求 | 本批状态 | 说明 |
| --- | --- | --- |
| Supervisor + 2 fake workers，真实命名管道/ACL | **部分/原型** | 真实 named pipes、CurrentUserOnly、token、独立 worker 进程、Job Object；**未做显式 DACL/对端 PID+SID 审计、第二客户端/抢占专项** |
| hello/welcome/describe/prepare/commit/rollback/applyDelta/pause/resume/health/stop + state/firstFrame/error | **部分** | 方法与 state/firstFrame/health 已实现；error 以 response.error 为主；Supervisor 调用子集；pause/resume/rollback 仅 worker 直连；无真实 async error 故障 |
| apply、A↔B 切换、故障回滚 | **已验（主机+VM）** | commit/prepare/firstFrame/hang/crash/bad-json/stale 均有案例 |
| 崩溃/挂死/超时/坏数据/旧代/重放 | **部分** | hang/超时/坏数据/旧代/commit 前 crash/强杀恢复已验；**重复 messageId 仅 worker 临时 smoke**；未做真实断电/蓝屏 |
| 并发双击 / 1 in-flight | **已验（基本）** | 并发第二 apply 得 `E_APPLY_BUSY`；队列/公平等待/取消未做（S0 允许拒绝） |
| 进程组指标 | **部分** | supervisor + 2 worker 的 Process 级 CPU/WS/Private/Handles/Threads；**无 PSS、无 Job 记账、无单进程 fake 对照**；S4 继续 |
| ApplyTransaction kinds | **部分** | apply/rollback/disable/restore-baseline/uninstall 最小路径；**recover 运行期 fallback/rollback 未实现**；启动恢复已做 |
| Baseline 先于外部写入 | **已验（主机+VM）** | 捕获顺序/快照内容/外部恢复 |
| LiveMutation 预日志/effect-first 原型 | **部分/已验** | profile.apply in-place/rebuild/失败/冲突；**surface.rebuild/retry/setEnabled/degrade 未作为独立 op**；op 启动恢复已写但未有真实崩溃用例 |
| 三出口最小路径 | **已验（基本）** | disable、restore-baseline（冲突确认/外部恢复）、uninstall（removeProfile 两分支）；无预览/Trial 交互 |
| Supervisor / worker 重启 | **已验（合成崩溃）** | clean restart、强杀 host、tx/op 恢复、自动重启 workers、worker 崩溃自动重启+SafeMode；未做真实断电/蓝屏、自动 fallback 到 Previous |
| Supervisor/worker 不监听 TCP/UDP、无网络出站 | **设计满足** | 代码只用 named pipes/文件/进程；未抓包审计；不能替代安全审计 |
| **VM / 物理机验证** | **VM S0 已做；非 G1** | 隔离 `ThemePack-Win11-26H2`（26300.9457）guest 已跑 26/26+38/38，恢复 clean；无真实 provider；无真实 GPU；**不是完整 M0/G1 证据** |

## 6. 明确未做 / 下一步

- **S0 收尾**：health watchdog / recover fallback（Previous/degrade/SafeMode 完整语义）、运行期 `recover` tx、真实 ACL/对端校验、PSS/Job 记账与单进程 fake 对照、预览/Trial 交互、重复 messageId 重放进仓库。
- **S1–S4**：尚未开始（本轮只做 S0 VM + hardening）。S1 TSF 外壳+自研候选 UI；S2 真实 mpv 壁纸；S3 WPF 透明/命中/DPI；S4 资源账基线；均需在 VM/隔离环境重新搭建（SDK 已随 clean 恢复移除）。
- **M1**：正式契约/schema 落地（对齐 `设计/数据模型/`）、真实主题目录/编译器 `themec` v0、更多 LiveMutation、完整 fake-worker 骨架。
- 当前结论只覆盖 fake 控制面与进程级行为；**没有**真实 TSF/mpv/WPF、性能、安全或兼容结论，**不是** v1 交付物或 G1 通过。

## 7. 约束与卫生

- 主机与 VM（隔离）测试都只写各自临时 data root 与 evidence；没有修改真实壁纸、输入法、注册表、系统配置，也没有修改 `小狼毫皮肤/`。
- evidence 中 `control.token`/`control.pipe` 被覆盖为 `<redacted>`；原始 token/pipe 不写入任何日志/报告；`control.token.redacted` 仅为占位；真实凭据（`labadmin.credential`）不进入仓库。
- `themepack/.tools/dotnet` 是本地工具（`.gitignore` 忽略，~300 MB），不属于产品产物；另一台机器按 `scripts/run-s0.ps1` 提示安装。
- VM 复跑使用现有 `clean` 检查点并在结束时恢复、probe 核对；**VM 现在已回到 clean**，guest 上没有 SDK/代码残留。
- 本目录是 M0 S0 阶段证据，不得作为 v1 交付物或 G1 通过声明；正式结论需后续真实表面/物理设备证据与范围门评审。

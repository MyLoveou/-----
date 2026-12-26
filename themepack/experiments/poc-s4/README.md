# M0 S4 · 性能/资源记账 harness 与初始 baseline（非门）

> 状态：**S4 初始基线已建立**：harness 可稳定输出逐进程 PSS 估计/private WS/shared WS/WS/private commit/handles/threads/child PIDs/Job 累计 CPU；已测 **空 VM idle**、**echo 1/2/4 进程 named-pipe IPC**、**真实 S2 host+mpv 子进程组**、**真实 Supervisor 空闲**。**未测**：真实 `ThemePack.FakeWorker` 基线（本轮 echo 是 stand-in）、TSF 候选 UI before/after、物理机/GPU、shared commit 精确值；**仅初始基线，不是性能阈值/门**。

## Harness：`host/ThemePack.S4Metrics/`（.NET 10，自包含单文件）

- build：`ThemePack.S4Metrics.exe` 73,570,061 B sha256 `c3e2b88e8cdd5f268c9ab4d034350d09ed438df05f43a9762d9002e7ab48cd6b`；`--snapshot/--echo/--spawn/--echo-worker`。
- 逐进程指标（`sample,label,role,pid,ppid,name,cpuMs,userMs,kernelMs,wsBytes,privateWsBytes,sharedWsBytes,pssBytes,privateCommitBytes,handles,threads,queryOk,privatePages,sharedPages`）：
  - `wsBytes` = `GetProcessMemoryInfo.WorkingSetSize`（含共享页；**不能直接相加当总内存**）。
  - `privateCommitBytes` = `PROCESS_MEMORY_COUNTERS_EX.PrivateUsage`（private commit）。
  - **PSS 估计**：`QueryWorkingSet` 拿 working-set 页地址 → `QueryWorkingSetEx` 取每页 `Valid/ShareCount`；private pages 计 4096 B，shared pages 计 `4096/ShareCount`；合计即 PSS 估计。`privateWsBytes` = private pages×4096；`sharedWsBytes` = shared pages×4096（shared WS，不是 shared commit）。
  - child PIDs：Toolhelp32 快照 parent 链；handles/threads：Process；CPU：Process.Total/User/Privileged。
  - **Job 累计 CPU**：harness 建 `Job`（`KILL_ON_JOB_CLOSE`），把子进程/树加入；`JOBOBJECT_BASIC_ACCOUNTING_INFORMATION` 的 `TotalUserTime+TotalKernelTime`（100ns）换 ms；在 `TerminateJobObject` 后查询（含已终止子进程）。
- 坑：`QueryWorkingSet` 对 NULL buffer 在这台 OS 只报 `ERROR_BAD_LENGTH=24` 不给所需大小 → 用 `WorkingSetSize/4096+128` 估页数；`QueryWorkingSetEx` 必须先填 `VirtualAddress`（不是枚举器）。初版 PSS=0 的 `s4-baseline-01/02` 已删；`s4-baseline-03` 为修正后 canonical。
- 运行：`run-s4-baseline.ps1`（hidden 计划任务 `/IT` 中等完整性；S2 host 需要 session 1）；产物在 `evidence/s4-baseline-03/`。

## 初始基线（VM 26300.9457 / 4 vCPU / 8 GB / 1920×1080 / 100% DPI / clean；无 OneDrive；无物理机）

### 1) 空 VM idle（`snapshot-idle.csv` / `snapshot-idle-summary.txt`；39 个可访问进程，排除 harness 自身，3 次×1s）

| 指标 | 均值 / 值 | 噪声（3 次） |
| --- | --- | --- |
| PSS 估计合计 | **503,906,316 B ≈ 480.6 MiB** | 503,594,432–504,063,721（spread 469,289 B ≈ 0.45 MiB） |
| private WS 合计 | 301,506,560 B ≈ 287.5 MiB | spread 487,424 B |
| shared WS 合计 | 1,394,016,256 B ≈ 1329.5 MiB | spread 126,976 B |
| WS 合计（含共享重复） | 1,697,041,067 B ≈ 1618.4 MiB | spread 589,824 B |
| private commit 合计 | 595,402,752 B ≈ 567.9 MiB | spread 0 B |
| handles / threads | 19,569 / 517 | — |

> idle 含 Explorer、任务计划宿主、系统服务（可访问者）；PSS 只按 ShareCount 分摊，跨组共享是估计；不是物理机内存结论。

### 2) echo stand-in workers + named-pipe IPC（`echo-1-e1.csv`、`echo-2-e2.csv`、`echo-4-e4.csv`；每 worker 50 次 ping/echo，均 100% 成功）

| workers | PSS 估计 | private WS | shared WS | WS | private commit | handles | threads | Job 累计 CPU | wall (IPC 50×N) |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | **5,158,600 B ≈ 4.92 MiB**（idle 4,991,843） | 2,682,880 | 17,334,272 | 19,992,576 | 5,402,624 | 194 | 8 | 15.625 ms | 14.9 ms |
| 2 | **10,364,600 B ≈ 9.88 MiB**（idle 10,217,742） | 5,427,200 | 34,570,240 | 40,071,168 | 10,731,520 | 388 | 16 | 46.875 ms | 18.3 ms |
| 4 | **20,746,168 B ≈ 19.78 MiB**（idle 20,372,872） | 10,866,688 | 69,173,248 | 80,171,008 | 21,602,304 | 776 | 32 | 125 ms | 43.3 ms |

- 每个 echo 进程约 PSS ~5.1 MiB / private WS ~2.6 MiB / private commit ~5.2 MiB / ~8 threads；1→2→4 近似线性。Job `TotalProcesses` 原始值为 1/3/7（语义未深究，不用于结论）；`activeProcesses` 结束后 0。
- **这是 S4 echo stand-in，不是 `ThemePack.FakeWorker`**；`ThemePack.FakeWorker` 需完整 pipe/hello/welcome 握手，本轮未起；后续可用真实 fake worker 补基线。
- IPC 轮次少（50/worker）且只 1 次，wall 时间受调度影响（e4 43ms 含进程启动后缓存等）；不作吞吐结论。

### 3) 真实 S2 host + mpv 子进程组（`spawn-s2-host.csv`；harness 起 `ThemePack.S2Host.exe --watch ...`，Job 包含 host+mpv；20 样本×1s，~21.3s；结束 TerminateJob）

- 进程：`ThemePack.S2Host` pid 4548（Job 根）+ `mpv` pid 8548（parent 4548）；`jobBeforeKillActive=2`；终止后 active=0。
- **Job 累计 CPU（终止后）= 75,250 ms**（user 74,765.625 + kernel 484.375；主要是 mpv 软件解码；`mpv-out` 曾报 `Using a software adapter`）。
- 最后样本（20）：host PSS 9,551,631 + mpv PSS 104,416,738 = **113,968,369 B ≈ 108.7 MiB**；private WS 99,979,264 B（≈95.3 MiB）；shared WS 97,947,648 B；WS 197,996,544 B（≈188.8 MiB，含共享重复）；private commit 128,335,872 B（≈122.4 MiB）；handles 823；threads 53。
- 说明：mpv 峰值/首帧前启动（cold start 首次解压）在样本前几秒；GPU 不可用（VM 软件渲染），**不作性能/更轻结论**；仅记录子进程归属与组账口径。

### 4) 真实 Supervisor 空闲（`spawn-supervisor-idle.csv`、`spawn-supervisor-idle-stdout.txt`；7 样本×1s ≈7.9s）

- 自包含 `ThemePack.Supervisor.exe` 73,872,252 B sha256 `daeafd84…`，`--data-root <out>\supervisor-data`；stdout 打印 ready JSON（controlPipe、control.token 文件；token 不落日志）。
- 最后样本（含其 conhost 子进程）：PSS 合计 **14,395,579 B ≈ 13.7 MiB**；private WS 9,170,944 B；shared WS 36,581,376 B；WS 45,821,952 B；private commit 13,131,776 B；handles 372；threads 15；**Job 累计 CPU = 234.375 ms**（7.9s idle）；`jobBeforeKillActive=1`。
- 首样本 supervisor 自身 `queryOk=0`（刚启动/句柄时序），后续 `queryOk=1`；conhost 是重定向 stdout 的子进程，也在组内。

## 口径说明 / 限制

- **PSS 是估计**：按 `ShareCount` 把共享页均摊到所有引用进程（包含组外进程）；`sum(PSS)` 不是精确的物理内存；`sum(WS)` 会重复计算共享页，不能当总内存；`private commit` 是提交量，不是常驻；`shared commit` 未单独采集（shared WS 不等同）。
- Job 累计 CPU 含已终止子进程（终止后查询）；退出子进程的单独 CPU 不再可得；`TotalProcesses` 原始值语义未深究。CPU 总时间是自进程启动累计，不是采样间隔增量（可由相邻样本差算）。
- VM 无 GPU 虚拟化，mpv 软件渲染；4 vCPU/8GB 共享宿主；无物理机/独立 GPU/HDR、无锁屏/全屏/长跑；**不设数值阈值，不以性能数字作为 M0 通过条件**。
- **TSF 候选 UI before/after 成本未测**：方法应为同一 WinForms/Win32 host（隔离 VM、已装 Weasel+自研 UI）在 (a) 无输入法空闲、(b) 触发候选窗、候选可见/关闭各采样；用同一 harness `--attach`（加 `--pid` 树）读 PSS/private commit/CPU/handles；需要重装 Weasel（clean VM 后），本轮未做。
- 真实 `ThemePack.FakeWorker` 1/2/4 基线、共享提交精确值、物理机复测、GPU 归因、吞吐/长稳未做。
- **S4 为基调（非门）**；不是 G1 通过；G1 未评审。

## 文件

- `host/ThemePack.S4Metrics/`：`ThemePack.S4Metrics.csproj`、`Program.cs`。
- `run-s4-baseline.ps1`、`run-s4-task*.ps1`。
- `evidence/s4-baseline-03/`：`snapshot-idle.csv`/`-summary.txt`、`echo-{1,2,4}-e*.csv`、`spawn-s2-host.csv`、`spawn-supervisor-idle.csv`+stdout、`summary.csv`、`s4-log.txt`、`controller-s4-log.txt`、`restore-clean-log.txt`、`vm-after-restore-probe.txt`。
- 失败尝试 `s4-baseline-01/02`（PSS=0 bug）已删；口径记录于本 README。

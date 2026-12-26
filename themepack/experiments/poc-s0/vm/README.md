# S0 隔离 VM 复跑（Hyper-V / PowerShell Direct）

> 状态：**完成一次 VM S0 复跑（含 hardening 后复跑）**；VM 已恢复 `clean`；结果见 `../evidence/vm-03/`。
> 这不是 G1 通过；仅证明 fake-worker 控制面原型在隔离 Windows 11 26H2 guest 上可运行。VM 无真实 GPU。

## 环境与前置

- Hyper-V VM `ThemePack-Win11-26H2`；Windows 11 专业版 26H2，Build **26300.9457**；`THEMEPACKLAB\labadmin`；4 vCPU / 8 GB / 1920×1080；`clean` 检查点存在。
- 主机凭据：`D:\VMs\ThemePackLab\labadmin.credential`（Windows DPAPI，仅主机用户 `cwt` 可解）；**不写入仓库**。
- 所有 Hyper-V/guest 操作需在**主机管理员 PowerShell**中执行；本仓库 helper 用 `Start-Process powershell.exe -Verb RunAs` 包装。
- 脚本假定 VM 名和凭据路径为上述值；可改 helper 参数。
- 执行前置：VM 运行中、`clean` 检查点未被覆盖、guest 可联网（安装 SDK 与 NuGet restore；本次验证可访问 `builds.dotnet.microsoft.com` 与 nuget）。

## 本次实际步骤（可重复）

以下 "elevated" 表示由主机管理员 PowerShell 运行；`vm/` 指外层 `桌面主题包/vm/`。

1. **记录检查点**：`list-checkpoints.ps1` → `checkpoints-before.json`（仅 `clean`）。
2. **打包并投送代码**（本地 zip 排除 `.tools/bin/obj/evidence`；guest 解压到 `C:\ThemePack\themepack`）：
   - `stage-to-vm.ps1 -ZipPath <zip>`
   - 通过 `New-PSSession -VMName ... -Credential ...` + `Copy-Item -ToSession`；再 `Expand-Archive -Force`。
3. **在 guest 安装 .NET SDK 10.0.405**：通过 `vm/guest-invoke.ps1 -CommandFile install-dotnet-guest.ps1`，装到 `C:\ThemePack\themepack\.tools\dotnet`（约 304 MB 下载；2–3 分钟）。
4. **在 guest 运行 S0**：`guest-invoke.ps1 -CommandFile run-s0-guest.ps1` → `C:\ThemePack\evidence\vm-03`。脚本调用 `scripts/run-s0.ps1 -Context vm`：build → xUnit (TRX) → S0Harness（带 `--context vm`）。
5. **收集证据**：`collect-from-vm.ps1 -GuestRun vm-03 -LocalPath <host evidence/vm-03>`（PSSession `Copy-Item -FromSession`）。
6. **恢复基线并核对**：`restore-clean.ps1` → `Restore-VMCheckpoint -Name clean`；等待运行；`probe-guest.ps1` 经 PowerShell Direct 核对 `Dotnet: (not installed)`、`FreeDiscGB≈102`、IP 回到 clean 的 `172.31.174.196`、checkpoint 仅 `clean`。
   - 证据：`../evidence/vm-03/vm-context.json`、`restore-clean-log.txt`、`vm-before-probe.txt`、`vm-after-restore-probe.txt`。

## 本次结果（`../evidence/vm-03/`）

- guest 构建：**0 warnings / 0 errors**；`THEMEPACKLAB` / **26300.9457** / .NET 10.0.405；同一份代码主机本地（`local-07`）和 guest（`vm-03`）都 **26/26 xUnit、38/38 harness checks**。
- 含 hardening 验证：Job Object 关闭杀 worker（xUnit 直测 + 强杀 host 后 worker PIDs 消失）、commit-hang 中强杀 supervisor → 重启恢复 A、自动重新拉起 A workers、tx 标记 RolledBack/Recovered、再 apply B；worker 崩溃自动重启（PID 变、epoch/profile/tx 不变）；重启耗尽进入 SafeMode；启动时自动恢复 Active 的 workers。详见 `../../README.md` §2/§4。
- **VM 已恢复 clean**：`Dotnet: not installed`、checkpoint 数 1、IP 回到 `172.31.174.196`。证据只保留在主机 `evidence/vm-03`；guest 上的 SDK/代码/数据已随 checkpoint 恢复移除。
- 下次 VM 阶段（S1+）需要重跑步骤 2–4（重新安装 SDK 约 2–3 分钟；SDK 缓存不在 clean）。

## 脚本清单

| 文件 | 运行位置 | 用途 |
| --- | --- | --- |
| `list-checkpoints.ps1` | 主机 elevated | 列 VM 状态/检查点 |
| `stage-to-vm.ps1` | 主机 elevated | 复制/解压 host 侧 S0 源码 zip 到 guest（保留 `.tools`） |
| `install-dotnet-guest.ps1` | guest（经 `guest-invoke.ps1`） | 下载并安装 .NET 10.0.405 到 guest repo `.tools\dotnet` |
| `repair-dotnet-guest.ps1` | guest | SDK 目录被部分删除/锁定时：杀 `dotnet/VBCSCompiler/MSBuild`、重装 |
| `run-s0-guest.ps1` | guest | 运行 `run-s0.ps1 -Context vm`，输出到 `C:\ThemePack\evidence\vm-03`（每次改新名字） |
| `collect-from-vm.ps1` | 主机 elevated | 拉回 guest evidence 与 console log |
| `restore-clean.ps1` | 主机 elevated | 恢复 `clean` 并等待 VM 就绪 |
| `probe-guest.ps1` | guest | 探针：OS/build/网络/dotnet/磁盘（不打印凭据） |
| `list-checkpoints` / `vm-context` | — | 本次结果与前置状态 |

> `guest-invoke.ps1` 来自外层 `桌面主题包/vm/`；本目录不含凭据。所有调用由主机 elevated PowerShell 执行，guest 端以 `labadmin` 管理员运行。

## 本次踩坑（已修）

- **不要在 staging 时递归删除整个 `themepack`**：会部分删掉 `.tools\dotnet` 并因 `hostfxr.dll` 被 `VBCSCompiler` 占用而失败（首次 staging 因此把 SDK 弄残）。`stage-to-vm.ps1` 已改为保留 `.tools`、就地 `Expand-Archive -Force` 覆盖源码。
- 若 SDK 不完整：先杀 `dotnet` / `VBCSCompiler` / `MSBuild`，再删 `.tools\dotnet` 重装（`repair-dotnet-guest.ps1`）。
- **VBCSCompiler 常驻**会锁 SDK DLL；正常重装/删 SDK 前需停它。
- PowerShell Direct 的 stdout 在中文 Windows 上经 PowerShell 5.1 `Tee-Object` 会写 UTF-16LE，拉回后已转 UTF-8；`guest-invoke.ps1` 输出偶发中文乱码是 console 编码，不影响 evidence 文件。
- **ControlClient 同一连接串行**：在 host 强杀测试中，若用同一 client 发 `apply.start` 再 `status.get`，会被前一个挂起请求阻塞；必须用第二个 client 观察 in-flight 状态（xUnit 已这样写）。
- 强杀测试只 `Kill()` supervisor host，不杀整棵进程树；worker 由 Job `KILL_ON_JOB_CLOSE` 收走。若没有 Job，worker 也可能因 pipe EOF 自行退出，故另有 `JobObject_KillsProcessWhenHandleCloses` 对无关长跑子进程直测 Job 生效。
- 恢复 `clean` 后 guest DNS/网络可能短暂未就绪（本次恢复后立即 probe 的 `builds.dotnet.microsoft.com` 解析失败，前一分钟仍正常）；重跑前先确认 `DownloadsNet`/网络，或稍等 DHCP/DNS。
- VM 只有 4 vCPU/8 GB、虚拟 GPU，无真实 GPU；任何时间数字仅单次 Debug smoke，不是性能结论。

## 边界

- VM 与主机隔离；测试只写 guest `C:\ThemePack\evidence\...`/临时 data root；未改主机真实壁纸/输入法/注册表/系统配置，也未改 guest 的真实桌面配置（fake 外部状态只在 temp data root）。
- 每轮按 `clean` 检查点恢复；不覆盖 `clean`。未创建其他检查点。
- S1–S4/M1 的 VM 验证尚未开始；本目录只覆盖 S0。

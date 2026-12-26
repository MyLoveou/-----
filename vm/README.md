# ThemePackLab · 隔离测试虚拟机

> **状态：已配置可用（2026-12-26 16:02 +08:00）。** 仍在思考阶段；这里只是测试基础设施，不是主题包实现。**尚未在 VM 里做任何主题/壳层测试。**

## 一眼看

| 项 | 配置 |
| --- | --- |
| 虚拟化 | Hyper-V（主机已启用；Windows 11 Pro） |
| VM 名称 | `ThemePack-Win11-26H2` |
| 客户机系统 | Windows 11 专业版 26H2，Build **26300.9457**，中文（zh-CN） |
| 规格 | **4 vCPU，8 GB 静态内存**，128 GB 动态 VHDX，1920×1080 虚拟显示器 |
| 固件 | Generation 2 · **Secure Boot On**（MicrosoftWindows 模板）· **vTPM On** |
| 网络 | `Default Switch`（NAT）· VM IPv4 `172.31.174.196` |
| 账户 | 本地管理员 `labadmin`（凭据见下） |
| 开机自启态 | VM 当前 Running；已自动登录一次桌面；无人值守已装好并复测 PowerShell Direct |
| **基线检查点** | **`clean`**，Standard，2026-12-26 16:01:48（自动检查点关闭） |
| 磁盘路径 | `D:\VMs\ThemePackLab\`（Config / Disks / ISO） |
| 当前增量盘 | `D:\VMs\ThemePackLab\Disks\ThemePack-Win11-26H2_3FEBF7BD-4665-4BED-9BB7-D8902A78242B.avhdx`（由 `clean` 分出） |

截图见 [vmconnect-clean-preview.png](vmconnect-clean-preview.png)（干净的 Windows 11 桌面，1920×1080）。配置快照/摘要：[vm-summary.json](vm-summary.json)、[guest-baseline.txt](guest-baseline.txt)、[checkpoint-clean.txt](checkpoint-clean.txt)。

## 隔离原则

- **主题/壳层的任何试验都不在主机上做**：不在主机安装壳层工具、不注入资源管理器、不改开始菜单、不替换系统文件。主机只保留文档、脚本与只读检查。
- VM 是本机 Hyper-V 的独立来宾；使用独立虚拟磁盘、独立本地账号，不共享主机文件夹，不使用主机日常账号。网络是 NAT，非主机目录共享。
- **测试前建检查点、测试后恢复**：`clean` 是基线，不要覆盖它；每个测试先建自己的检查点（如 `test-<short>`），结束恢复 `clean`。
- **VM 只证明功能/安全/回滚/更新兼容**。虚拟 GPU 不能代表裸机性能；反作弊/电源/真实 GPU 仍要另用独立物理设备，不能用日常主机。

## 怎么用

以下命令涉及 Hyper-V 的操作要在**主机管理员 PowerShell** 中执行。本机自动化用 `Start-Process powershell.exe -Verb RunAs ...` 是可行的（UAC 设置为自动提升）；普通工具调用里先用 elevated wrapper。

```powershell
# 看状态 (elevated)
powershell -ExecutionPolicy Bypass -File "D:\Project\灵感项目\桌面主题包\vm\40-status.ps1"

# 连接屏幕
vmconnect.exe localhost ThemePack-Win11-26H2

# 在客户机里运行一段 PowerShell（通过 PowerShell Direct；elevated）
powershell -ExecutionPolicy Bypass -File "D:\Project\灵感项目\桌面主题包\vm\guest-invoke.ps1" `
  -CommandFile "D:\Project\灵感项目\桌面主题包\vm\guest-baseline.ps1" `
  -OutFile "D:\Project\灵感项目\桌面主题包\vm\guest-baseline.txt"

# 恢复基线（确认后；会把 VM 回到 clean 的 16:01:48 状态）
Restore-VMCheckpoint -VMName ThemePack-Win11-26H2 -Name clean -Confirm:$false

# 给当前测试留快照（名称不要用 clean）
Checkpoint-VM -Name ThemePack-Win11-26H2 -SnapshotName "test-<short>" -Confirm:$false
```

- 关机建议在客户机里执行 `Stop-Computer -Force`（`52-set-static-memory.ps1` 就是这么做的）；不要用主机上「Turn off」粗暴断电。PowerShell Direct 可直接执行客户机脚本。
- **登录凭据**：用户名 `labadmin`。凭据加密保存在 `D:\VMs\ThemePackLab\labadmin.credential`（Windows DPAPI，只有用户 `cwt` 可解密）；`labadmin.username` 存用户名。本文不写明文口令。unattend 答案 ISO 中也含同一个仅限本机的测试口令。
- 生成的 `autounattend` 源在 `D:\VMs\ThemePackLab\ISO\answer\autounattend.xml`（模板在 [autounattend.template.xml](autounattend.template.xml)）。

## 这次是怎么装成的（故障与绕行记录）

1. **获取镜像**：通过 [Fido](https://github.com/pbatard/Fido)（GPLv3）从 Microsoft 官方下载器链路取得 `Windows11_Client_x64_zh-cn_26300_9457.iso`（8.49 GiB）。
   - SHA-256：`B795B52D598BF8FDEA5975844731F4A50C5713876CEFC513884354272B023AF0`
   - 与公开的 Windows 11 Client 26300.9457 哈希列表一致；文件在 `D:\VMs\ThemePackLab\ISO\`。
   - 镜像：Windows 11 Home/Pro/Edu 中文；WIM index **4 = Windows 11 专业版**（3 教育、6 专业工作站等同盘）。
2. **创建 VM**：Hyper-V Gen2、4 vCPU、静态 8GB、128GB VHDX、Default Switch、自动检查点关。vTPM 初次失败（host 没有 key protector），用 `New-HgsGuardian` + `New-HgsKeyProtector` + `Set-VMKeyProtector` 配好本地保护器后成功；Secure Boot 模板 MicrosoftWindows。
3. **第一个失败**：直接把 26H2 ISO 当 SCSI DVD 启动，Hyper-V UEFI 报 `SCSI DVD (0,1) The boot loader failed`（即使关 Secure Boot、换启动顺序也一样；ISO 的 EFI El Torito 分区/文件存在）。原因未查明，不再在这条路上耗。
4. **成功路径**：停 VM → 对 128GB VHDX 初始化 GPT，建 300MB EFI + 16MB MSR + NTFS 主分区 → `DISM /Apply-Image` 把 WIM index 4 应用进去 → `bcdboot /f UEFI` → 把 `specialize` + `oobeSystem` 的 unattend 放到 `WINDOWS\Panther\Unattend.xml`（和 Sysprep 目录各一份）→ 移除所有 DVD → 只从硬盘、Secure Boot On 启动。
5. **首次启动**：自动完成 OOBE → 本地管理员 `labadmin` 自动登录（AutoLogon 5 次）→ 运行 FirstLogonCommands（关休眠/关显示器超时、关「更新后完成设置」提示、显示时钟秒）→ 稳定。首次开机过程中有数次自动重启（进入桌面/注销/登录循环完成后正常）。
6. **可复现性调整**：发现 `New-VM` 继承 Dynamic Memory（内存 8GB→1.8/2.4GB 浮动）；用客户机内 `Stop-Computer -Force` 干净关机，`Set-VMMemory -DynamicMemoryEnabled $false -StartupBytes 8GB`，同时 `Set-VMVideo` 把显示设成 1920×1080，重启并确认客户机可见内存为 8.0GB。
7. **基线检查点**：2026-12-26 16:01:48 创建 `clean`（Standard，VM 运行态，自动检查点已关）。之后所有测试从它出发。

### 已核实的客户机信息

- `THEMEPACKLAB\labadmin`，Windows 11 专业版 26H2，**10.0.26300.9457**，时区 China Standard Time，显示器 1920×1080，可见 RAM 8.0GB，C: 空闲约 102GB，PendingReboot = False。
- PowerShell Direct（`Invoke-Command -VMName ... -Credential ...`）可用；host 用管理员 PowerShell 访问。
- 没有安装任何主题工具/壳层补丁/第三方软件；只有 Windows 原始镜像 + unattend 的基础设置。

### 已知限制（诚实记录）

- **Windows 激活状态为 5（通知/未激活）**：用的是零售消费者 ISO，没有产品密钥/激活。它可能显示「激活 Windows」水印或限制「个性化」设置，这是当前基线的限制。授权/激活按用户此前决定不阻塞当前工作，未做绕过；若以后要做依赖激活状态的主题/UI 测试，可另建官方 Windows 11 Enterprise Evaluation (90 天) 的干净 VM 或使用获得许可的测试环境。
- **VM 性能不代表实机**：Hyper-V 虚拟显卡、无真实 GPU 功耗/电池；任何性能结论以独立物理测试设备上的实测为准（不是本机日常桌面）。
- 没有开始「主题实施测试」：截至本记录只有环境验证（启动、PowerShell Direct、截图、配置检查）。

## 脚本与日志地图（`vm/`）

| 文件 | 用途 |
| --- | --- |
| `probe-hyperv.ps1` / `probe-hyperv.log` | 只读探测 Hyper-V 能力、VMSwitch、现有 VM |
| `10-create-vm.ps1` / `11-enable-tpm.ps1` | 创建 VM、配置 vTPM（HgsGuardian）与 Secure Boot |
| `autounattend.template.xml` / `make-answer-iso.py` | 无人值守答案模板（含密码占位符，不存明文）→ 生成答案 ISO |
| `20-inspect-iso.ps1` / `wiminfo.txt` | 只读挂载 ISO 并读 WIM 索引 |
| `30-install-os.ps1` | 第一次尝试的 DVD 启动路径（失败，留作记录） |
| `50-deploy-wim.ps1` / `deploy-wim.log` | **成功路径**：离线应用 install.wim + bcdboot + 首次启动 |
| `52-set-static-memory.ps1` | 干净关机→改为静态 8GB/1920×1080→重启→验证 PS Direct |
| `40-status.ps1` / `41-final-summary.ps1` | 状态查询 / 生成 `vm-summary.json` |
| `guest-invoke.ps1` / `guest-baseline.ps1` / `guest-check.ps1` | PowerShell Direct 调用与客户机基线信息采集 |
| `capture-vmconnect.ps1` | 用 GDI PrintWindow 截取 VMConnect 窗口（主机的 CUA 未获该 app 授权，所以用脚本截图） |
| `vmconnect-clean-preview.png` | 干净桌面截图（1920×1080 桌面，由 VMConnect 窗口捕获） |
| `downloads/` | Fido 脚本与 ISO 下载辅助（下载工具） |

> 运行 VM/读取 Hyper-V 的脚本需要管理员：在主机用 `Start-Process powershell.exe -Verb RunAs ...` 启动。**所有主题/壳层测试只在 VM 里做；主机保持只读文档。**

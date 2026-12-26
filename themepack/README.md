# 桌面主题包 · 实现仓库（M0 S0 + hardening + S1 预览切片 + 原始 Weasel 构建 + VM 真实输入基线 + 自研候选窗 in-host 接缝）

> **状态：M0 S0 第一批 + hardening；S1 第一切片（自研候选窗渲染器 + 只读预览）+ 原始 WeaselTSF/Server/Deployer x64 构建成功 + VM 真实输入基线 + **自研候选窗首个 in-host 接缝**（ThemePackPanel 替换 WeaselPanel；Aurora 深色/空格/点击/Lumen 竖向）+ **第二宿主（Win32 EDIT）+ 自研 WeaselServer 构建 + 官方 data 组合 + 150%/175% DPI 宿主内验证**；Notepad/浏览器/UWP/管理员宿主、200% DPI/多屏、完整 22 色/图标未做；S0 仍未全项收口，G1 未评审，不是可发布产品。**

> **G1 状态（round 17 预审）**：**G1 未通过（pre-review）**——S1/S2/S3 未 go、M1 未完成；范围门与 ADR 待用户批准。见 [`设计/15-G1-预审报告.md`](../设计/15-G1-预审报告.md)、[`G1-STATUS.json`](docs/G1-STATUS.json)。
> 2026-12-27 · 对应设计 [00–06 / 11 / 14](../设计/00-设计基线与索引.md)。
> **2026-12-27 代码质量重构**：已按用户五条要求（一模型一文件、字段/方法注释、工具封装、函数 ≤50 行、目录分层）重构全部实现与测试；规范见 [docs/CODE_STYLE.md](docs/CODE_STYLE.md)，验证与差异审计见 [experiments/refactor-20261227/README.md](experiments/refactor-20261227/README.md)。门禁：`check-quality.py` 0 违规、build 0 warnings、26/26 tests、38/38 harness、12/12 preview（PNG 逐字节一致）。

这是用户要求「进行实现阶段」后建立的实现仓库。当前覆盖 **06 的 M0 S0：fake-worker 控制面原型**，以及 **S1 第一切片：自研候选窗渲染器 + `WeaselThemePreview` 只读 harness**；真实核心（`themec` 编译器、完整宿主矩阵/in-host 候选 UI、mpv 壁纸、WPF widgets/pet、Theme Manager、Studio）尚未实现；首个 in-host 自研候选窗接缝已于 2026-12-27 打通（见下）。

## 本次能做/已做

- **S0 fake worker**：2 个真实子进程（wallpaper/widgets），通过真实 Windows named pipes 与 Supervisor 通信；JSONL 协议覆盖 hello/welcome、describe、prepare、commit、rollback、applyDelta（in-place/rebuild）、pause/resume、health、stop、state/firstFrame/health；12 种故障注入。
- **Supervisor 控制面原型**：单写者 Gate；apply / rollback / disable / restore-baseline / uninstall；journal+pre；**Baseline 先于首次外部写入**；Previous 冻结与 A↔B 往返；Profile effect-first；LiveMutation `profile.apply`（in-place/rebuild、pre 日志、失败不改 Profile/Active）；控制管道 token 认证；`status.get`、`apply.start` 等；独立 host `ThemePack.Supervisor.exe` + `app.exit`。
- **Hardening（本轮新增）**：
  - **Job Object**：每 worker 独立 `KILL_ON_JOB_CLOSE` Job；正常 Stop/Kill 清理 worker 树；supervisor 进程被强杀时 OS 关闭 Job → 收走 workers。
  - **启动恢复**：扫描非终态 `transactions/*.json` 与 `state/ops/op-*.json`，恢复 pre 外部快照/Active/Previous/Profile（含 target profile 记录），标 `RolledBack`/`Aborted` + `Recovered=true`；恢复失败中止启动。
  - **重启拉起 + 自动重启**：clean/crash restart 后按 Active/Profile 自动恢复 workers；worker 异常退出由 monitor 自动重启（3 次、120/240ms 退避），不写 Active/不推进 epoch；耗尽则 `safeMode=true` 并停止重试。
  - **真实崩溃用例**：commit-hang 中只强杀 supervisor → Job 收走 workers → 重启恢复 A、tx 标 RolledBack/Recovered、B 未落盘 → 再 apply B 成功。
- **验证**：`dotnet test` **26/26**；S0Harness **38/38 checks**；主机 `local-07` 与隔离 VM `vm-03` 均通过；详见 [S0 证据与差距](experiments/poc-s0/README.md)。
- **VM**：Hyper-V `ThemePack-Win11-26H2` guest（**26300.9457**）经 PowerShell Direct 运行 26/26 + 38/38；**已恢复 `clean` 并 probe 核对**（SDK/代码已随恢复移除）。脚本与踩坑见 [experiments/poc-s0/vm/README.md](experiments/poc-s0/vm/README.md)。
- **工具链**：本地 .NET SDK **10.0.405** 在 `themepack/.tools/dotnet`（`.gitignore` 忽略；约 300 MB），`global.json` 固定；不依赖主机全局 SDK。
- **S1 第一切片（partial）**：`src/ThemePack.InputPreview`（C++17 + Direct2D 1.0 + DirectWrite + WIC，`/MT`）：把固定候选 `Context` + Weasel 风格样式 JSON 渲染为确定性 PNG；2 主题（水平深色/垂直浅色）× 2 Context × 96/144/192 DPI；**12/12 renders、12/12 checks**，主机 `preview-local-01` 与 VM `preview-vm-01` 均通过，exe SHA256 一致。VM 26300.9457 上以 native exe 运行（无需 SDK），已恢复 clean。**WeaselTSF/CandidateList/IPC/WeaselServer/librime 未构建，未接入 WeaselUI，未验证 in-host/点击/提交/宿主矩阵；不是 S1 go 或 D17 结论**。详见 [S1 README](experiments/poc-s1/README.md)。视觉：[contact sheet](experiments/poc-s1/preview-contact-sheet.png)、[DPI 对照](experiments/poc-s1/preview-dpi-scaling.png)。
- **S1 原始 Weasel x64 构建（本轮新增）**：在主机 build cache `C:\ThemePackBuild` 从 pin `3c7b5a5f…` 构建成功 `weaselx64.dll`（1,091,072 B）、`WeaselServer.exe`（2,317,824 B）、`WeaselDeployer.exe`（1,218,560 B），x64 Release、0 errors；工具链 MSVC 14.44.35207 / v143 / SDK 10.0.26100 / ATL+MFC（补装到主机 BuildTools）/ Boost **1.88.0** / prebuilt librime **1.19.0**。证据与日志：[evidence/build-01/README.md](experiments/poc-s1/evidence/build-01/README.md)。**仍是上游 WeaselUI；未接自研 renderer，未在 VM 安装/注册/运行，未验证真实输入/候选/提交/宿主矩阵；不是 S1 go 或 D17 结论**。构建在主机（未在主机运行壳层/输入法），与设计“构建工具只在 VM”有偏差，已记录；librime pin mismatch 与 Boost 1.88 需固化。
- **S1 VM 真实输入基线（本轮新增）**：在隔离 VM 静默安装官方 Weasel **0.18.0**（clean 起点），选中“小狼毫”后，在自建 WinForms 宿主中输入 `nihao` → **宿主进程内候选窗** → 空格提交 `你好`；随后把 64-bit TSF `InprocServer32` 指向我们的 `C:\ThemePack\build-weaselx64.dll`，新宿主实际加载该 DLL（modules 记录）并同样出候选/提交。**候选 UI 仍是上游 WeaselPanel/D2D**，不是自研接缝；只测 1 个 WinForms 宿主 / 100% DPI / 空格提交。证据：[s1-raw-input-01/README.md](experiments/poc-s1/evidence/s1-raw-input-01/README.md)。VM 已恢复 clean 并 probe 核对；官方安装/注册表/任务均移除。
- **S1 自研候选 UI 首个 in-host 接缝（本轮新增）**：新增 `ThemePackPanel` 替换 `WeaselUI/UIImpl` 的 `WeaselPanel`；`WeaselUI.vcxproj` 加入 `ThemePackPanel.cpp` + InputPreview 19 个 cpp，保留 `weasel::UI` facade/TSF/IPC/server 不变。VM 中自研 TSF（`weaselx64.dll` 1,010,688 B，sha256 `2b003892…`）被宿主加载，`nihao` 显示 **Aurora 深色圆角候选窗**（自研 renderer 绘制）；空格→`你好`；鼠标点击第 3 候选→`逆號`（`mouse.select index=2`）；`THEMEPACK_S1_THEME` 切 Lumen 浅色→竖向窗口 + hover；前景保持 `ThemePack S1 Typing Host`。**仍是部分 S1**：仅 1 个 WinForms 宿主/1920×1080/100% DPI、16 色子集、未做图标/inline preedit/翻页/多宿主/DPI 矩阵；候选窗是 `UpdateLayeredWindow` 弹出窗（非最终 DComp 性能结论）；详见 [s1-custom-ui-01/README.md](experiments/poc-s1/evidence/s1-custom-ui-01/README.md)。
- **S1 第二宿主 + 自研 WeaselServer 组合（本轮新增）**：①新增经典 Win32 EDIT 独立进程 host（C++，`hosts/win32-edit-host/`，exe 164,352 B sha `d05f4026…`）；VM 中 `nihao`→自研 Aurora 候选窗（`render ok=1 px=463x149 cands=5`）→空格→EDIT 文本 **`你好`**；前景保持 `ThemePack S1 Win32 Host`，modules custom DLL。②官方安装后备份官方 server（sha `eed64f58…`），换成 build-01 的 `WeaselServer.exe`（2,317,824 B，sha **`db33fb0d…`**），进程 Path/hash 核对；官方 data 68 files 未改；自研 UI + 自研 server + 官方 data 下 `nihao`→候选→`你好`。证据 [host-matrix-win32-01](experiments/poc-s1/evidence/s1-host-matrix-win32-01/README.md)、[server-our-build-01](experiments/poc-s1/evidence/s1-server-our-build-01/README.md)。**仍不是完整矩阵**：未测 Notepad/Edge/UWP/管理员宿主、150–200% DPI、多屏；自研 WeaselDeployer 未测。
- **S1 DPI 矩阵（本轮新增）**：`win32_edit_host.cpp` 改为 per-monitor-v2（`SetProcessDpiAwarenessContext`，重编 sha `699977ed…`）；VM `PerMonitorSettings DpiValue=2/4` + 重启得到 **144 DPI（150%）/168 DPI（175%）**（SetDPI 工具在本 VM 无效；200% 未达成）。同一个自研 UI DLL：`panel.log render ok=1 dpi=144 px=694x223`、`dpi=168 px=809x260`（100% 是 463x149），截图清晰；`nihao`→候选→空格 `你好`；前景保持 host。证据 [s1-dpi-150](experiments/poc-s1/evidence/s1-dpi-150-win32-01/README.md)、[s1-dpi-175](experiments/poc-s1/evidence/s1-dpi-175-win32-01/)。仍未测 200%/多屏/混合 DPI/WinForms 非100%/Notepad等；**S1 未完成**。
- **S1 宿主矩阵/恢复补测（round 7）**：①**打包版 Notepad**（`Microsoft.WindowsNotepad 11.2605.34.0`，MSIX WinUI 桌面应用，非纯 UWP）：`EnumWindows` 找 class=`Notepad`；`nihao`→自研 Aurora 候选窗→空格→剪贴板 **`你好`**；Notepad modules custom DLL；panel `px=463x149`。②**elevated 管理员 Win32 host**：控制器 `/RL HIGHEST` 日志 `admin=True highIntegrity=True`；`nihao`→候选→`你好`；前景 host。③**clean 恢复后**：`rimeInstalled=False`、TSF 未注册；普通 `nihao` 文本输入正常；切中文出现 **Microsoft Pinyin 系统候选条**（首启 Bing 提示抢焦点，中文提交未完成；**未跑官方 uninstaller**）。④200%：`DpiValue=4/5/6/8` 均 168（175%），本 VM 未达 200%。证据 [notepad](experiments/poc-s1/evidence/s1-host-matrix-notepad-01/README.md)、[admin](experiments/poc-s1/evidence/s1-host-matrix-admin-01/README.md)、[restore-input](experiments/poc-s1/evidence/s1-restore-system-input-01/README.md)。S1 仍 partial。
- **S2 首轮探针（round 8，2026-12-27）**：目标 VM 26300.9457 的桌面为 **raised**（`Progman ex=0x00200080` 含 `WS_EX_NOREDIRECTIONBITMAP`；`SHELLDLL_DefView` 是其 `WS_EX_LAYERED` 子窗；Progman 无 WorkerW 子窗；顶层 WorkerW 全部隐藏无子窗）。真实 mpv `v0.42.0-269-gafd386480` + 自生成 test-pattern.mp4：**0x052C 超时/树不变**；raised **A′**（mpv 顶层窗 `WS_EX_LAYERED` 或 plain WS_CHILD，挂 Progman 且 z 序在 DefView 下）结构/矩形/树正确但**截图无视频像素**（默认壁纸）；挂 DefView 的 FolderView 之下也黑；顶层则视频可见但盖图标（不可接受）；naive E（DefView→mpv）图标在、视频黑。**A/A′ 首轮不成立；DComp/H2/静态兜底未做；不宣称 9457 动态不可行，进入 D04 范围门评估**。见 [S2 README](experiments/poc-s2/README.md)。
- **S2 关键发现：`mpv --wid=0`（H3）在 26300.9457 成立（round 9）**：真实 mpv 自带 desktop mode 自己创建 `Progman → WorkerW → mpv` 子窗，视频**在桌面图标之下可见**、回收站/Edge 图标可见；双击回收站可正常打开资源管理器（视频继续在壁纸层）、mpv 不抢焦点/无任务栏按钮、退出后桌面恢复、无 mpv 顶层残留。对照：`--wid=Progman`（WorkerW 存在后）也可在图标下；`--wid=DefView` 丢图标拒绝；首轮宿主手写 SetParent（无 WorkerW）无像素。**H3 偏离设计 H1/H2，需 ADR/评审**；薄 Host、静态 `IDesktopWallpaper` 兜底、Explorer 重启/锁屏/暂停恢复/长稳未做；S2 未 go，D04 暂不触发。证据 [s2-wid-01](experiments/poc-s2/evidence/s2-wid-01/README.md)、[s2-wid-02](experiments/poc-s2/evidence/s2-wid-02/README.md)、[S2 README](experiments/poc-s2/README.md)。
- **S2 薄 Host PoC + 静态兜底（round 10）**：`experiments/poc-s2/host/ThemePack.S2Host/`（.NET 10 单文件自包含 WinExe）：`--wid=0` 启动真实 mpv + 私有 named-pipe JSON IPC；`s2-host-01` 验证 `playing→paused→resumed→stopped`：pause 后 time-pos delta 0.000、恢复 4.067；截图差分 playing 6.665 / paused 0.000 / resumed 4.414；前景 Shell_TrayWnd、仅 Progman 顶层、无 mpv 任务栏；`quit` 正常退出。`s2-static-07`：registry baseline + `SystemParametersInfo` 设置 test-pattern（diff 116.7）/恢复 Spotlight（diff 3.845）成功；**`IDesktopWallpaper` 在 Spotlight 下 Set S_OK 但黑屏，未成立**；最终静态走 SPI，需 ADR/后续。未接 Supervisor/Job/Baseline；未测 Explorer 重启/锁屏/全屏/多屏/长跑；H3 需 ADR；**S2 未 go**。证据 [host-01](experiments/poc-s2/evidence/s2-host-01/README.md)、[static-07](experiments/poc-s2/evidence/s2-static-07/README.md)。
- **S2 Explorer 重启恢复（round 11）**：探针 `s2-explorer-01`：杀 Explorer → 旧 mpv 自动退出、新 Explorer/新 Progman 起来；重新 `--wid=0` 可再次在图标下显示。Host watch 自动恢复 `s2-recover-01`：playing→杀 Explorer→`recovering`→旧 mpv exit 0→新 mpv pid 9156→`recovered`→5s→quit→stopped，host exit 0，`mpv procs after=0`；截图 before 视频 / after-restart 默认壁纸（约 2–3s 恢复窗口）/ recovered 视频在图标下 / stopped 默认；差分 3.87 / 117.185 / 6.064。最新 host 73,561,851 B sha256 `dfb35b9f…`。未做挂住检测/退避/预挂载；未测锁屏/全屏/Win+D/多屏/长跑；S2 未 go，H3/SPI 待 ADR。证据 [explorer-01](experiments/poc-s2/evidence/s2-explorer-01/README.md)、[recover-01](experiments/poc-s2/evidence/s2-recover-01/README.md)。
- **S2 Win+D / 顶层全屏窗口行为（round 19）**：Host+mpv 播放中 Win+D → `fg=Progman`、mpv=1、视频仍在图标下；再 Win+D 恢复。顶层全屏（WinForms 模拟）覆盖桌面时 mpv 仍存活且 CPU 增长 → **无 `wallpaper.pause.fullscreen` 策略**；关闭后视频恢复；host exit 0、mpv 0。未测真实全屏游戏/锁屏/睡眠/多屏；仅一次；S2 未 go。证据 [s2-desktop-01](experiments/poc-s2/evidence/s2-desktop-01/README.md)。
- **S2 Host 全屏暂停/恢复（round 20）**：Host build `77b8785b…`（73,561,851 B）在 watch 循环检测前景全屏窗口（覆盖显示器、非 shell 类）→ IPC pause true、状态 `fullscreen-paused`；离开→pause false、恢复。实测：playing mpv CPU delta 6.75（2s）；全屏时 **delta 0**（15.265625→15.265625）；关闭后 state playing、视频恢复、CPU delta 7.938；host log `fullscreen.pause fg=...|S2 Fullscreen Pause Test` / `fullscreen.resume fg=Shell_TrayWnd`；host exit 0/mpv 0。WinForms 模拟全屏、非真实独占游戏；UWP CoreWindow 被排除；未测多屏/锁屏/睡眠/Win+Tab；CPU 粗测非性能结论。S2 未 go。证据 [s2-fullscreen-01](experiments/poc-s2/evidence/s2-fullscreen-01/README.md)。
- **S3 首轮 PoC：WPF 透明窗/命中/DPI/Manager 覆盖层/layout-edit（round 12）**：`experiments/poc-s3/host/ThemePack.S3PoC/`（.NET 10 / WPF，PerMonitorV2，自包含单文件 131.6 MB，sha256 `97d59162…`）。Widget 普通态 `WS_EX_LAYERED|WS_EX_TRANSPARENT|WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE` + `MA_NOACTIVATE`：真实点击穿透到 Target（targetClicks 0→1），前景不抢；`begin` 显示分窗覆盖层（虚线参考层 `WS_EX_TRANSPARENT` 穿透 + 独立 36×36 手柄），拖拽预览仅内存（rev/epoch 不变），`commit` → profile rev 1→2 / active epoch 1→2 / offset -228,0，`cancel` 恢复、`clamp` 在工作区内；提交后点击穿透恢复（1→2）。**100% 与 150%（144 DPI，PerMonitorV2；同 offset -228,0，rect 按 1.5× 缩放、48px 边距）通过**；200% VM 不可达。未做 pet per-pixel alpha、toolwindow/DPICHANGED 对照、多屏/Win+D/开始菜单/任务栏、真实 Supervisor/Job/Baseline、性能长稳；harness 用 Target 作 owner，hidden owner 未验证；**S3 未 go**。证据 [S3 README](experiments/poc-s3/README.md)、[100%](experiments/poc-s3/evidence/s3-poc-02/README.md)、[150%](experiments/poc-s3/evidence/s3-poc-150-01/README.md)。
- **S3 pet per-pixel alpha + 干净全流程（round 13）**：`s3-poc-04`（pet 版 exe 131,576,649 B sha256 `4b9f8611…`）：透明 WPF Pet 椭圆（不加 `WS_EX_TRANSPARENT`）不透明中心点击 → petClicks 0→1、target 不变；pet 矩形内透明角点点击 → pet 不变、target 0→1（alpha=0 穿透）；随后 widget 点击 target 1→2；begin/drag/preview/commit rev1→2/epoch1→2/offset -228,0；提交后 target 2→3；cancel/clamp 通过。OneDrive 自启弹窗需在 VM 关闭自启后剔除（`s3-poc-03` 失败已删）。pet 150% 未重跑；hidden owner/DPICHANGED、多屏、Win+D/开始菜单/任务栏、真实 Supervisor/Job/Baseline 未做；**S3 未 go**。证据 [s3-poc-04](experiments/poc-s3/evidence/s3-poc-04/README.md)。
- **S4 记账 harness + 初始 baseline（非门）**：`experiments/poc-s4/host/ThemePack.S4Metrics/`（自包含 exe 73.57 MB sha256 `c3e2b88e…`）：逐进程 PSS 估计（`QueryWorkingSet`+`QueryWorkingSetEx` 按 ShareCount 均摊）、private WS、shared WS、WS、private commit（`PrivateUsage`）、handles/threads、child PIDs（Toolhelp）、Job 累计 CPU（`JOBOBJECT_BASIC_ACCOUNTING_INFORMATION`，终止后含子进程）。`s4-baseline-03`：**空 VM idle**（39 进程）PSS ≈ **480.6 MiB**（3 次噪声 ±0.45 MiB）、privateWS 287.5 MiB、commit 567.9 MiB；**echo 1/2/4** PSS 4.92/9.88/19.78 MiB、Job CPU 15.6/46.9/125 ms、IPC 50/100/200 次全成功；**真实 S2 host+mpv** 组 PSS ≈108.7 MiB、privateWS 95.3 MiB、commit 122.4 MiB、Job CPU 75.25 s（VM 软件解码）；**Supervisor idle** PSS ≈13.7 MiB、commit 12.5 MiB、Job CPU 234 ms。未测真实 FakeWorker/TSF 候选成本/物理机/shared commit；非阈值/非门。证据 [S4 README](experiments/poc-s4/README.md)。
- **M1 首切片：themec v0 + Source/Pack 契约 + golden fixtures（round 14）**：新增 `themec/`（.NET 10，独立项目；`init/validate/compile/export/verify/catalog`）与 `contracts/`（source/pack/capabilities/state JSON Schema、golden pack/zip、catalog、examples）、`samples/aurora-mini/`。`init` 与 sample 14 文件逐字节一致；`compile` 两次 13 文件全字节一致，generation **`sha256:27f3ecd5…`**；`export` 两次 zip sha **`c77174d6…`**；`verify` pack+zip OK；负例 token 未解析/循环、未知/不可用 capability、篡改 artifact、额外 exe、generation 不一致均正确报错。**25 PASS / 0 FAIL**；JSON Schema 合约 `CONTRACTS_OK`。未做真实 FakeWorker/Supervisor E2E、ApplyTransaction/LiveMutation/ops/Baseline M1 串联、ipc/ops/tx schema、真实 Weasel 生成器；**M1 未完成，G1 未评审**。证据 [poc-m1 README](experiments/poc-m1/README.md)、[themec README](themec/README.md)、[contracts README](contracts/README.md)。
- **M1 契约扩展（round 15）**：`contracts/schema/ipc/envelope-1.json`（WireEnvelope 信封/词表/ErrorObject）、`state/{previous,baseline,tx-pre,tx-journal,op-pre,op-journal}-1.json`（按 S0 真实持久化样本）；`fixtures/s0-state/`（local-07 真实 active/previous/baseline/tx.pre/tx.journal/op.pre/op.journal）、`fixtures/ipc/`（hello/welcome/firstFrame 示意）。`validate-contracts.py` 覆盖 **30 项**全 `CONTRACTS_OK`；`run-m1.ps1` 仍 **25 PASS/0 FAIL**。仍未做：ipc **载荷级** schema、真实 FakeWorker/Supervisor E2E、ApplyTransaction/LiveMutation/Baseline 的 themec 串联、真实 Weasel 生成器。
- **M1 worker 载荷级 schema（round 22）**：`contracts/schema/ipc/payloads-1.json`（`$defs`：hello/welcome/prepare/commit/applyDelta/rollback/pause/stop/firstFrame/health/state，共 11 个，来自 Protocol.Messages）+ `fixtures/ipc/payloads/` 11 个示例；`validate-contracts.py` 共 **41 项 CONTRACTS_OK**。仍缺控制通道 ControlRequest/Response schema、describe/resume 载荷；真实 FakeWorker/Supervisor E2E、themec→事务串联、真实 Weasel 生成器仍未做。**M1 未完成，G1 未通过。**
- **S1 官方卸载/系统输入（round 16）**：VM 安装官方 Weasel 0.18.0 → TSF 指向自研 UI → 自研候选→`你好`；运行 **官方 `uninstall.exe /S`**（exit 0）：`weasel-0.18.0` 目录消失、TSF `InprocServer32` 空、`WeaselServer/WeaselDeployer` procs 0、卸载注册项无；`C:\Program Files\Rime` 空父目录残留。卸载后普通文本 `nihao` 正常（modules 空）；Shift 后 **Microsoft Pinyin 系统候选条**可见，首启 Bing 提示抢焦点 → 中文提交未完成。证据 [s1-uninstall-01](experiments/poc-s1/evidence/s1-uninstall-01/README.md)。S1 仍不 go。
- **S1 浏览器 Edge + Windows Search/UWP（round 18）**：Edge（Chromium）内自研 Aurora 候选窗成功（`msedge[7044]:custom-ui.dll`；空格→剪贴板 `你好`；`panel.log` 缺失因 Edge 未继承 env）；选择坐标变化坑（`select-weasel9` 拼 1715,1051；旧 1752 命中 Quick Settings → `edge-01` 负例显示 MS Pinyin）。**Windows Search/开始（UWP）失败**：显示 Microsoft Pinyin 候选条+首启提示，SearchHost/StartMenu/TextInputHost 无 custom modules → UWP 未加载 Weasel 自研 TSF；打包宿主以 Notepad 为准；纯 UWP 仍未支持。证据 [edge-02](experiments/poc-s1/evidence/s1-host-matrix-edge-02/README.md)、[edge-01](experiments/poc-s1/evidence/s1-host-matrix-edge-01/README.md)、[startsearch-01](experiments/poc-s1/evidence/s1-host-matrix-startsearch-01/README.md)。S1 仍不 go。
- 没有改动主机壁纸/输入法/注册表/系统配置；没有改动 `小狼毫皮肤/`；fake worker 只写测试 data root 内的 `external\` 假状态。

## 快速开始

```powershell
cd D:\Project\灵感项目\桌面主题包\themepack
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\run-s0.ps1 -Out D:\temp\s0-new-run -Context host
```

脚本：设定 `DOTNET_ROOT` → `dotnet build ThemePack.slnx` → `dotnet test`（TRX 到 evidence）→ S0Harness（control pipe / worker 管道 / 故障注入 / 指标 / worker 自动重启）。输出目录必须不含旧 `data-root`。

手动命令：

```powershell
$env:DOTNET_ROOT = "D:\Project\灵感项目\桌面主题包\themepack\.tools\dotnet"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"; $env:DOTNET_NOLOGO = "1"
dotnet build ThemePack.slnx -v:minimal
dotnet test tests\ThemePack.S0.Tests\ThemePack.S0.Tests.csproj
dotnet run --project src\ThemePack.S0Harness\ThemePack.S0Harness.csproj -- --out D:\temp\s0-new-run --context host
```

需要 .NET 10 SDK 的机器：`scripts/dotnet-install.ps1 -Channel 10.0 -InstallDir .tools\dotnet -NoPath`（需要网络）；`global.json` pin `10.0.405`。本仓库不提交 `.tools/` 二进制。

## 目录

| 路径 | 内容 |
| --- | --- |
| `src/ThemePack.Core/` | S0 共享模型/协议/ID/假主题目录（**原型子集**）；**所有常量在 `Constants/`**（`ErrorCodes`、`Catalog/` 枚举值、`Protocol/`、`Fake/`、`S0OptionIds`、`IdConstants`、`SerializationDefaults`） |
| `src/ThemePack.Supervisor/` | `Runtime/`（`SupervisorRuntime` partial：事务/恢复/监控/状态等）、`Workers/`、`Control/`、`State/`、`Options/`、`Utilities/`、**`Constants/`**（JobObject/PID 指标/自动重启/Supervisor 默认超时）、`Hosting/Program.cs` 独立 host |
| `src/ThemePack.FakeWorker/` | 独立 fake worker 进程；协议与故障注入；详见其 [README](src/ThemePack.FakeWorker/README.md) |
| `src/ThemePack.S0Harness/` | 证据 harness（真实 control pipe + mock 外部状态 + 故障场景 + 自动重启检查；`--context host/vm`） |
| `tests/ThemePack.S0.Tests/` | **26** 个 xUnit（happy path、故障、Profile、并发、三出口、重启、worker 直连、独立 host、Job、自动重启、SafeMode、强杀恢复） |
| `experiments/poc-s0/` | 证据与完成度对照：[README](experiments/poc-s0/README.md)；`evidence/local-07/`、`evidence/vm-03/`；VM 复跑脚本 [vm/README](experiments/poc-s0/vm/README.md) |
| `src/ThemePack.InputPreview/` | **S1 切片**：自研候选窗渲染器 + 只读 PNG 预览 harness（C++17 / D2D / DWrite / WIC；无 ATL/Boost） |
| `themec/` + `contracts/` + `samples/` | **M1 首切片**：themec v0（init/validate/compile/export/verify）、Source/Pack/State/Catalog schemas、golden fixtures：[themec](themec/README.md)、[contracts](contracts/README.md) |
| `experiments/poc-s4/` | **S4 资源记账 harness + 初值**：PSS/WS/commit/Job CPU/child PIDs；idle/echo 1-4/S2 host+mpv/Supervisor idle：[README](experiments/poc-s4/README.md) |
| `experiments/poc-s3/` | **S3 WPF 首轮 PoC**：透明窗点击穿透、Manager 分窗覆盖层、layout-edit 内存预览/commit/cancel/clamp、100%/150% DPI：[README](experiments/poc-s3/README.md) |
| `experiments/poc-s2/` | **S2 壁纸首轮判别**：桌面树、真实 mpv 挂载探针（A/A′/E）、失败截图/日志、D04 下一步：[README](experiments/poc-s2/README.md) |
| `experiments/poc-s1/` | S1 证据/输入/Weasel 接缝研究：[README](experiments/poc-s1/README.md)；`evidence/preview-{local,vm}-01/`、`build-01/`、`s1-raw-input-01/`、**`s1-custom-ui-01..03/`、`s1-host-matrix-win32-01/`、`s1-server-our-build-01/`**；`weasel-ui-01/`、`hosts/win32-edit-host/`；VM 复跑脚本 [vm/README](experiments/poc-s1/vm/README.md) |
| `scripts/` | `run-s0.ps1`、`dotnet-install.ps1`、`build-s1-preview.ps1`（MSVC）、`run-s1-matrix.ps1`、`check-quality.py`（含常量目录门禁） |
| `docs/CODE_STYLE.md` | **代码规范**：模型一文件一型、**常量统一放 `Constants/`**、字段/方法注释、工具封装、函数 ≤50 行、目录分层、自动门禁与回归要求 |
| `experiments/refactor-20261227/` | 代码质量重构验证：`quality-final.txt`、`preview-png-hash-compare.txt`、`verification.txt`、README（五条要求对照 + 行为差异审计） |
| `experiments/refactor-constants-20261227/` | 常量目录化验证：`Constants/` 清单、`quality-final.txt`、`preview-png-hash-compare.txt`、README（规则/迁移对照） |
| `global.json` / `Directory.Build.props` | SDK pin、编译器设置 |

设计依据：[06 落地方案与验证计划](../设计/06-落地方案与验证计划.md)、[03 架构与协议](../设计/03-系统架构与进程协议.md)、[02 领域/数据契约](../设计/02-领域模型与数据契约.md)、[14 数据模型](../设计/14-数据模型详细设计.md)、[S0 证据与差距](experiments/poc-s0/README.md)。

## 还没做（不要误读）

- **S0 收尾 / G1**：health watchdog、`recover` fallback（Previous/degrade/SafeMode 完整语义）、运行期 `recover`、真实 ACL/对端 PID+SID 审计、PSS/Job 记账、单进程 fake 对照、preview/Trial、更多 S0 故障矩阵。S0 尚未全项通过；G1 未评审。
- **真实技术面**：无 `themec` 编译器、无真实 Theme Source/ThemePack；无 C++ TSF 外壳/in-host 候选 UI（`WeaselThemePreview` 仅有只读渲染原型）；无 mpv/Win32 壁纸；无 WPF widgets/pet；无 Theme Manager/Studio/Authoring Service；无真实输入法、librime、安装器。
- **S1 未完成（更新）**：原始 WeaselTSF/Server/Deployer x64 已构建；VM 中官方 0.18.0 与 build-01 TSF 跑通真实输入；**自研 ThemePackPanel + InputPreview 渲染器已在 WinForms 与经典 Win32 EDIT 两个宿主内显示 Aurora 深色候选、空格提交、点击第 3 候选、Lumen 竖向主题/hover；自研 WeaselServer（build-01）+ 官方 data + 自研 UI 组合跑通 `nihao`→候选→`你好`**；但WinForms/Win32/打包 Notepad/elevated Win32 宿主（Win32 在 100/150/175% DPI）；未做完整 22 色/图标/tips/inline preedit/翻页点击/滚轮实测、纯 UWP/Edge/elevated Notepad、200% DPI/多屏、官方 uninstaller、owned 正式检查、预览拖动；自研 WeaselDeployer 未组合；librime pin mismatch/Boost 1.88/主机构建偏差待固化；build VM 未建。**D17/S1 go 无结论**。
- **S2–S4 部分/未开始**：S2 H3 薄 Host/暂停恢复/静态兜底（SPI）/Explorer 重启自动重拉已验证；S3 WPF 透明/点击穿透/Manager 覆盖层/layout-edit/100%+150%+pet per-pixel alpha 通过；S4 初始 baseline 已建；M1 首切片 themec v0/contracts/golden 已过 25 项检查；S2/S3 收尾、TSF 成本、真实 FakeWorker E2E 与 S1 余项/门待做。
- **LiveMutation 只做了 `profile.apply`**；`surface.rebuild/retry/setEnabled/degrade` 未作为独立 op；ApplyTransaction 运行期 `recover` 未实现；op 启动恢复已写但未有真实崩溃用例。
- **指标**：只有 Process 级 CPU/WS/Private/Handles/Threads（单次 Debug）；无 PSS、无 Job 记账、无单进程 fake 对照；不能当性能结论。
- **安全**：`PipeOptions.CurrentUserOnly`、token/日志脱敏、Job 隔离已做；无显式 DACL 审计/对端校验/网络抓包审计；不能当安全审计。
- **数据模型**：S0 Core 是原型字段子集，未全面对齐 `设计/数据模型/schema/runtime-state.schema.json`；M1 应对齐（`surface.degrade`、PreviewSession、preferences 等未实现）。
- **VM 证据范围**：仅 S0 fake 控制面在 guest 26300.9457 上可运行，且已恢复 clean；不是完整 M0/G1，不代表真实桌面/输入法/壁纸/GPU；无性能/安全/许可结论。

## 下一步（按 06）

1. **S0 收尾**：health watchdog / recover fallback / ACL 对端校验 / PSS 对照 / 运行期 recover / preview-Trial；完成后再评审 S0。
2. **S1 续做**：补完自研 UI 的 22 色/图标/状态 tips/inline preedit/翻页点击与滚轮实测 → 宿主矩阵（Notepad/浏览器/UWP/管理员）、150/200% DPI、多屏、owned/焦点正式检查 → 补测我们的 WeaselServer/Deployer + 官方 data → 固化 pin/构建配方 → go 或 D17 范围门；把 `UIStyle` 全字段映射进主题模型并补 `themec` 样式产物。
3. **S2**：目标 build 真实 mpv 壁纸；**S3**：WPF 透明/命中/DPI/覆盖层；**S4**：资源账基线（PSS/Job 记账、单进程 fake 对照、物理机性能另测）。
4. **M1**：正式契约/schema、`themec` v0、CLI、完整 fake-worker 骨架；把 `surface.degrade`、`UserPreferences`、PreviewSession harness/trial 等纳入。

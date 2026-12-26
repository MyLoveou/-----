# S1 预览 VM 复跑（Hyper-V / PowerShell Direct）

> 本切片只跑原生 `ThemePack.InputPreview.exe` 渲染 PNG；**不需要** guest 有 .NET SDK/VS，clean VM 即可运行。运行后恢复 `clean`。
> 结果：`../evidence/preview-vm-01/`（12/12 renders、12/12 checks、PASS，guest build 26300.9457）；VM 已恢复 clean。

## 步骤

1. 主机构建（BuildTools MSVC）：
   `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build-s1-preview.ps1` → `artifacts\s1-preview\ThemePack.InputPreview.exe`（x64、/MT、SHA256 见证据 `summary.json`）。
2. 投送（主机 elevated）：
   `experiments\poc-s1\vm\stage-s1.ps1 -ExePath <exe> -InputsDir <themepack\experiments\poc-s1\inputs> -MatrixScript <themepack\scripts\run-s1-matrix.ps1>` → guest `C:\ThemePack\s1-preview\`（exe、inputs、matrix 脚本）。
3. guest 运行（主机 elevated 经 `桌面主题包\vm\guest-invoke.ps1`）：
   `experiments\poc-s1\vm\run-s1-guest.ps1` → `C:\ThemePack\evidence\s1-preview-vm-01\`；返回 exitCode/status/renders/checks/exeSha256。
4. 拉回（主机 elevated）：`collect-s1.ps1 -LocalPath <themepack\experiments\poc-s1\evidence\preview-vm-01>`。
5. 恢复：复用 `experiments\poc-s0\vm\restore-clean.ps1` → 核对 VM 回 clean；`experiments\poc-s0\vm\probe-guest.ps1` 输出到证据 `vm-after-restore-probe.txt`。
6. `vm-context.json` 记录 exe hash、构建/运行环境、结果与恢复核对。

## 本次结果与证据

- `vm-run-output.txt`（VM 返回 summary）：exit 0 / PASS / 12 renders / 12 checks / exe SHA256 `99F6…D04E`。
- 证据目录含 12 PNG、12 report JSON、`summary.json`、`vm-context.json`、restore/probe 文件；主机 `preview-local-01` 与 VM 的 exe hash 相同、渲染结果相同（渲染为确定性；时间数字除外）。
- VM 恢复后：`Dotnet: not installed`、C: 空闲 ≈102 GB、IP `172.31.174.196`、checkpoint 仅 `clean`。
- 无凭据/无 token；没有真实桌面配置/输入法写入；没有安装 Weasel/TSF。

## 注意

- 构建在主机 BuildTools 上，执行在 VM；完整 WeaselTSF 的 C++ 构建尚未开始，需按 S1 计划准备 build VM（ATL/MFC、Boost、xmake、子模块 pin）；现有 4 vCPU/8GB clean VM 不含这些工具。
- 预览 harness 是**离屏 PNG**，不是交互窗口；没有点击选择/提交、焦点/owned、宿主内绘制或 UAC 宿主；这些是 S1 下一次迭代。
- 恢复 clean 后 guest 网络/DNS 可能短暂未就绪（probe 中 `DownloadsNet` 曾显示解析失败）；不影响本次原生 exe 运行（无需网络）。
- VM 名 `ThemePack-Win11-26H2`、凭据路径/机制同 `../../poc-s0/vm/README.md`；`stage-s1.ps1`/`collect-s1.ps1` 用 DPAPI 凭据，不写明文。

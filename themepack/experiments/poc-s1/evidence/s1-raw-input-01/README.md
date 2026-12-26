# S1 raw input-01 · 隔离 VM 中真实 Weasel 候选窗 + 提交 + 我们的原始 x64 构建被加载

> 状态：**S1 真实输入基线已验证**（官方 Weasel 0.18.0 与我们的原始 x64 构建都跑通）；**仍是上游 WeaselUI**，没有自研候选 UI；不是 S1 go / D17 结论。

## 结论

1. 在隔离 Hyper-V VM（THEMEPACKLAB，Windows 11 专业版 26H2 **26300.9457**）静默安装官方 Weasel 0.18.0，成功注册 TSF/TIP（CLSID `{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}`），WeaselServer 运行；测试账户语言列表含 zh-Hans-CN（微软拼音 + 小狼毫）。
2. 在交互式会话（session 1）中使用自建 WinForms 文本框宿主，选中“小狼毫”后输入 `nihao`，**候选窗在宿主进程内出现**（`ni hao`，候选 1.你好 2.你好 3.逆號 4.擬好 5.你），按空格提交，文本框读回 **`你好`**。见 `candidate-official.png`、`typing-official.txt`。
3. 用我们 `build-01` 的 `weaselx64.dll`（sha256 `6ea4b089285ea567…`）做 TSF DLL：在 VM 里把 64-bit `InprocServer32` 指向 `C:\ThemePack\build-weaselx64.dll`，新宿主进程 **实际加载了该 DLL**（`modules=C:\ThemePack\build-weaselx64.dll`），同样出现候选窗并提交 `你好`。见 `typing-our-build.txt`、`candidate-our-build.png`。
4. **候选窗 UI 仍是上游 WeaselPanel（D2D）**；自研 `ThemePack.InputPreview` 尚未接入 WeaselUI/WeaselPanel，也尚未做 themes/22 色/icons/DPI/多宿主矩阵。因此本证据只关闭“TSF 外壳+引擎+候选/提交在 VM 可跑、我们的原始构建可被加载”，**不关闭自研 UI 接缝**。

## 关键日志

- `typing-official.txt`：官方 0.18.0 TSF 加载 + 候选 + 空格提交；`after typing edit=[]`（composition 中，preedit 在候选窗）→ `after space edit=[你好]`。
- `typing-our-build.txt`：同上，并在提交前记录 `modules=C:\ThemePack\build-weaselx64.dll (1118208)`，证明加载的是我们的 build-01 DLL。
- `tray-after-select-weasel.png`：通过系统输入指示器菜单选中“小狼毫”（菜单项见 `input-switcher-menu.png`）。
- `probe-installed.txt`：官方安装结果（`C:\Program Files\Rime\weasel-0.18.0`，data 68 files，WeaselServer running，语言列表两位 IME 等）。
- `probe-tsf-paths.txt`、`swap-weaselx64.txt`、`point-tsf-to-our-build.txt`：TSF 实际加载的是 `C:\Windows\System32\weasel.dll`（官方）；我们在 VM 中把 64-bit TSF CLSID InprocServer32 改指向 `C:\ThemePack\build-weaselx64.dll` 后测试；**未修改主机任何注册表/输入法**。
- `candidate-official.png` / `candidate-our-build.png`：同一官方候选窗（上游 UI），仅用于基线。
- `installer-sha256.txt`：官方 installer sha256 `f2eebdc0…`。

## 测试方法与踩坑（供复跑）

- PowerShell Direct 的 `Invoke-Command` 在 session 0；GUI/输入法需用**计划任务 `/IT`** 在已登录的 console session 1 运行脚本。
- 新 Notepad（打包应用）在该会话里进程 `MainWindowHandle=0`，不适合做输入宿主；改用**同进程 WinForms Form + 多行 TextBox**（`powershell -STA`），保证真实焦点/前景与可读文本。
- 首次一键 Win+Space 未切换 IME；实际有效路径是点击任务栏输入指示器（约 `1747,1051`，1920×1080）打开系统“键盘布局”菜单，再点击“简体中文(中国大陆) 小狼毫”（约 `1600,938`）。
- 通知（OneDrive 提示）与设置窗口会抢焦点；测试前杀 OneDrive/SystemSettings、设 `HKCU\...\PushNotifications\ToastEnabled=0`，并在表单内点击以聚焦。
- 候选窗出现时文本框 `Text` 仍为空（composition 在 TSF 内）；空格提交后 `Text` 才是 `你好`。
- 官方 Weasel 安装会把 x64 TSF 安装到 `C:\Windows\System32\weasel.dll`（不是 Program Files 里的 `weaselx64.dll`）；直接替换 Program Files 的 `weaselx64.dll` 不影响 TSF 加载。切到我们的构建用 InprocServer32 指向 `C:\ThemePack\build-weaselx64.dll` 才生效。
- 官方 WeaselServer 使用它自带的 `rime.dll`（4,098,560 B），不是我们的 prebuilt 1.19.0 `rime.dll`（3,984,384 B）；测试的引擎是官方安装包自带版本。

## VM 清理

- 测试后已 `Restore-VMCheckpoint -Name clean` 并 probe 核对（见 `vm-after-restore-probe.txt`；Dotnet 未安装、C: 空闲 ≈102 GB、IP 172.31.174.196、仅 clean）。
- VM 上官方 Weasel 安装/注册表/计划任务/测试脚本/通知设置均随 clean 恢复移除；主机真实输入法/壁纸/注册表未动；`小狼毫皮肤/` 未动。

## 边界

- 只用官方 Weasel 0.18.0 数据与 WeaselServer；未测试我们的 `WeaselServer.exe`/`WeaselDeployer.exe` 与官方数据的组合（下一步）。
- 只在 1920×1080 / 100% DPI、一个 WinForms 宿主验证；未做 Notepad/浏览器/UWP/管理员宿主、150/200% DPI、焦点/owned 检查、点击选择（本次用空格提交）、长候选、软键盘、无障碍、卸载/恢复后系统输入检查。
- 输入法仍是上游 UI；自研候选 UI 接缝、自定义主题样式、`WeaselThemePreview` 与共享 renderer 未接线；D17/S1 go 未结论。

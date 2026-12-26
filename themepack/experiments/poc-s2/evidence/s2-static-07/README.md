# S2 static-07 · 静态壁纸兜底：registry baseline + SystemParametersInfo 设置/恢复

> 2026-12-27 · VM `THEMEPACKLAB` / 26300.9457 / 1920×1080 / 100% DPI / clean 起点；默认壁纸为 **Desktop Spotlight** 的 `...\DesktopSpotlight\Assets\Images\image_1.jpg`。**静态兜底 PoC；不是 IDesktopWallpaper 成功，不是 S2 go。**

## 结果

- 控制器 `../../controller-static.ps1`：杀 OneDrive/SystemSettings → 截 `01-baseline.png` → host `--static-set C:\ThemePack\s2\test-pattern.png --state-dir <out>` → 截 `02-static-set.png` → host `--static-restore --state-dir <out>` → 截 `03-restored.png`。
- `controller-static-log.txt`：
  - before registry = `C:\Windows\SystemApps\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\DesktopSpotlight\Assets\Images\image_1.jpg`
  - `static-set exit=0`；after-set registry = **`C:\ThemePack\s2\test-pattern.png`**
  - `static-restore exit=0`；after-restore registry = **原始 Spotlight 路径**
- `static-baseline.json`（首次 baseline 不覆盖）：`{"wallpaper":"C:\\Windows\\SystemApps\\...\\image_1.jpg","capturedAt":"..."}`。
- 截图：`01-baseline.png`（4.72 MB，默认 Spotlight 壁纸）；`02-static-set.png`（0.50 MB，**test-pattern 静帧在桌面图标之下可见**，00:00:00.000、回收站/Edge 图标正常）；`03-restored.png`（4.93 MB，恢复 Spotlight 壁纸/图标）。
- 像素差分（crop 300,100–1800,950）：baseline vs set meanDiff **116.717**；baseline vs restored meanDiff **3.845**（Spotlight 图文/时钟变化；视觉恢复）。
- `host-log.txt` 空（静态模式不启动 mpv）；`static-log.txt` 记录 baseline/请求/after；`state.txt` 最后 phase=static-restored。
- VM 后已 `Restore-VMCheckpoint clean` 并 probe（`vm-after-restore-probe.txt`、`restore-clean-log.txt`）。

## IDesktopWallpaper 尝试与结论（重要限制）

1. 初版 CLSID 写错（`...8A1C9A0C9C7B`）→ CLSID 未注册；修正为 **`{C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD}`**（IID `B92B56A9-8B55-4E14-9A89-0199BBB6F93B`）。
2. 修正后 COM 可创建，但在这台 **Desktop Spotlight** 壁纸下：
   - `GetWallpaper(null)` 返回 **空串**（baseline 只能从 registry `HKCU\Control Panel\Desktop\WallPaper` 读）；
   - `SetWallpaper(null, path)` 返回 **S_OK**，`registry` 也一度读到我们的路径，但屏幕 **变黑**（截图 ~46 KB；static-02..06 失败尝试已删除，结论记录于此）；`restore` 也黑；
   - 仅调用 `GetWallpaper`（不做 Set）+ SPI 时屏幕也黑（static-06）→ 很可能 COM 调用本身/与 Spotlight 组合导致异常，不能当可靠静态路径。
3. 最终静态路径：**registry 读 baseline + `SystemParametersInfo(SPI_SETDESKWALLPAPER, ..., SPIF_UPDATEINIFILE|SPIF_SENDCHANGE)`**（`static-07` 视觉/注册表均成功）。这是公开 Win32 API 兜底，不是设计期望的 `IDesktopWallpaper`；**IDesktopWallpaper 在本 VM/Spotlight 下未成立**，需后续（换非 Spotlight 基线/调用顺序/CoCreateInstance/桌面会话）再验证或由 ADR 接受 SPI 作为静态兜底。

## 最终 host 构建

- 含静态模式与 SPI 路径的最终 exe：`artifacts/s2-host/ThemePack.S2Host.exe`（73,557,755 B，sha256 `46cac0e48c55501d0603ddd0131d1fd73de700de4388846056326a38a87b7e5a`）；静态代码 `../../host/ThemePack.S2Host/StaticWallpaper.cs`；`--static-set <png>` / `--static-restore`；baseline 首次写下，不覆盖。
- 静态路径只写 `IDE...` 之外：不调用 `SetWallpaperByIndex` 等；只对全桌面（monitor null via SPI）；`baseline` 只存路径、不拷贝原图；未测多屏、幻灯片、HDR/JXR、Spotlight 动态切换、Explorer 重启后恢复。

## 限制 / 不是 S2 go

- 只有 1 个静态 PNG 的 set/restore；默认 Desktop Spotlight 下 `IDesktopWallpaper` 失败；SPI 替换写入；未验证与真实 theme pack/`wallpaper.image` 编译产物、Supervisor apply/rollback、baseline.json 集成。
- 未做 Explorer 重启、锁屏、全屏、多屏/DPI、长跑、清理；未测 `--wid=0` 与静态切换互相切换。
- 不是 S2 go；G1 未评审。

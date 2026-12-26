# ADR-002 · S2 静态壁纸兜底：SPI + registry（IDesktopWallpaper 在 Spotlight 下失败）

> 状态：**Proposed（待 G1/用户批准；未静默替换设计）** · 2026-12-27 · 关联 S2。

## 背景

- 设计 04 要求静态 `IDesktopWallpaper` 兜底；02/05 要求 baseline 首次捕获、不覆盖、可恢复。
- 在目标 VM **26300.9457**、默认壁纸为 **Desktop Spotlight**（`...\DesktopSpotlight\Assets\Images\image_1.jpg`）下实测：
  - 初版 CLSID 写错导致未注册；修正为 `{C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD}`（IID `B92B56A9-8B55-4E14-9A89-0199BBB6F93B`）后可创建；
  - `GetWallpaper(null)` 返回**空串**；
  - `SetWallpaper(null, path)` 返回 **S_OK**，但屏幕**变黑**（截图 ~46KB）；restore 也黑；仅 Get+SPI 也黑（`s2-static-02..06` 失败尝试已删，结论保留在 `s2-static-07/README.md`）。
  - `HKCU\Control Panel\Desktop\WallPaper` 读 baseline + `SystemParametersInfo(SPI_SETDESKWALLPAPER, ..., SPIF_UPDATEINIFILE|SPIF_SENDCHANGE)` 设置/恢复**视觉与注册表均成功**：baseline→test-pattern（diff 116.717）→restore Spotlight（diff 3.845）；exit 0。

## 提议决定

1. v1（目标 build + Desktop Spotlight 基线）静态兜底采用 **SPI + registry baseline**：baseline 首次写 `static-baseline.json`（不覆盖）；set/restore 用 `SystemParametersInfo`；记录 set/restore 源。
2. **不**在 Spotlight 基线下调用 `IDesktopWallpaper.SetWallpaper`（已证黑屏风险）；保留 `IDesktopWallpaper` 代码路径以便非 Spotlight/后续调查；若未来验证成功可再切换（新 ADR）。
3. 静态 route 作为动态失败/不可用的兜底；与 dynamic 切换、Supervisor apply/recover、baseline 持久化仍待接线。

## 限制 / 风险

- SPI 不是设计原选 `IDesktopWallpaper`；是公开 Win32 API 但**非按显示器**（多屏/混合 DPI 未测）；未测 HDR/JXR、幻灯片、Spotlight 动态切换、文件移动后基线路径失效、Explorer 重启后恢复。
- baseline 只存路径、不复制原图；restore 依赖原路径仍可读。
- 只测 100% DPI / 1920×1080 / 单屏；静态 set 期间与 Spotlight 行为未深入。
- 若否决 SPI：S2 静态兜底需继续查 IDesktopWallpaper（换基线/调用顺序/CoCreateInstance/会话）或走范围门。
- **当前 S2 未 go；本 ADR 未批准前不声称设计已接受 SPI。**

## 关联

- `themepack/experiments/poc-s2/evidence/s2-static-07/README.md`（含 IDesktopWallpaper 失败记录、最终 SPI 成功与截图）；`s2-static-07/static-log.txt`、`controller-static-log.txt`、`02-static-set.png`、`03-restored.png`。

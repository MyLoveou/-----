# Lively Wallpaper（`core-separation`）源码调研

> 对象：`rocksdanister/lively`，分支 `core-separation`，commit `bbffe033a85e5b4b6f65e127bd01efef72ffa703`（2026-12-02）。
> 浅克隆（`--is-shallow-repository` = true，仅 1 个提交），无法与 `main` 做 diff。
> 方法：只读源码（read/grep/glob）；**未构建、未运行、未安装、未改系统设置**。路径相对 `research/upstream/lively/`；行号以该 commit 为准。
> 版本：`AssemblyVersion` 2.2.1.5（`src/Lively/Lively/Lively.csproj:10`）；许可 GPL-3.0（`LICENSE:1-2`）。

## 0. 结论速览

- 该分支的“分离”是**进程级**：WPF 的 `Lively.exe` 是**内核宿主**（WorkerW 挂载、播放器调度、设置、gRPC 服务端、托盘），WinUI 3 的 `Lively.UI.WinUI.exe` 是壳。
- 壳通过 gRPC named pipe 访问内核，**不引用**内核工程（`Lively.UI.WinUI.csproj:155-160`）。**不是“WPF 壳 + 核心库”**；WPF 恰好在“核心”一侧。
- 没有 `Lively.Core` 类库。`WinDesktopCore`、`Playback`、播放器封装、RPC 服务都编译进 `Lively` 这个 `WinExe`（`Lively.csproj:4-6`）。
- 且它们大量依赖 WPF 的 `Application.Current.Dispatcher` / WPF 窗口 / `MessageBox`。**不能按现状被宿主引用为库**：要么 fork 整个应用，要么抽内核并替换 WPF 依赖。
- 除 `winApi` 静态图片（在 core 进程内直接设系统壁纸）外，壁纸都跑在独立进程/窗口里（`mpv.exe`、WebView2/CefSharp/WMF/LibVLC 播放器、外部程序），内核负责把窗口 `SetParent` 到 WorkerW 并调度。
- 默认：视频/GIF/图片 = mpv，Web = WebView2（`SettingsModel.cs:164-168`）。
- 参数化只有 `LivelyInfo.json.Arguments`（进程命令行）与 `LivelyProperties.json`（控件值）。**没有 token/模板变量/主题包配置注入系统**；`Tokens.dat` 是 Gallery OAuth 令牌（`Constants.cs:28`，`JsonTokenStore.cs:25-56`）。
- 适合直接复用：`Lively.Models`（元数据/属性/IPC 模型）、`Lively.Common` 的解析与 Win32 工具、gRPC 协议与客户端、播放器进程及其 IPC 协议、WorkerW 挂载与暂停策略的实现参考。
- 必须 fork/重做：内核的 WPF 依赖、与 `IUserSettingsService` 的耦合、gRPC 控制面缺口（play/pause/seek/volume）、token 注入层。
- 许可：GPL-3.0。复制或 fork 内核并分发时需评估 GPL 义务（非法律意见）。

## 1. 分支结构、目标框架与依赖

### 1.1 各 `src` 下 csproj 的角色

| 工程 | TFM / 输出 | 角色 |
|---|---|---|
| `src/Lively/Lively/Lively.csproj` | net9.0-windows10.0.18362.0，`WinExe`，`UseWPF=true`（:4-6）；GrpcDotNetNamedPipes 3.1.0、Magick.NET-Q8-AnyCPU 14.9.1、NLog 6.0.6、RawInput.Sharp 0.1.3、WinEventHook 0.3.6（:58-63） | **内核宿主**：`WinDesktopCore`、`IDesktopCore`、全部 `IWallpaper` 封装、`Playback`、`DisplayManager`、设置、screensaver、gRPC 服务端、WinForms 托盘；另有 Splash/Preview/诊断等少量 WPF 窗口 |
| `src/Lively/Lively.UI.WinUI/Lively.UI.WinUI.csproj` | net9.0-windows10.0.22621.0，`WinExe`，`UseWinUI=true`（:4,11）；WindowsAppSDK 1.7.250606001、WinUIEx 2.6.0（:140-144）；unpackaged 自包含（:19-20） | **WinUI 3 壳**：主页/库/设置/Gallery/属性面板。只引用 `Common.Services/Common/Grpc.Client/ML/Models/Gallery.Client`（:155-160），**不引用 `Lively` 内核** |
| `src/Lively/Lively.UI.Shared/` | 共享项目（`.projitems`）；当前仅被 WinUI 导入（`Lively.UI.WinUI.csproj:388`） | 壳的 ViewModels/工厂；WPF 内核未引用，也不参与内核编译 |
| `src/Lively/Lively.Models/` | netstandard2.0 | 领域/配置/元数据/IPC 模型：`LivelyInfoModel`、`SettingsModel`、`LibraryModel`、`IpcMessage`、`LivelyControls`；CommunityToolkit.Mvvm 8.4.0（csproj:4-11） |
| `src/Lively/Lively.Common/` | netstandard2.0 | 工具与基础设施：`CommandlineArgs`、`FileTypes`、`WindowUtil`/`NativeMethods`、`LivelyPropertyUtil`、Zip、更新/Gallery 下载；Newtonsoft 13.0.4、SharpZipLib 1.4.2、Octokit 14.0.0、UACHelper 等（csproj:4-20） |
| `src/Lively/Lively.Common.Services/` | net9.0; net472，Library | 内核与 net472 播放器共用：NAudio 2.2.1、NPSMLib 0.9.14、MathNet.Numerics 5.0.0（硬件监控、音频可视化、NowPlaying、下载、更新） |
| `src/Lively/Lively.Grpc.Common/` | netstandard2.0 | 5 个 proto 契约：`wallpaper/display/settings/commands/update.proto`；Grpc.Core 2.46.6 等（csproj:16-26） |
| `src/Lively/Lively.Grpc.Client/` | netstandard2.0 | gRPC named pipe 客户端封装，GrpcDotNetNamedPipes 3.1.0（csproj:4-9） |
| `src/Lively/Lively.Gallery.Client/` | net8.0，Library | 在线 Gallery 客户端（Watson 5.1.3） |
| `src/Lively/Lively.ML/` | net8.0 | MiDaS 深度估计；ONNX Runtime 1.23.2 + Magick.NET（csproj:10-11） |
| `src/Lively/Lively.Player.Wmf/` | net472，WPF `WinExe` | WMF 播放器宿主：WPF `MediaElement`（`MainWindow.xaml.cs:34-43`）；只引用 Common/Models |
| `src/Lively/Lively.Player.Vlc/` | net472，WinForms `WinExe` | LibVLCSharp.WinForms 3.9.4 + VideoLAN.LibVLC.Windows 3.0.21（csproj:101-109） |
| `src/Lively/Lively.Player.WebView2/` | net472，WinForms `WinExe` | WebView2 播放器宿主，Microsoft.Web.WebView2 1.0.3595.46（csproj:129-131） |
| `src/Lively/Lively.Player.CefSharp/` | net472，WinForms `WinExe` | CefSharp.WinForms 141.0.110（csproj:146-148） |
| `src/Lively/Lively.Utility.Commandline/` | net8.0，Exe | 独立 CLI：复用同一套 verbs，然后通过 gRPC `AutomationCommand` 转发给 core（`Program.cs:15-35`） |
| `src/Lively/Lively.Utility.Screensaver/`、`Lively.Utility.Watchdog/` | net472，`WinExe` | 轻量 `.scr` 启动器 / 守护进程；core 退出时 watchdog 杀掉外部壁纸程序与 WinUI 壳（`Watchdog/Program.cs:47-57`） |
| `src/Lively/Lively.Utility.ConsoleDemo/` | net8.0，Exe | gRPC 客户端调用示例 |

- 播放器二进制与运行时**不在仓库**：`mpv.exe`、`vlc.exe`、`Lively.Player.*.exe` 等约定位于安装目录 `plugins/`（`Lively.Common/Constants.cs:47-58`），由发布包/安装器提供。
- 安装器额外装 .NET Desktop Runtime 9.0.11 与 VC redist（`src/installer/Script_x64.iss:95-113`）。播放器是 net472，依赖系统自带的 .NET Framework 4.7.2。
- `RunnerService` 硬编码 `plugins/UI/Lively.UI.WinUI.exe`（unpackaged）或打包目录旁的同名 exe（`RunnerService.cs:35-44`），并负责拉起/关闭 UI 进程（:148-210）。这是“exe 布局”层面的耦合。

### 1.2 能否被宿主引用为库？

- **现状不可行**：内核类型在 WPF `WinExe` 中。`WinDesktopCore.cs:29` 引入 `System.Windows`，`:1115` 用 `MessageBox.Show`。
- 它构造时接收 WPF 窗口 `RawInputMsgWindow`、`WndProcMsgWindow`（`WinDesktopCore.cs:75-85`；`Views/WindowMsg/*.xaml.cs`）；`Playback` 用 WPF `DispatcherTimer`（`Playback.cs:13,37`）。
- `DisplayManager` 注入 `WndProcMsgWindow` 收 `DISPLAYCHANGE`（`DisplayManager.cs:52-68`）；RPC 服务用 `Application.Current.Dispatcher`（`WinDesktopCoreServer.cs:26-27,248`，`CommandsServer.cs:10-11,59`）；全局单例 `App.Services`（`App.xaml.cs:51-58`）。`ProjectReference` 一个 exe 还会拖入 WPF 应用生命周期。
- 三条现实路线：
  1. **fork 整个应用当 sidecar**：保留 `Lively.exe` 进程，统一引擎通过现有 gRPC（必要时加 RPC）控制；改动最小，但要接受它的单例/进程模型与 GPL。
  2. **抽 `Lively.Core` 类库**：把 `Core/`、`Factories/`、部分 `Services/` 移入 net9.0-windows 库，替换 WPF 依赖（详见 §5）。
  3. **只复用外围**：不搬内核，自己写 WorkerW 挂载/暂停调度，复用 `Lively.Models`+`Lively.Common` 的模型/工具，直接拉起现有播放器 exe 并实现其 stdin/stdout IPC 握手。
- 另：`Lively.exe` 启动时用全局 mutex `LIVELY:DESKTOPWALLPAPERSYSTEM` 保证单例，命名管道 `Grpc_` + 该名 + 用户名（`Constants.cs:73-75`，`App.xaml.cs:61-84`）；与宿主同机共存/多实例需要改。

## 2. 内核生命周期与入口

- **启动**：`Lively.exe` 的 `App` 构造函数：抢 mutex（失败则把命令行经 gRPC 发给已运行实例后退出）→ 解析 screensaver 参数。
- → 配置 DI（`IDesktopCore=WinDesktopCore` 等，`App.xaml.cs:220-271`）→ 启动 gRPC server 并绑定 Desktop/Settings/Display/Commands/Update（:273-284）。
- → `AppInitializer.Run()`（建目录、解压 bundle、迁移，:115-120）→ 显示隐藏消息窗口 → `IPlayback.Start()` → `ISystray` → `RestoreWallpaper()`（:176-179）。
- 首次运行才 `ShowUI()`（:181-183）；UI 是独立进程，不随壁纸恢复而必需。
- **核心抽象**：`IDesktopCore`（`Core/IDesktopCore.cs:10-45`）：`DesktopWorkerW`、`Wallpapers`、`SetWallpaperAsync`、`CloseWallpaper*(LibraryModel|DisplayMonitor|WallpaperType)`、`CloseAllWallpapers`、`ResetWallpaperAsync`、`RestartWallpaper(display)`、`RestoreWallpaper`、`SendMessageWallpaper`、`Start/StopScreensaverIdleTimer`、事件 `WallpaperChanged/WallpaperError/WallpaperReset`。
- `IWallpaper`（`Core/IWallpaper.cs:10-108`）：`ShowAsync/Pause/Play/Close/Terminate/SetVolume/SetMute/SetPlaybackPos/ScreenCapture/SendMessage`、`Handle/InputHandle/Pid/Screen/Model/Category/LivelyPropertyCopyPath`、`Exited/Loaded`。
- **设置/切换**：`WinDesktopCore.SetWallpaperAsync(LibraryModel, DisplayMonitor)`（`WinDesktopCore.cs:285-428`），`SemaphoreSlim` 串行化。按全局 `Settings.WallpaperArrangement`：
  - `per`：先 `CloseWallpaper(display)`，再 `CreateWallpaper` → `ShowAsync` → `TrySetWallpaperPerScreen`，加入 `wallpapers`。
  - `duplicate`：`CloseAllWallpapers` 后为每台显示器各建实例，非主屏 `SetMute(true)`，位置同步到 0（:358-391）。
  - `span`：`CloseAllWallpapers` 后只建一个实例，铺满虚拟桌面并设主屏为 `Screen`（:337-356，:765-787）。
  - gRPC 入口 `DesktopService.SetWallpaper(lively_info_path, monitor_id)`（`WinDesktopCoreServer.cs:73-87`）：`monitor_id` 用 `DisplayMonitor.DeviceId` 匹配，未命中回退主屏。CLI `setwp --file` 支持目录、媒体文件、`random`、`reload`（`CommandHandler.cs:146-287`）。
- **按显示器**：身份是 `DisplayMonitor.DeviceId`（`DeviceId` 相等即同一屏，`DisplayMonitor.cs:90-93`）；`DisplayManager` 用 `EnumDisplayMonitors`+`EnumDisplayDevices` 取 `DeviceId/DeviceName/DisplayName/HMonitor/Bounds/WorkingArea`（`DisplayManager.cs:159-190,234-257`）；单屏回退时 `DeviceId=""`（:148-151）。
- `WM_DISPLAYCHANGE` 刷新（:62-69），`DisplaySettingsChanged_Hwnd` 重排/更新矩形/恢复断连屏（`WinDesktopCore.cs:676-852`），孤儿屏配置暂存 `wallpapersDisconnected`。
- **挂载到桌面**：`SetupDesktopLayer()`（`WinDesktopCore.cs:147-247`）向 `Progman` 发未公开消息 `0x052C(0xD,0x1)`，枚举找到 `SHELLDLL_DefView` 的下一个兄弟 `WorkerW`。
- 若 Progman 带 `WS_EX_NOREDIRECTIONBITMAP`（新式 raised desktop）则改在 Progman 下找 WorkerW。
- `TryAttachToDesktop`（:1037-1076）：Win7→`SetParent(progman)`；Win11 raised desktop 且 `!IsWorkerWParent`→加 `WS_CHILD`+分层、`SetParent(progman)`、`SetWindowPos` 到 DefView 之下；否则 `SetParent(workerW)`。
- 挂载前后用 `SetWindowPos`/`MapWindowPoints` 把窗口摆到目标屏坐标（:517-576）。`RefreshDesktop()` 调 `SPI_SETDESKWALLPAPER`（raised desktop 下跳过）（:1028-1035）。
- **暂停/恢复/停止**：
  - `Playback` 服务（`Core/Suspend/Playback.cs`）是策略层；`WallpaperPlaybackPolicy` 为 `automatic/alwaysPaused`（:23-32），CLI `app --play true/false` 可切换（`CommandHandler.cs:107-110`）。
  - 它用 `DispatcherTimer`（默认 `ProcessTimerInterval=500ms`，`SettingsModel.cs:173`）轮询，经 `WallpaperControlChanged` 事件让 `WinDesktopCore` 对 `wallpapers` 调 `Pause()/Play()/SetVolume()`（`WinDesktopCore.cs:1272-1300`）。
  - 停止：`CloseWallpaper(display|LibraryModel|WallpaperType)` 对实例 `Close()+Dispose()`，按实例 `Pid` 从 watchdog 移除；`CloseAllWallpapers` 清空并 `watchdog.Clear()`（:916-1005）。
  - `ResetWallpaperAsync` 重建桌面层并恢复（:581-610）。`RestartWallpaper(display)` 关闭后重设（:626-638）。
  - Screensaver：`ScreensaverService.StartAsync/StopAsync`（`ScreensaverService.cs:64-156`）另开 `WallpaperPreview` 窗口；运行中时 `Playback` 在 process 模式下暂停普通壁纸（`Playback.cs:400-406`）。
  - 屏保空闲计时器 `StartScreensaverIdleTimer/StopScreensaverIdleTimer` 由 `WinDesktopCore` 定时器借用 `SystemIdleUtil` 触发（`WinDesktopCore.cs:1302-1350`）。
- **持久化**：`%LOCALAPPDATA%\Lively Wallpaper\` 下 `Settings.json`、`WallpaperLayout.json`、`AppRules.json`、`ScreenSaverLayout.json`（`Constants.cs:12-22`；`UserSettingsService.cs:20-22,67-85`）。
- `WallpaperLayout` 是 `{Display, LivelyInfoPath}` 列表（`WallpaperLayoutModel.cs:8-29`），每次 `WallpaperChanged` 由 `SaveWallpaperLayout` 覆写（`WinDesktopCore.cs:640-674`），启动时按 `LivelyInfo.json` 重建（:891-914）。
- 壁纸参数副本在 `SaveData/wpdata/<壁纸文件夹名>/<display.Index|span|duplicate>/LivelyProperties.json`（`LivelyPropertyFactory.cs:24-40`）。gRPC 设置面是扁平 `SettingsDataModel`（74 字段，`settings.proto:14-88`）。
- **Windows/Explorer 耦合点**：`WindowEventHook` 监听 WorkerW 销毁（`WinDesktopCore.cs:121-135,249-280`）；`WM_TASKBARCREATED` 检测 Explorer 重启 PID 变化 → `ResetWallpaperAsync`，短时间内反复崩溃则弹提示并重置（:1100-1125）。
- `WM_ENDSESSION/QUERYENDSESSION`（`App.xaml.cs:134-156`）；`SystemEvents.SessionSwitch` 解锁后可选重启（`WinDesktopCore.cs:1127-1155`）；`DISPLAYCHANGE` 重排（:676-697）。
- `RawInput` 把鼠标/键盘转发给壁纸的 `InputHandle`（:1157-1270）。`IsDesktop()` 判断前台窗口是否原始 WorkerW/Progman（:1352-1356）。

## 3. 壁纸类型加载架构与渲染/播放代价

`WallpaperPluginFactory.CreateWallpaper`（`Factories/WallpaperPluginFactory.cs:40-206`）按 `LivelyInfo.Type` + 用户设置选择实现：

| 类型 | 默认/可选播放器 | 进程/窗口 | 暂停控制 |
|---|---|---|---|
| `video` | **mpv**；WMF、LibVLC、VLC（libmpv/libvlc 内置已弃用抛异常） | `plugins/mpv/mpv.exe`；`Lively.PlayerWmf.exe`（WPF `MediaElement`）；`Lively.Player.Vlc.exe`（WinForms+LibVLCSharp）；`plugins/vlc/vlc.exe` | mpv：命名管道 JSON IPC `set_property pause`；WMF/LibVLC：stdin JSON `cmd_suspend/resume`；外部 vlc.exe：`Pause/Play` 为空实现（`VideoVlcPlayer.cs:123-131`） |
| `gif` | **mpv**，或 LibVLC（`win10Img` 不可用） | 同上 | 同上 |
| `picture` | **mpv**、`winApi`（`IDesktopWallpaper` 直接设系统壁纸）、WMF | `winApi` 在 core 进程内，无 hwnd；pause 为空（`PictureWinAPI.cs:97-105,132-139`） | mpv/WMF 同上 |
| `web`/`url`/`webaudio` | **WebView2**，或 CefSharp | `Lively.Player.WebView2.exe` / `Lively.Player.CefSharp.exe`（各带 Chromium 子进程） | stdin JSON `cmd_suspend/resume`；WebView2 还会挂起 D3D 渲染子进程 |
| `videostream` | 默认走 Web 播放器（`IsVideoPlayerForStreams=false`）；开启后走 mpv | 同上 | 同上 |
| `app`/`unity`/`godot`/`bizhawk`/`unityaudio` | `ExtPrograms` 直接启动壁纸 exe（参数=`LivelyInfo.Arguments`） | 任意第三方进程，找其窗口（默认 20s 超时） | `Pause/Play` 空实现（`ExtPrograms.cs:96-140`） |

- **每个壁纸实例 = 至少一个独立进程 + 一个重父化窗口**（`winApi` 图片除外）；`per`/`duplicate` 下 N 台屏 = N 份实例/进程；`span` 只有 1 个实例。多实例无共享内存；WebView2/CefSharp 每个宿主还派生 Chromium 渲染/GPU 进程，`Pause` 不释放内存。
- **mpv**：启动参数含 `--loop-file --keep-open --force-window=yes --geometry=-9999:0 --window-minimized=yes --no-osc --input-default-bindings=no --input-ipc-server=<随机管道> --hwdec=auto-safe`（关闭时 `--hwdec=no`）。
- `--config-dir` 优先 `plugins/mpv/portable_config`、否则 `%LOCALAPPDATA%\...\Mpv\portable_config`，避免用户全局 mpv 配置（`VideoMpvPlayer.cs:84-144,540-548`）。控制走命名管道 JSON，`--scale=nearest` 用于 GIF（:121）；GIF 截图用 ImageMagick 取首帧（:254-270）。
- **WebView2**：每个实例一个宿主 exe；`--wallpaper-url --wallpaper-property --wallpaper-user-data --wallpaper-geometry --wallpaper-display --wallpaper-color-scheme` 等（`WebWebView2.cs:55-108`）。
- `CoreWebView2EnvironmentOptions` 用 `--autoplay-policy=no-user-gesture-required --disable-features=HardwareMediaKeyHandling`（`Lively.Player.WebView2/Form1.cs:139-149`）。本地项目用 `SetVirtualHostNameToFolderMapping`+`https://<stable>.localhost/<file>`（`Extensions/WebView2/CoreWebView2Extensions.cs:16-33`）。
- 多屏 DPI 下通过反射改 `_coreWebView2Controller.RasterizationScale`（`Form1.cs:154-181`）；设置 `--wallpaper-scale` 由 `WallpaperPluginFactory.GetWebView2Scale` 给（:214-221）。
- user data 目录：开磁盘缓存时按 arrangement/显示器分目录，否则临时目录；同目录会共享渲染进程（`WallpaperPluginFactory.cs:208-212`；`WinDesktopCore.cs:313-316` 注释说明共享渲染进程可能导致启动即暂停，所以 per 模式先关旧的）。
- 加载完成后再等 1s 才允许暂停/控制（`WebWebView2.cs:300-312`）。
- **WebView2 的暂停手法**（非官方）：`HandleSuspend` 用 `DebugActiveProcess` 挂起 D3D 渲染子进程（该 PID 通过 `GetWindowThreadProcessId(Intermediate D3D Window)` 获得），再 `document.querySelectorAll('video,audio').pause()`（`Lively.Player.WebView2/Form1.cs:582-615`；`CoreWebView2Extensions.cs:55-83,146-154`）。
- 对应 `ProcessFailedKind.Unresponsive` 在暂停时被忽略（`Form1.cs:268-276`）。属 hack，升级 WebView2 有回归风险。
- **CefSharp**：`CefSettings.CommandLineArgsDisabled=true`、`RootCachePath` 每次随机临时子目录（支持多实例）、无 `CachePath` 时禁用 GPU shader 磁盘缓存、`mute-audio`、autoplay、禁用 SMTC；本地项目用自定义 `localfolder://` scheme（`Lively.Player.CefSharp/Form1.cs:290-321,343-372,412-425`）。暂停同样 `DebugActiveProcess` 渲染子进程 + 可选 JS 事件（不调用 `TryPauseMedia`）。
- **WMF**：WPF `MediaElement` 独立进程，依赖系统 Media Foundation 编解码器（`Lively.Player.Wmf/MainWindow.xaml.cs:34-43`）；pause/play/volume/close 经 stdin JSON（:120-189）。
- **暂停策略（`Playback.cs`）**：每 `ProcessTimerInterval` tick；先看系统状态（screensaver process 模式、`alwaysPaused`、锁屏、远程桌面、电池、省电模式，:400-423），再按 `ProcessMonitorAlgorithm`：
  - `foreground`：仅看前台窗口 + 全屏/焦点规则（:155-222）；
  - `all`：枚举可见顶层窗口，若覆盖该显示器工作区（`IsDisplayCoveredByAnyWindow`）则暂停（:134-135,:224-335）；
  - `grid`（默认）：按 50px 网格、5% 覆盖率阈值判断覆盖（`SettingsModel.cs:169-170`；`Playback.cs:137-142`）；
  - `gamemode`：`SHQueryUserNotificationState == QUNS_RUNNING_D3D_FULL_SCREEN`（:337-356）。
  - 另有 `AppRules` 按进程名 pause、`DisplayPauseSettings`（perdisplay/alldisplay）、`AudioOnlyOnDesktop`、按显示器音量（:296-334,:425-451）。默认 `AppFullscreenPause=pause`、`AppFocusPause=ignore`（`SettingsModel.cs:161-162`）。
- **代价/未验证**：仓库内没有基准数据。README 宣称全屏游戏时暂停可达 “~0% cpu, gpu usage”，只是产品声明，本次未测。实际 CPU/GPU/内存、首帧时间、WebView2 挂起副作用均需在目标机基准；`Playback` 每 500ms 枚举窗口的开销也可忽略但未测。所有播放器都未验证在本机是否可用（依赖外部插件与运行时）。

## 4. 配置 / Schema / CLI / 属性系统 / Token 注入

- **配置文件**：`Settings.json`（`SettingsModel` 约 90 个属性，含播放器选择、排列、暂停规则、缩放、音量、主题等）、`AppRules.json`、`WallpaperLayout.json`、`ScreenSaverLayout.json`（`Constants.cs:19-22`）。
- 外部通过 gRPC `SettingsService.GetSettings/SetSettings` 读写扁平 DTO（`settings.proto:5-88`），由 `UserSettingsServer` 映射回 `SettingsModel` 并保存（`UserSettingsService.Save<SettingsModel>`）。
- **壁纸元数据 `LivelyInfo.json`**（`LivelyInfoModel.cs:11-25`）：`AppVersion/Title/Thumbnail/Preview/Desc/Author/License/Contact/Type/FileName/Arguments/IsAbsolutePath/Id/Tags/Version`。
- `Type` 见 `wallpaper.proto` 的 `WallpaperCategory` 枚举（app/web/webaudio/url/bizhawk/unity/godot/video/gif/unityaudio/videostream/picture）。`FileName` 相对或绝对路径；`Preview`/`Thumbnail` 为相对路径时相对壁纸目录。
- **自定义启动参数**：`LivelyInfo.Arguments`。**app 类**原样传给壁纸 exe（`ExtPrograms.cs:62-72`）；**Web 类**按空格切分、把以 `--` 开头的 token 自动加前缀 `--wallpaper-` 后追加到播放器命令行（`WebWebView2.cs:84-85,423-441`；`WebCefSharpProcess.cs:78-79,401-421`）。
- Web 播放器暴露的 opt-in 开关有 `--wallpaper-system-information`、`--wallpaper-system-nowplaying`、`--wallpaper-pause-event`、`--wallpaper-audio` 等（`Lively.Player.WebView2/StartArgs.cs:65-84`）。
- 内核默认**只**对 `webaudio` 传 `--wallpaper-audio true`，其余需作者在 `Arguments` 写 `--system-information true --system-nowplaying true --pause-event true`。按上述前缀规则，作者应写不带 `wallpaper-` 的形式（写完整 `--wallpaper-*` 会被二次加前缀）。
- GUI 的元数据编辑只改 Title/Desc/Author/Contact（`AddWallpaperDataViewModel.cs:21-84`），`Arguments` 需手改 JSON 或导入 app 壁纸时在对话框输入（`LibraryViewModel.cs:606-608`）。
- **属性系统 `LivelyProperties.json`**：顶层 map，值对象 `{type, value, text, ...}`。控件类型由 `LivelyControlModelConverter` 支持 9 种：`slider/textbox/dropdown/folderDropdown/scalerDropdown/button/color/checkbox/label`（`Lively.Common/JsonConverters/LivelyControlModelConverter.cs:26-37`）；`slider` 有 `min/max/step/tick`（`SliderModel.cs`）。
- UI 用 `LivelyPropertyUtil.GetControls` 反序列化、`LocalizeControls` 套 `LivelyProperties.loc.json`（`Languages→locale→{text,value,help,items}`，`LivelyPropertyUtil.cs:67-131`），`CustomiseWallpaperViewModel` 负责面板。
- **属性值如何进入运行中的壁纸**：
  - 启动前：`LivelyPropertyFactory.CreateLivelyPropertyFolder` 把原 `LivelyProperties.json` 复制到每实例目录（已存在则复用），路径作为 `--wallpaper-property` 传给播放器（`LivelyPropertyFactory.cs:11-45`；`WebWebView2.cs:77`；`VideoMpvPlayer.cs:82`；`VideoLibVlcPlayer.cs:67`）。
  - 页面加载完：Web 播放器 `RestoreLivelyProperties` 调 `LivelyPropertyUtil.LoadProperty`，逐项执行 JS `livelyPropertyListener(name, value)`（`Lively.Player.WebView2/Form1.cs:617-630`；`CoreWebView2Extensions.cs:36-51`）；`LoadProperty` 会跳过 button/label，folderDropdown 解析为相对路径（`LivelyPropertyUtil.cs:17-43,133-139`）。
  - 运行中：`IpcMessage`（`lp_slider/lp_chekbox/lp_dropdown/lp_cpicker/lp_button/lp_fdropdown/lp_dropdown_scaler` 等）经标准输入发给播放器，再 `ExecuteScriptAsync("livelyPropertyListener", ...)`（`WebWebView2.cs:537-568`，`WebCefSharpProcess` 同）。
  - **没有 `FileSystemWatcher`**：手改文件不会热生效；要更新须走 IPC（或 CLI `setprop` 写文件后发消息）。
  - **mpv 的支持面小**：只把 `slider`→`set_property <name> <value>`、`checkbox`→`set_property`、`scalerDropdown`→缩放属性映射到 mpv；`dropdown/textbox/color/folderDropdown` 是 `//todo`（`VideoMpvPlayer.cs:399-464`）。内置视频默认属性用的是真实 mpv 属性名 `saturation/hue/brightness/contrast/gamma/speed/scaler/mute`（`Lively/Assets/Plugins/Mpv/LivelyProperties.json`）。
  - 其他播放器：LibVLC 只处理 `slider/checkbox/scalerDropdown/button`（`Lively.Player.Vlc/Form1.cs:326-355`）；WMF 只处理暂停/恢复/音量/关闭，无属性消息（`MainWindow.xaml.cs:142-157`）；外部 vlc.exe 与 `ExtPrograms` 不支持属性消息。
- **Schema**：`schemas/livelyPropertiesSchema.json` 是 JSON Schema draft-07，枚举只列了 8 种控件（**没有 `scalerDropdown`**），`slider` 的 required 是 `["text","max","min","step"]`（:62）而内置 mpv 属性用的是 `tick` 且多数无 `step`；`SliderModel.Step` 默认 1。
- **该 schema 在代码/工程里没有任何引用**（全仓 grep `livelyPropertiesSchema` 无命中），导入/启动也不做校验 → 不能当权威校验器，创作者工具需自己补 `scalerDropdown`、容忍 `tick`/缺 `step`。
- **CLI**：verbs `app`（`--showApp/--showIcons/--volume/--play/--startup/--shutdown/--restart/--layout`）、`setwp`（`--file/--monitor`）、`closewp`（`--monitor`）、`seekwp`（`--value/--monitor`）、`setprop`（`--property key=value/--monitor`）、`screensaver`、`screenshot`（`Lively.Common/CommandlineArgs.cs:12-156`；分派见 `CommandHandler.cs:62-76`）。
- 第二次启动的参数经 gRPC `CommandsService.AutomationCommand` 转发（`App.xaml.cs:67-84`；`CommandsServer.cs:102-106`；`Lively.Utility.Commandline/Program.cs:15-35`）。`setprop` 只对**正在运行**的壁纸生效，写副本并发送 `Lively*` 消息（`CommandHandler.cs:363-486`）。CLI 注释明确“不保存用户设置，只做临时修改”（:27-28）。
- **gRPC 控制面**（`wallpaper.proto`）：`SetWallpaper/GetWallpapers/PreviewWallpaper/CloseAll/CloseWallpaperMonitor/CloseWallpaperLibrary/CloseWallpaperCategory/SubscribeWallpaperChanged/SubscribeWallpaperError/SendMessageWallpaper/GetCoreStats/TakeScreenshot/EditWallpaper/CreateWallpaper`。
- **没有 Play/Pause/Seek/Volume 的专用 RPC**；但 `SendMessageWallpaper(msg)` 可反序列化任意 `IpcMessage` 并转发给指定壁纸（`WinDesktopCoreServer.cs:379-398`；`IpcMessageConverter.cs:20-40` 支持 `cmd_suspend/cmd_resume/cmd_volume/lp_*/...`），这是目前外部做逐壁纸控制的唯一入口；全局播放策略/seek 仍只能走 CLI。
- **Token/配置注入**：**不存在**。没有环境变量替换、占位符、模板渲染或主题包 manifest；`LivelyInfoModel` 也没有任意自定义字段（`Tags` 只是字符串列表）。
- 可实现注入的位置只有三处：启动前写每实例 `LivelyProperties.json`（首次不存在才会从原文件复制）+ `LivelyInfo.json.Arguments`；启动后写副本再发 `lp_*` IPC；或 `folderDropdown` 相对路径约定。
- 要给“统一主题引擎”注入 tokens，必须自建一层：生成每实例属性文件 / 动态改写 `Arguments`，并处理已经存在的 `wpdata` 副本与运行中壁纸的更新。

## 5. 接入统一主题引擎：复用、改造与剥离

**可直接复用（风险低）**

- `Lively.Models`：`LivelyInfoModel`、`LibraryModel`、`LivelyControls`（含 `scalerDropdown`）、`IpcMessage` 类型与 `IpcMessageConverter`；`Lively.Common` 的 `LivelyPropertyUtil`、`LivelyInfoUtil`、`FileTypes`、`WindowUtil`/`NativeMethods`、`ZipExtract/ZipCreate`、`DpiUtil`。
- `Lively.Grpc.Common` + `Lively.Grpc.Client`：若选 sidecar 方案，控制协议现成（但见缺口）。
- **播放器进程**：它们在 `Lively.Player.*` 中已与 WPF 壳解耦（只引用 Common/Models/Common.Services），可保留为外部 exe，复用其命令行与 stdin/stdout JSON 握手（`msg_hwnd`→`msg_wploaded`，`cmd_suspend/resume/volume/close`，`lp_*`）与 mpv 管道协议（`WebWebView2.cs:55-108,177-200,223-316`；`VideoMpvPlayer.cs:310-355`）。`IWallpaper` 的封装可作为实现参考（或抽出来做适配器）。
- **WorkerW 挂载/窗口重排/显示器变化/暂停策略**的算法可作为蓝图直接抄逻辑（`WinDesktopCore.cs:147-247,517-576,676-852,1037-1076`；`Playback.cs`）；但需自测不同 Windows 版本。

**需要 fork 或重写（难点）**

1. **WPF 依赖拆解**：`WinDesktopCore`/`Playback`/`DisplayManager` 依赖 WPF 消息窗口与 Dispatcher（见 §1.2）。抽取成库要：把 `RawInputMsgWindow`/`WndProcMsgWindow` 换成 Win32 message-only window（或宿主提供的 HWND 消息源）；`DispatcherTimer` 换成 `System.Threading.Timer`/宿主循环；`Application.Current.Dispatcher` 调用改为可注入的同步上下文；`MessageBox`、`LibraryPreview/WallpaperPreview`、`WindowCoverageDebugOverlay`、`DiagnosticMenu` 等 UI 移出内核（或回调给宿主）。
2. **设置/单例耦合**：`WinDesktopCore` 直接读 `userSettings.Settings` 约 20+ 字段（arrangement、IsWorkerWParent、pause 规则、audio、timeouts…），构造接收 10 个依赖（`WinDesktopCore.cs:75-145`）。统一引擎要自己持有主题配置 → 建议定义 `IWallpaperHostOptions` 快照/策略并注入，而不是让内核继续读 `Settings.json`。
3. **控制面缺口**：需要新增：按显示器 pause/play/seek/volume/播放策略 RPC、设置 arrangement、属性批量注入（tokens）、实例 ID ↔ 显示器/壁纸映射、运行状态与首帧/崩溃事件。现有 `GetCoreStats`（`IsCoreInitialized`=WorkerW 非空，`WinDesktopCoreServer.cs:63-71`）和 `WallpaperChanged` 订阅不足以诊断。
4. **进程/生命周期归属**：全局 mutex + 固定管道名（`Constants.cs:73-75`）；`RunnerService` 固定拉起 WinUI 壳；`Watchdog` 在 core 退出时杀 UI 与外部壁纸；`TaskbarCreated`/锁屏会自动 reset。若把内核嵌进宿主进程（而非 sidecar），这些都要改造或删除；若 sidecar，则要协调两套生命周期（宿主被关/崩溃时壁纸清理）。
5. **Windows 桌面强耦合**：`Progman 0x052C`、直接 `SetParent` 外部窗口、`SetWindowPos`、`SPI_SETDESKWALLPAPER`、`WS_EX_NOREDIRECTIONBITMAP` 分支、`SHQueryUserNotificationState`、RawInput 转发。这些是 Lively 的核心价值也是移植难点；与“桌面主题包”若还要管任务栏/图标/壳层，需评估与现有壳层组件（如 Open-Shell）的窗口层级冲突。
6. **GPL 传染性**与第三方（mpv、VLC、CefSharp、WebView2 许可各异）——需逐个确认，非本报告范围。

**应剥离/不建议搬进统一引擎**

- `Lively.UI.*`（WinUI 壳、Gallery、分享/登录/下载）、`Lively.Gallery.Client`、自动更新/GitHub、ML 深度估计（除非要做该创作功能）、screensaver 子系统、`Systray`/`RunnerService`/`Watchdog`、Web 调试端口/DevTools。
- 如果把内核抽库，建议只保留：`Core`（去掉预览/输入窗口）、`Factories`、`DisplayManager`、`Playback`、`Core/Wallpapers` 下的 `IWallpaper` 封装（或直接复用 exe）、`UserSettings` 换成宿主配置适配器。

**整体判断**：若只是要“视频/网页/GIF 动态壁纸 + 桌面层”，且能接受 GPL 与独立进程，最快是 fork 整个应用，用 gRPC/CLI 做控制面并补 RPC；若要融合成自己的主题引擎（统一配置、token、生命周期），值得把 `Lively.Core` 抽成库、用自己的调度/配置重写 `WinDesktopCore`+`Playback`，仅复用模型、工具、播放器进程和 WorkerW 逻辑。两条路都以“自测 Windows 10/11 多屏、混合 DPI、Win11 raised desktop”为上线前提。

## 6. 创作者制作壁纸 / 内容格式相关发现

- **内容单位**：一个文件夹 = `LivelyInfo.json` + 入口文件（`FileName`）+ 可选 `Thumbnail`/`Preview`/`LivelyProperties.json`/`LivelyProperties.loc.json`/`LivelyInfo.loc.json`/`lively_theme/`。
- 打包成 `.zip`，根目录含 `LivelyInfo.json` 即被识别（`FileTypes.cs:46-61`）；导出会按“绝对路径/已安装/在线”三种情况重写为相对路径并打包（`LibraryViewModel.cs:312-415`），导入解压到 `Library/wallpapers/<随机名>`（:556-623）。Gallery 下载走同一 zip 通道（:521-554）。
- **支持的媒体/项目类型**（`FileTypes.cs:12-26`）：视频 `wmv/avi/flv/m4v/mkv/mov/mp4/mp4v/mpeg4/mpg/webm/ogm/ogv/ogx`；图片 `jpg/jpeg/png/bmp/tif/tiff/webp/jfif`；`gif`；`html`；`exe`（app/godot）；另有 `url` 与 `videostream`（YouTube/Bilibili 链接识别，`WebContentUtil.cs:11-40`）。
- Web 壁纸是“含入口 `.html` 的目录工程”；Shadertoy/YouTube URL 有专门嵌入处理（`Lively.Player.WebView2/Form1.cs:203-251`；CefSharp 也有特殊加载）。
- **自动导入**：拖入媒体文件会生成临时 `LivelyInfo.json`、用系统缩略图 API 生成 512×512 缩略图，再复制进库并转相对路径（`WallpaperLibraryFactory.cs:145-227`）；目录工程要求目录内没有已有 `LivelyInfo.json`（:115-143）。元数据里 `Preview` 优先于 `Thumbnail` 作为展示图（:71-75）。
- **参数/本地化面向创作者**：核心是 `LivelyProperties.json`（转换器支持 9 种控件，含 schema 未列出的 `scalerDropdown`）。有 `LivelyProperties.loc.json` 多语言（`zh-CN` 等，`Languages→locale→key→text/value/help/items`），`LivelyInfo.loc.json` 本地化标题/描述（`LivelyInfoUtil.GetLocalized`，`LibraryViewModel.cs:800`）。
- `folderDropdown` 的 `folder/filter` 让创作者暴露资源目录，值解析为相对入口 html 的路径（`LivelyPropertyUtil.cs:133-139`）。`LivelyInfo.Arguments` 是 Web 壁纸开启系统信息/NowPlaying/暂停事件等 API 的开关（见 §4）。
- **“主题”概念很有限**：仓库里的 “Theme” 指 Lively 自己的**应用界面背景/强调色**，不是 Windows 桌面主题：`ThemeModel` 有 `Name/Description/File/Preview/Type(picture|shader)/AccentColor/Tags`（`Lively.Models/ThemeModel.cs`）。
- 壁纸目录里放 `lively_theme/theme.json` 可让该壁纸提供 App 主题背景，无则用壁纸截图（`MainViewModel.cs:443-491`；`AppThemeFactory.cs:30-38`）。它不控制任务栏/图标/窗口主题，也没有 token/schema/继承/覆盖机制；不要把它当“主题包规范”。
- **创建辅助**：仅有“打开文件”和“从图片生成深度壁纸”（MiDaS 模型，模型需运行时下载到 `%LOCALAPPDATA%\Lively Wallpaper\ML\Midas\model.onnx`；`AddWallpaperCreateViewModel.cs:19-45`；`DepthEstimateWallpaperViewModel.cs:35-37`；视频转码入口被注释掉）。
- 没有 Web 壁纸脚手架/模板、没有属性 schema 校验、没有预览热重载、没有属性编辑的本地化编辑器之外的创作工具。
- **对“桌面主题包”的启示（判断）**：Lively 的强项是“壁纸运行时 + 桌面层挂载 + 暂停策略 + 播放器”，不是“主题包格式/创作流水线”。它的 `LivelyInfo.json` + `LivelyProperties.json` 可借鉴为内容清单/参数层，但若我们要做 token、主题继承、事件驱动、统一配置，需要自建清单与引擎；可把 Lively 当“壁纸执行器”接在后面。

## 7. 未验证点 / 风险

- 未构建、未运行、未装依赖；无法验证该 commit 能否编译、播放器在目标机是否工作、各 Windows 版本 WorkerW/Win11 raised desktop 的实际表现、多屏混合 DPI 与 HDR 行为、全屏暂停的实际 CPU/GPU 节省。`README` 的 “~0% CPU/GPU” 未验证。
- 浅克隆仅 1 个提交，无法确认 `core-separation` 相对上游的改动范围/完成度；README 仍把 WinUI 3 作为正式 UI，且 `schemas/` 只有一份 schema、未被代码引用。
- 低优先级代码线索：`SetDesktopPictureOrLockscreen` 名为“lockscreen”但实际只调用 `IDesktopWallpaper.SetWallpaper`（`WinDesktopCore.cs:440-510`）；`LockScreenAutoWallpaper` 只见于设置模型/gRPC 映射，WinUI 里对应 UI 已注释、内核也未读取（全仓 grep 确认）→ 锁屏自动壁纸按所读代码未实现；`Lively.Player.Wmf` 依赖系统编解码器失败场景只看到错误日志；Gallery/更新/ML 的实现未审计。
- 外部依赖的许可证（mpv/VLC/CEF/WebView2/NAudio/ImageMagick 等）与 GPL-3.0 的组合需进一步确认；本报告只记录 `LICENSE` 为 GPL-3.0。
- 若走“仅复用玩家 exe”路线，需自行验证：`plugins/` 目录约定、net472 + .NET Framework 4.7.2 在目标系统是否可用、WebView2 Runtime 是否已安装（缺失时播放器以 exit code 2 报 `WallpaperWebView2NotFoundException`，`WebWebView2.cs:205-215`）、以及 Windows 沙盒/受控环境中能否 `SetParent` 到 WorkerW。

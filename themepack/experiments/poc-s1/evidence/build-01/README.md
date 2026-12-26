# S1 build-01 · 原始 Weasel x64 Release 构建（未接自研 UI、未在 VM 安装）

> 状态：**构建突破**。`weaselx64.dll` / `WeaselServer.exe` / `WeaselDeployer.exe` 已在主机 build cache 从 Weasel pin `3c7b5a5f…` 构建成功（x64 Release，0 errors）。**尚未**安装/注册/运行到 VM，**尚未**打自研候选 UI 接缝 patch；不是 S1 go / D17 结论。

## 构建配方（本次实际）

- 源码：`research/upstream/weasel`（浅 clone）→ 复制到 `C:\ThemePackBuild\weasel`（ASCII 路径；未改上游源码）；未检出的子模块不参与这三个工程（`WeaselTSF` 只依赖 `WeaselUI` + `WeaselIPC`；`WeaselServer`/`Deployer` 额外用 prebuilt librime）。
- 工具链：VS 2022 Build Tools 17.14 / MSVC **14.44.35207** / platform toolset **v143** / Windows SDK **10.0.26100.0**；通过 VS installer 在主机 BuildTools 补装 **ATL** 与 **ATLMFC/MFC** 组件（`afxres.h` 需要 MFC headers）；未改主机用户配置/输入法。
- Boost：**1.88.0**（`archives.boost.io`），用 `b2` 构建 static `/MT` x64 release：atomic、chrono、date_time、filesystem、regex、serialization、system、thread、wserialization。**Boost 1.84.0 在 MSVC 14.44 下 `b2` 失败**（`msvc-setup.nup` 缺失）；1.88 成功。
- librime：用官方 **1.19.0** release 的 prebuilt Windows msvc x64 包（`rime-1.19.0-Windows-msvc-x64.7z`；含 `rime.lib`/`rime.dll`/`rime_*.h`），复制到 build checkout 的 `include/`、`lib64/`、`output/`；未在本轮从源码构建 librime。
- 生成 `weasel.props`（`render.js`）后分别：
  - `msbuild WeaselTSF\WeaselTSF.vcxproj /t:Build /p:Configuration=Release /p:Platform=x64 /p:SolutionDir=C:\ThemePackBuild\weasel\ /p:BOOST_ROOT=C:\ThemePackBuild\boost_1_88_0 /p:PLATFORM_TOOLSET=v143 /m`
  - 同样参数构建 `WeaselServer\WeaselServer.vcxproj`、`WeaselDeployer\WeaselDeployer.vcxproj`。
- `WeaselTSF` 第一次失败于 RC1015 `afxres.h` 缺失（只装 ATL 不够）；补装 MFC 组件后通过。`WeaselServer` / `WeaselDeployer` 直接通过。

## 产物（本目录）

| 文件 | bytes | sha256（前 16） | 说明 |
| --- | ---: | --- | --- |
| `weaselx64.dll` | 1,091,072 | `6ea4b089285ea567…` | x64 TSF DLL；**仍是上游 WeaselUI 绘制** |
| `WeaselServer.exe` | 2,317,824 | `db33fb0da230a977…` | Rime server host |
| `WeaselDeployer.exe` | 1,218,560 | `64b46e4249dea5b3…` | 部署器（含 UIStyleSettingsDialog 预览代码） |

完整 hash/size/依赖/pin 见 `artifact-manifest.json`；构建日志和 cmd 脚本同目录。Weasel pin `3c7b5a5fbd08441d3016fc187559304074ffca2e`；rime prebuilt 1.19.0；Boost 1.88.0。

## 尚未做（下一轮）

1. **自研候选 UI 接缝**：尚未把 `ThemePack.InputPreview` 的共享 renderer 提取并替换 `WeaselUI/WeaselPanel` 绘制；当前 `weaselx64.dll` 是原始 WeaselUI。
2. **VM 安装/注册**：尚未在隔离 VM 部署 `weaselx64.dll`/`WeaselServer.exe`/Rime data/TSF profile；尚未验证真实输入、候选窗、点击提交、焦点/owned、宿主矩阵/DPI。
3. **pin 决议**：Weasel 子模块 librime pin `1c233581…` 与设计 §3.3 `d7292702…` 不一致；本轮用 prebuilt 1.19.0 作为构建 spike 输入，需要在决策记录/ADR 固化。
4. **构建位置偏差**：按设计构建工具应在 build VM；本轮用主机 BuildTools + `C:\ThemePackBuild`（未在主机运行壳层/输入法）；需要记录并决定后续 build VM 方案（本次 install 的 ATL/MFC 在主机 BuildTools）。
5. Boost 版本（1.88）和 prebuilt librime 均为本轮构建输入；需在 build recipe/pin 记录，不能误当最终 pin。

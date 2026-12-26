# aurora-mini · themec v0 示例 Source（不含生成物）

由 `themec init` 生成，等价于 `themec init <dir>` 的结果。包含：

- `theme.json`（schemaVersion 0.1；wallpaper required / widgets required / input optional）
- `tokens/base.json` + `tokens/modes/{dark,light}.json`（颜色/字体/圆角；`$ref` 解析）
- `surfaces/{wallpaper,widgets,input}/spec.json`
- `components/clock-01.json`、`options.json`（boolean/enum/number/geometry，含 `rebuild` 与 `layoutEdit`）
- `presets/{dark,light}.json`（mode + token/option 覆盖）
- `assets.json` + `assets/bg-aurora.png`（320×180，自生成极光示意）、`previews/cover.png`

用它验证/编译/导出：

```powershell
$env:DOTNET_ROOT = '<themepack>\.tools\dotnet'
& themepack\themec\bin\Release\net10.0\themec.exe validate themepack\samples\aurora-mini
& themepack\themec\bin\Release\net10.0\themec.exe compile themepack\samples\aurora-mini --out artifacts\aurora-mini
& themepack\themec\bin\Release\net10.0\themec.exe export themepack\samples\aurora-mini --out artifacts\aurora-mini.themepack
```

生成物与 golden 对照见 `themepack/contracts/fixtures/`；源不含任何上游 Weasel 配置、Lively/Rainmeter 资源或可执行文件。

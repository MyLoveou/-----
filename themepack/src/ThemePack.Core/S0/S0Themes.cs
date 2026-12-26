namespace ThemePack.Core;

/// <summary>S0 假主题目录：提供两个确定性的只读 generation 与按标识、别名、generation 查找的能力；不实现 Theme Source 编译器与真实 provider。</summary>
public static class S0Themes
{
    /// <summary>假主题 A：主题标识 dev.themepack.s0.aurora，展示名 S0 Aurora。</summary>
    public static readonly S0Theme A = Build("A", "dev.themepack.s0.aurora", "1.0.0", "S0 Aurora");

    /// <summary>假主题 B：主题标识 dev.themepack.s0.lumen，展示名 S0 Lumen。</summary>
    public static readonly S0Theme B = Build("B", "dev.themepack.s0.lumen", "1.0.0", "S0 Lumen");

    /// <summary>全部 S0 假主题列表，顺序为 A、B。</summary>
    public static readonly IReadOnlyList<S0Theme> All = [A, B];

    /// <summary>按 themeId 精确查找假主题。</summary>
    /// <param name="themeId">要查找的主题标识。</param>
    /// <returns>匹配的假主题；找不到时为 null。</returns>
    public static S0Theme? FindByThemeId(string themeId)
        => Find(t => string.Equals(t.ThemeId, themeId, StringComparison.Ordinal));

    /// <summary>按别名（不区分大小写）查找假主题。</summary>
    /// <param name="alias">要查找的主题别名（A 或 B）。</param>
    /// <returns>匹配的假主题；找不到时为 null。</returns>
    public static S0Theme? FindByAlias(string alias)
        => Find(t => string.Equals(t.Alias, alias, StringComparison.OrdinalIgnoreCase));

    /// <summary>按 generation 摘要精确查找假主题。</summary>
    /// <param name="generation">要查找的 generation 摘要。</param>
    /// <returns>匹配的假主题；找不到时为 null。</returns>
    public static S0Theme? FindByGeneration(string generation)
        => Find(t => string.Equals(t.Generation, generation, StringComparison.Ordinal));

    /// <summary>按给定条件在全部假主题中查找首个匹配项。</summary>
    /// <param name="predicate">主题匹配条件。</param>
    /// <returns>首个匹配的假主题；无匹配时为 null。</returns>
    private static S0Theme? Find(Func<S0Theme, bool> predicate) => All.FirstOrDefault(predicate);

    /// <summary>构造一个 S0 假主题，包含固定的壁纸与小组件表面，并按其描述符计算 generation 摘要。</summary>
    /// <param name="alias">主题别名。</param>
    /// <param name="themeId">主题标识。</param>
    /// <param name="version">主题版本（SemVer）。</param>
    /// <param name="name">展示用主题名称，仅参与 generation 描述符计算。</param>
    /// <returns>新构造的 S0 假主题。</returns>
    private static S0Theme Build(string alias, string themeId, string version, string name)
    {
        var surfaces = BuildSurfaces();
        var generation = ComputeGeneration(themeId, version, name, surfaces);
        return new S0Theme
        {
            Alias = alias,
            ThemeId = themeId,
            ThemeVersion = version,
            PresetId = "dark",
            Generation = generation,
            Surfaces = surfaces,
        };
    }

    /// <summary>构造 S0 假主题固定的表面规格：壁纸与小组件，均由 fake provider 承载且为必需表面。</summary>
    /// <returns>壁纸、小组件两个表面规格的列表。</returns>
    private static List<S0SurfaceSpec> BuildSurfaces()
    {
        return
        [
            new() { Surface = Surfaces.Wallpaper, RouteId = "fake", ProviderId = "fake.wallpaper", Required = true },
            new() { Surface = Surfaces.Widgets, RouteId = "fake", ProviderId = "fake.widgets", Required = true },
        ];
    }

    /// <summary>按固定的描述符字段与顺序计算 S0 generation 摘要，保证假主题 generation 可复现。</summary>
    /// <param name="themeId">主题标识。</param>
    /// <param name="version">主题版本（SemVer）。</param>
    /// <param name="name">展示用主题名称。</param>
    /// <param name="surfaces">主题包含的表面规格。</param>
    /// <returns>带 "sha256:" 前缀的 generation 摘要。</returns>
    private static string ComputeGeneration(string themeId, string version, string name, List<S0SurfaceSpec> surfaces)
    {
        var descriptor = new
        {
            format = "themepack-s0/v1",
            themeId,
            themeVersion = version,
            presetId = "dark",
            name,
            surfaces = surfaces.Select(s => new { surface = s.Surface, routeId = s.RouteId, providerId = s.ProviderId, providerVersion = s.ProviderVersion, required = s.Required }),
        };
        return TpJson.Sha256Prefixed("themepack-s0-generation/v1\n" + TpJson.Serialize(descriptor));
    }
}

namespace ThemePack.Core;

/// <summary>S0 假主题目录中的一个确定性只读主题 generation。</summary>
public sealed class S0Theme
{
    /// <summary>主题别名（如 A 或 B），用于测试与脚本检索。</summary>
    public string Alias { get; set; } = "";

    /// <summary>主题标识（反向 DNS，如 dev.themepack.s0.aurora）。</summary>
    public string ThemeId { get; set; } = "";

    /// <summary>主题版本（SemVer）。</summary>
    public string ThemeVersion { get; set; } = "1.0.0";

    /// <summary>主题默认预设标识。</summary>
    public string PresetId { get; set; } = "dark";

    /// <summary>由主题描述符计算出的 generation 摘要。</summary>
    public string Generation { get; set; } = "";

    /// <summary>该主题包含的表面规格列表。</summary>
    public List<S0SurfaceSpec> Surfaces { get; set; } = new();
}

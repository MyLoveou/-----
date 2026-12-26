namespace ThemePack.Core;

/// <summary>apply.start 控制请求参数，指定要应用的主题。</summary>
public sealed class ApplyParams
{
    /// <summary>要应用的主题标识。</summary>
    public string ThemeId { get; set; } = "";
}

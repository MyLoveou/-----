namespace ThemePack.Core;

/// <summary>S0 假主题目录中单个表面的期望规格，记录路由、provider 与是否为必需表面。</summary>
public sealed class S0SurfaceSpec
{
    /// <summary>表面标识。</summary>
    public string Surface { get; set; } = "";

    /// <summary>该表面使用的路由标识，S0 固定为 "fake"。</summary>
    public string RouteId { get; set; } = "fake";

    /// <summary>provider 标识（如 fake.wallpaper）。</summary>
    public string ProviderId { get; set; } = "";

    /// <summary>provider 的版本（SemVer）。</summary>
    public string ProviderVersion { get; set; } = "0.1.0";

    /// <summary>该表面是否为必需表面；必需表面失败会导致事务失败或回滚。</summary>
    public bool Required { get; set; } = true;
}

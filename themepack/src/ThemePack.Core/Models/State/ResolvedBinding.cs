namespace ThemePack.Core;

/// <summary>单个表面解析并物化后的绑定信息，记录选中的路由、provider 与配置摘要。</summary>
public sealed class ResolvedBinding
{
    /// <summary>绑定的表面标识。</summary>
    public string Surface { get; set; } = "";

    /// <summary>目标 generation 的 Plan 中为该表面选中的路由标识。</summary>
    public string RouteId { get; set; } = "";

    /// <summary>实际承载该表面的 provider 标识。</summary>
    public string ProviderId { get; set; } = "";

    /// <summary>实际解析到的 provider 版本（SemVer）。</summary>
    public string ProviderVersion { get; set; } = "0.1.0";

    /// <summary>该路由所需能力及已满足版本的映射（能力标识 → SemVer）。</summary>
    public Dictionary<string, string> CapabilityVersions { get; set; } = new();

    /// <summary>该表面已物化配置的摘要，与 Profile 有效值摘要不同，LiveMutation 成功时更新。</summary>
    public string ConfigDigest { get; set; } = "";
}

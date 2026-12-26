namespace ThemePack.Core;

/// <summary>rollback 请求中的恢复目标，指向应重新呈现的上一份配置。</summary>
public sealed class RollbackRestore
{
    /// <summary>恢复目标的 generation。</summary>
    public string Generation { get; set; } = "";

    /// <summary>恢复目标的路由标识。</summary>
    public string RouteId { get; set; } = "";

    /// <summary>恢复目标的配置文件路径。</summary>
    public string ConfigPath { get; set; } = "";

    /// <summary>恢复目标的配置摘要。</summary>
    public string ConfigDigest { get; set; } = "";
}

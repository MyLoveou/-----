namespace ThemePack.Core;

/// <summary>commit 请求负载，要求 worker 将已准备的内容切换为可见。</summary>
public sealed class CommitPayload
{
    /// <summary>要提交的 generation。</summary>
    public string Generation { get; set; } = "";

    /// <summary>要提交的路由标识。</summary>
    public string RouteId { get; set; } = "";

    /// <summary>要提交的配置摘要，需与 prepare 时一致。</summary>
    public string ConfigDigest { get; set; } = "";
}

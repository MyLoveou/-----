namespace ThemePack.FakeWorker;

/// <summary>fake worker 写出的“外部外观”文档（&lt;surface&gt;.json 的模型）。</summary>
internal sealed class FakeExternalState
{
    /// <summary>surface 标识。</summary>
    public string Surface { get; set; } = "";

    /// <summary>当前代 generation；cleared 文档写空串。</summary>
    public string Generation { get; set; } = "";

    /// <summary>当前 routeId；cleared 文档写空串。</summary>
    public string RouteId { get; set; } = "";

    /// <summary>当前配置摘要 configDigest；cleared 文档写空串。</summary>
    public string ConfigDigest { get; set; } = "";

    /// <summary>从 prepare 配置读出的主题 ID；未知时为空串。</summary>
    public string ThemeId { get; set; } = "";

    /// <summary>从 prepare 配置读出的主题版本；未知时为空串。</summary>
    public string ThemeVersion { get; set; } = "";

    /// <summary>写入方标识，恒为 <c>fake-worker</c>。</summary>
    public string WrittenBy { get; set; } = "fake-worker";

    /// <summary>写入时刻（ISO-8601 UTC）。</summary>
    public string WrittenAt { get; set; } = "";
}

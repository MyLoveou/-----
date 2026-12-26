namespace ThemePack.FakeWorker;

/// <summary>commit 成功响应的 payload。</summary>
internal sealed class CommitResult
{
    /// <summary>是否已 commit；成功响应恒为 true。</summary>
    public bool Committed { get; set; } = true;

    /// <summary>已提交的 generation。</summary>
    public string Generation { get; set; } = "";

    /// <summary>已提交的 routeId。</summary>
    public string RouteId { get; set; } = "";

    /// <summary>已提交的 configDigest。</summary>
    public string ConfigDigest { get; set; } = "";

    /// <summary>外部外观是否已可见；commit 成功恒为 true。</summary>
    public bool Visible { get; set; } = true;
}

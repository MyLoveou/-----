namespace ThemePack.FakeWorker;

/// <summary>prepare 成功响应的 payload。</summary>
internal sealed class PrepareResult
{
    /// <summary>是否已 prepare；成功响应恒为 true。</summary>
    public bool Prepared { get; set; } = true;

    /// <summary>本次 prepare 采用的 generation。</summary>
    public string Generation { get; set; } = "";

    /// <summary>本次 prepare 采用的 routeId。</summary>
    public string RouteId { get; set; } = "";

    /// <summary>本次 prepare 采用的 configDigest。</summary>
    public string ConfigDigest { get; set; } = "";

    /// <summary>已加载的资源列表；fake 不加载资源，恒为空数组。</summary>
    public List<string> LoadedAssets { get; set; } = new();
}

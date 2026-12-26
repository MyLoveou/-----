namespace ThemePack.FakeWorker;

/// <summary>applyDelta in-place 成功响应的 payload。</summary>
internal sealed class ApplyDeltaInPlaceResult
{
    /// <summary>是否已就地应用；成功响应恒为 true。</summary>
    public bool Applied { get; set; } = true;

    /// <summary>应用后记录的新 configDigest。</summary>
    public string ConfigDigest { get; set; } = "";
}

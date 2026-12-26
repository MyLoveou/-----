namespace ThemePack.FakeWorker;

/// <summary>applyDelta rebuild 成功响应的 payload。</summary>
internal sealed class ApplyDeltaRebuildResult
{
    /// <summary>是否已重建；成功响应恒为 true。</summary>
    public bool Rebuilt { get; set; } = true;

    /// <summary>重建后记录的新 configDigest。</summary>
    public string ConfigDigest { get; set; } = "";
}

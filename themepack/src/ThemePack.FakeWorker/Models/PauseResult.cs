namespace ThemePack.FakeWorker;

/// <summary>pause 成功响应的 payload。</summary>
internal sealed class PauseResult
{
    /// <summary>覆盖后 effectiveReasons 非空即为 true，否则为 false。</summary>
    public bool Paused { get; set; }

    /// <summary>覆盖并去重、按 ordinal 排序后的有效暂停原因集合。</summary>
    public List<string> EffectiveReasons { get; set; } = new();
}

namespace ThemePack.FakeWorker;

/// <summary>resume 成功响应的 payload。</summary>
internal sealed class ResumeResult
{
    /// <summary>覆盖后 effectiveReasons 为空即为 true，否则为 false。</summary>
    public bool Resumed { get; set; }

    /// <summary>覆盖并去重、按 ordinal 排序后的有效暂停原因集合。</summary>
    public List<string> EffectiveReasons { get; set; } = new();
}

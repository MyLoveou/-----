namespace ThemePack.FakeWorker;

/// <summary>一次 prepare/commit/rollback 生效的代元数据快照；applyDelta 只更新其中的 ConfigDigest。</summary>
internal sealed class GenerationSnapshot
{
    /// <summary>代标识（generation）。</summary>
    public string Generation { get; set; } = "";

    /// <summary>路由标识（routeId）。</summary>
    public string RouteId { get; set; } = "";

    /// <summary>配置摘要（configDigest）；applyDelta 成功后就地更新。</summary>
    public string ConfigDigest { get; set; } = "";

    /// <summary>prepare 时传入的配置文件路径；rollback restore 时来自 restore 快照。</summary>
    public string ConfigPath { get; set; } = "";

    /// <summary>prepare 时传入的 presetId；未提供时为空串。</summary>
    public string PresetId { get; set; } = "";

    /// <summary>prepare 时传入的 packRoot；未提供时为空串。</summary>
    public string PackRoot { get; set; } = "";

    /// <summary>从配置读出的主题 ID；未知时为空串。</summary>
    public string ThemeId { get; set; } = "";

    /// <summary>从配置读出的主题版本；未知时为空串。</summary>
    public string ThemeVersion { get; set; } = "";

    /// <summary>浅克隆快照，避免 active 与 prepared 共享同一可变实例。</summary>
    public GenerationSnapshot Clone() => (GenerationSnapshot)MemberwiseClone();
}

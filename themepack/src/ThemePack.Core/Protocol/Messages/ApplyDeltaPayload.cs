namespace ThemePack.Core;

/// <summary>applyDelta 请求负载，用于原地增量应用配置，或作为 rebuild 变体重建单个表面。</summary>
public sealed class ApplyDeltaPayload
{
    /// <summary>目标 generation。</summary>
    public string Generation { get; set; } = "";

    /// <summary>变更前的基础配置摘要，用于冲突检测；可空。</summary>
    public string? BaseConfigDigest { get; set; }

    /// <summary>应用后的新配置摘要。</summary>
    public string ConfigDigest { get; set; } = "";

    /// <summary>新有效配置的文件路径。</summary>
    public string ConfigPath { get; set; } = "";

    /// <summary>要应用的增量变更列表；in-place 模式使用，rebuild 变体为空。</summary>
    public List<DeltaChange> Changes { get; set; } = new();

    /// <summary>触发本次变更的 LiveMutation 操作标识；可空。</summary>
    public string? OpId { get; set; }

    /// <summary>是否以重建模式执行（不携带增量变更，仅重建对应表面）。</summary>
    public bool Rebuild { get; set; }

    /// <summary>重建变体对应的表面标识；非重建变体为空。</summary>
    public string? Surface { get; set; }
}

namespace ThemePack.Core;

/// <summary>受管外部状态（如原壁纸、输入法受管配置）的不透明快照引用，供基线与 Previous 恢复使用。</summary>
public sealed class ExternalSnapshot
{
    /// <summary>该外部快照所属的表面标识。</summary>
    public string Surface { get; set; } = "";

    /// <summary>拥有并负责该受管外部状态的 provider 标识。</summary>
    public string ProviderId { get; set; } = "";

    /// <summary>provider 定义的快照类别（如逐屏壁纸或受管输入法配置），核心不解释其取值。</summary>
    public string Kind { get; set; } = "fake-external";

    /// <summary>指向受管存储内快照的不透明引用，由 provider 解释，核心只存取与转发。</summary>
    public string SnapshotRef { get; set; } = "";

    /// <summary>该受管外部状态的摘要，用于冲突比对；缺失时无法参与比对。</summary>
    public string? Digest { get; set; }

    /// <summary>逐屏外部项对应的显示器标识（如 "primary"）；非逐屏项为空。</summary>
    public string? DisplayId { get; set; }

    /// <summary>实际捕获该外部快照的 UTC 时间（ISO-8601）。</summary>
    public string CapturedAt { get; set; } = Time.NowIso();
}

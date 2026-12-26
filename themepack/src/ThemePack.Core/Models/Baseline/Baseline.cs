namespace ThemePack.Core;

/// <summary>首次接管前的系统外观基线（“安装前”），按用户唯一，写入后不可变。</summary>
public sealed class Baseline
{
    /// <summary>基线文件格式版本，当前为 1。</summary>
    public int BaselineFormatVersion { get; set; } = 1;

    /// <summary>基线文件类型常量，固定为 "baseline"。</summary>
    public string Kind { get; set; } = "baseline";

    /// <summary>基线唯一标识（bl- 前缀的 ULID），写入后稳定不变。</summary>
    public string BaselineId { get; set; } = "";

    /// <summary>基线所属用户的 SID 哈希。</summary>
    public string UserSidHash { get; set; } = "";

    /// <summary>基线原子落盘的 UTC 时间（ISO-8601），发生于首次外部写入之前。</summary>
    public string CapturedAt { get; set; } = Time.NowIso();

    /// <summary>基线必需项是否全部捕获成功；存在任何缺口时为 false。</summary>
    public bool CaptureComplete { get; set; } = true;

    /// <summary>基线来源，v1 仅取 "first-takeover"。</summary>
    public string Source { get; set; } = "first-takeover";

    /// <summary>首次接管前采集到的受管外部状态快照引用列表。</summary>
    public List<ExternalSnapshot> ExternalSnapshots { get; set; } = new();

    /// <summary>所有已捕获外部项摘要的聚合摘要，用于快速判断当前外部状态是否与基线一致；为空表示无法比对。</summary>
    public string? ExternalDigest { get; set; }

    /// <summary>基线捕获的缺口列表；非空时 CaptureComplete 为 false。</summary>
    public List<BaselineGap> Gaps { get; set; } = new();
}

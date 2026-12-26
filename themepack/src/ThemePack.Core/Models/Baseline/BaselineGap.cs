namespace ThemePack.Core;

/// <summary>基线捕获或恢复过程中无法完成的缺口记录，用于如实报告部分恢复的遗留项。</summary>
public sealed class BaselineGap
{
    /// <summary>存在缺口的表面标识。</summary>
    public string Surface { get; set; } = "";

    /// <summary>相关的 provider 标识；无法确定时为空。</summary>
    public string? ProviderId { get; set; }

    /// <summary>缺口原因码（既有错误码或内核定义的缺口码）。</summary>
    public string Code { get; set; } = "";

    /// <summary>脱敏后的简短说明，不含用户内容、路径或凭据；可为空。</summary>
    public string? Detail { get; set; }
}

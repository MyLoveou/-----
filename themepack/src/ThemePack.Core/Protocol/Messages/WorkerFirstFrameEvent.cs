namespace ThemePack.Core;

/// <summary>worker 在 commit 确认后异步上报的首帧事件（firstFrame），证明目标画面已呈现。</summary>
public sealed class WorkerFirstFrameEvent
{
    /// <summary>首帧对应的 generation。</summary>
    public string Generation { get; set; } = "";

    /// <summary>首帧对应的路由标识。</summary>
    public string RouteId { get; set; } = "";

    /// <summary>呈现首帧的显示器标识，默认 "monitor-1"；可空。</summary>
    public string? MonitorId { get; set; } = "monitor-1";

    /// <summary>首帧呈现的 UTC 时间（ISO-8601）。</summary>
    public string PresentedAt { get; set; } = Time.NowIso();

    /// <summary>首帧呈现耗时（毫秒）；可空。</summary>
    public double? FrameTimeMs { get; set; }
}

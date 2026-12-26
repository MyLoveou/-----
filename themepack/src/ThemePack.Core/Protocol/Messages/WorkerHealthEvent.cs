namespace ThemePack.Core;

/// <summary>worker 上报或回应的健康信息（health），既作周期心跳，也用于响应 Supervisor 的 health 查询。</summary>
public sealed class WorkerHealthEvent
{
    /// <summary>健康状态：healthy、degraded 或 unresponsive。</summary>
    public string Status { get; set; } = "healthy";

    /// <summary>当前加载或提交的 generation；可空。</summary>
    public string? Generation { get; set; }

    /// <summary>当前使用的路由标识；可空。</summary>
    public string? RouteId { get; set; }

    /// <summary>最近一次心跳的 UTC 时间（ISO-8601）。</summary>
    public string LastHeartbeatAt { get; set; } = Time.NowIso();

    /// <summary>连续缺失的心跳次数。</summary>
    public int MissedHeartbeats { get; set; }

    /// <summary>最近一次错误的说明；无错误时为空。</summary>
    public string? LastError { get; set; }
}

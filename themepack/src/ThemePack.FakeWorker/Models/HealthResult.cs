namespace ThemePack.FakeWorker;

/// <summary>health 成功响应的 payload。</summary>
internal sealed class HealthResult
{
    /// <summary>健康状态，fake worker 恒为 <c>healthy</c>。</summary>
    public string Status { get; set; } = "healthy";

    /// <summary>当前生效代的 generation；未 prepare/commit 时为 null（JSON 中省略）。</summary>
    public string? Generation { get; set; }

    /// <summary>当前生效代的 routeId；未 prepare/commit 时为 null（JSON 中省略）。</summary>
    public string? RouteId { get; set; }

    /// <summary>本次健康响应的时刻（ISO-8601 UTC）。</summary>
    public string LastHeartbeatAt { get; set; } = "";

    /// <summary>错过的能力心跳数；fake 恒为 0。</summary>
    public int MissedHeartbeats { get; set; }
}

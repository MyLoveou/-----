namespace ThemePack.Core;

/// <summary>某个表面的降级记录，说明由系统能力或健康原因造成的降级，与用户主动停用分开维护。</summary>
public sealed class Degradation
{
    /// <summary>发生降级的表面标识。</summary>
    public string Surface { get; set; } = "";

    /// <summary>降级原因错误码（如 E_CAP_UNAVAILABLE、E_WORKER_BACKOFF_EXHAUSTED）。</summary>
    public string Code { get; set; } = "";

    /// <summary>相关的路由标识；无法确定对应路由时为空。</summary>
    public string? RouteId { get; set; }

    /// <summary>脱敏后的简短说明，不含用户内容、路径或凭据；可为空。</summary>
    public string? Detail { get; set; }
}

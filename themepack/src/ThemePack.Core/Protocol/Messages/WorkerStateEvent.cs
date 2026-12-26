namespace ThemePack.Core;

/// <summary>worker 上报的状态迁移事件（state）；仅表示迁移完成，是过程进度，不是完成或失败信号。</summary>
public sealed class WorkerStateEvent
{
    /// <summary>迁移后的新状态（如 Preparing、Ready、Active）。</summary>
    public string State { get; set; } = "";

    /// <summary>迁移前的上一状态；可空。</summary>
    public string? PreviousState { get; set; }

    /// <summary>事件关联的 generation；可空。</summary>
    public string? Generation { get; set; }

    /// <summary>事件关联的路由标识；可空。</summary>
    public string? RouteId { get; set; }

    /// <summary>触发本次迁移的原因（如 prepare-requested、commit、crash）；可空。</summary>
    public string? Reason { get; set; }

    /// <summary>迁移到失败状态时的结构化错误对象；非失败迁移为空。</summary>
    public ErrorObject? Error { get; set; }
}

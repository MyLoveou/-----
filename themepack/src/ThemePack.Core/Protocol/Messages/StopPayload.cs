namespace ThemePack.Core;

/// <summary>stop 请求负载，要求 worker 在宽限时间内完成收尾并有序退出。</summary>
public sealed class StopPayload
{
    /// <summary>停止原因。</summary>
    public string Reason { get; set; } = "stop";

    /// <summary>允许 worker 完成收尾的宽限时间（毫秒）。</summary>
    public int GraceMs { get; set; } = 3000;
}

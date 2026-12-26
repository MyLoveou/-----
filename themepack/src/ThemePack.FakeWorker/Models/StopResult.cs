namespace ThemePack.FakeWorker;

/// <summary>stop 成功响应的 payload（stop ack）。</summary>
internal sealed class StopResult
{
    /// <summary>是否正在停止；ack 恒为 true。</summary>
    public bool Stopping { get; set; } = true;
}

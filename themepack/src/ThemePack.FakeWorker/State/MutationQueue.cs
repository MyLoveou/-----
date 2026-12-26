namespace ThemePack.FakeWorker;

/// <summary>
/// 把状态变更请求按接收顺序串成一条异步链：流水线发送的 prepare/commit 不会互相超车。
/// health/describe/stop 不进本队列，因此在 hang 故障期间仍可响应。
/// </summary>
internal sealed class MutationQueue
{
    /// <summary>保护链尾替换的互斥门（仅保护引用交换，不覆盖任务执行）。</summary>
    private readonly object _gate = new();

    /// <summary>当前链尾任务；新请求追加在其后。</summary>
    private Task _tail = Task.CompletedTask;

    /// <summary>把一段异步处理追加到队列尾部；前序任务失败或取消不会阻塞后续任务入队。</summary>
    /// <param name="work">要串行执行的异步处理。</param>
    public void Enqueue(Func<Task> work)
    {
        lock (_gate)
        {
            _tail = _tail
                .ContinueWith(_ => work(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default)
                .Unwrap();
        }
    }
}

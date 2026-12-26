using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>状态变更处理器的公共依赖与挂起/失败辅助；所有处理器都在 stateGate 内被调用。</summary>
internal abstract class OperationHandlerBase
{
    /// <summary>挂起故障的最短等待秒数（等待 60s 后释放状态队列，但仍不回复）。</summary>
    private const int HangSeconds = 60;

    /// <summary>worker 进程配置（fault/surface 等）。</summary>
    protected readonly FakeWorkerOptions Options;

    /// <summary>外部状态存储；commit/rollback/applyDelta 写外部外观时使用。</summary>
    protected readonly ExternalStateStore Store;

    /// <summary>日志器。</summary>
    protected readonly WorkerLog Log;

    /// <summary>共享的会话状态机。</summary>
    protected readonly WorkerState State;

    /// <summary>错误对象工厂。</summary>
    protected readonly WorkerErrorFactory Errors;

    /// <summary>shutdown 取消令牌；hang 等待在 stop/管道关闭时被取消。</summary>
    protected readonly CancellationToken ShutdownToken;

    /// <summary>创建处理器并保存公共依赖。</summary>
    /// <param name="options">worker 配置。</param>
    /// <param name="store">外部状态存储。</param>
    /// <param name="log">日志器。</param>
    /// <param name="state">共享状态机。</param>
    /// <param name="errors">错误对象工厂。</param>
    /// <param name="shutdownToken">shutdown 取消令牌。</param>
    protected OperationHandlerBase(
        FakeWorkerOptions options,
        ExternalStateStore store,
        WorkerLog log,
        WorkerState state,
        WorkerErrorFactory errors,
        CancellationToken shutdownToken)
    {
        Options = options;
        Store = store;
        Log = log;
        State = state;
        Errors = errors;
        ShutdownToken = shutdownToken;
    }

    /// <summary>挂起当前操作 60s 或直到 shutdown；取消时静默返回，由调用方返回 null 不回复。</summary>
    protected async Task HangAsync()
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(HangSeconds), ShutdownToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // stop / pipe close / shutdown: release the state gate and leave without replying.
        }
    }

    /// <summary>把错误对象包装成只含失败回复的操作结果。</summary>
    /// <param name="error">失败错误对象。</param>
    /// <returns>不含任何事件的操作结果。</returns>
    protected static OperationOutcome FailOutcome(ErrorObject error) => new(WorkerReply.Failure(error));
}

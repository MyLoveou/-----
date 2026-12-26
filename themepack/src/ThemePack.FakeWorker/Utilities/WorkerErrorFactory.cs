using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>集中构造 fake worker 的错误对象，固定 stage/surface/retryable 与 <c>details.reason</c> 约定。</summary>
internal sealed class WorkerErrorFactory
{
    /// <summary>本 worker 的 surface，写入每个错误对象的 surface 字段。</summary>
    private readonly string _surface;

    /// <summary>创建错误工厂。</summary>
    /// <param name="surface">本 worker 的 surface 标识。</param>
    public WorkerErrorFactory(string surface) => _surface = surface;

    /// <summary>构造 prepare 校验失败错误（E_WORKER_PREPARE_FAILED，stage=prepare）。</summary>
    public ErrorObject Prepare(string message, string reason)
        => ErrorObject.Of(ErrorCodes.WorkerPrepareFailed, message, "prepare", _surface, retryable: false, details: Details(reason));

    /// <summary>构造 commit 校验/写外部失败错误（E_WORKER_COMMIT_FAILED，stage=apply）。</summary>
    public ErrorObject Commit(string message, string reason)
        => ErrorObject.Of(ErrorCodes.WorkerCommitFailed, message, "apply", _surface, retryable: false, details: Details(reason));

    /// <summary>构造 rollback 校验/写外部失败错误（E_APPLY_ROLLBACK_FAILED，stage=apply）。</summary>
    public ErrorObject Rollback(string message, string reason)
        => ErrorObject.Of(ErrorCodes.ApplyRollbackFailed, message, "apply", _surface, retryable: false, details: Details(reason));

    /// <summary>构造 applyDelta in-place 失败错误（E_PROFILE_DELTA_FAILED，stage=apply）。</summary>
    public ErrorObject Delta(string message, string reason)
        => ErrorObject.Of(ErrorCodes.ProfileDeltaFailed, message, "apply", _surface, retryable: false, details: Details(reason));

    /// <summary>构造 applyDelta rebuild 失败错误（E_PROFILE_REBUILD_FAILED，stage=apply）。</summary>
    public ErrorObject Rebuild(string message, string reason)
        => ErrorObject.Of(ErrorCodes.ProfileRebuildFailed, message, "apply", _surface, retryable: false, details: Details(reason));

    /// <summary>构造代不匹配/过期错误（E_APPLY_STALE_GENERATION，stage=apply）。</summary>
    public ErrorObject Stale(string message, string reason)
        => ErrorObject.Of(ErrorCodes.ApplyStaleGeneration, message, "apply", _surface, retryable: false, details: Details(reason));

    /// <summary>构造 pause/resume 代不匹配错误（E_IPC_STALE_GENERATION，stage=runtime）。</summary>
    public ErrorObject PauseResumeStale(string message, string reason)
        => ErrorObject.Of(ErrorCodes.IpcStaleGeneration, message, "runtime", _surface, retryable: false, details: Details(reason));

    /// <summary>构造未知方法错误（E_IPC_METHOD_UNSUPPORTED，不设 stage）。</summary>
    public ErrorObject UnsupportedMethod(string method) => ErrorObject.Of(
        ErrorCodes.IpcMethodUnsupported,
        method.Length == 0 ? "request method is missing" : $"unsupported method: {method}",
        surface: _surface);

    /// <summary>构造处理器兜底错误（E_INTERNAL，stage=runtime）。</summary>
    public ErrorObject Internal()
        => ErrorObject.Of(ErrorCodes.Internal, "internal worker error", "runtime", _surface);

    /// <summary>构造只含稳定小写 reason 的 details 字典。</summary>
    private static Dictionary<string, object?> Details(string reason)
        => new() { ["reason"] = reason };
}

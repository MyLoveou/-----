using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>构造故障注入产生的固定错误对象；故障判定仍由各处理器按契约优先级执行。</summary>
internal static class FaultErrors
{
    /// <summary>prepare 故障：E_WORKER_PREPARE_FAILED，message 与 details 均不带 reason。</summary>
    public static ErrorObject Prepare(string surface)
        => ErrorObject.Of(ErrorCodes.WorkerPrepareFailed, "fake prepare failure", "prepare", surface, retryable: false);

    /// <summary>stale-generation 故障：prepare 阶段返回 E_APPLY_STALE_GENERATION。</summary>
    public static ErrorObject StaleGeneration(string surface)
        => ErrorObject.Of(ErrorCodes.ApplyStaleGeneration, "fake stale generation", "prepare", surface, retryable: false,
            details: new Dictionary<string, object?> { ["reason"] = "fake-stale-generation" });

    /// <summary>commit 故障：E_WORKER_COMMIT_FAILED，message 与 details 均不带 reason。</summary>
    public static ErrorObject Commit(string surface)
        => ErrorObject.Of(ErrorCodes.WorkerCommitFailed, "fake commit failure", "apply", surface, retryable: false);

    /// <summary>rollback 故障：E_APPLY_ROLLBACK_FAILED，message 与 details 均不带 reason。</summary>
    public static ErrorObject Rollback(string surface)
        => ErrorObject.Of(ErrorCodes.ApplyRollbackFailed, "fake rollback failure", "apply", surface, retryable: false);

    /// <summary>apply-delta 故障：in-place/rebuild 都返回 E_PROFILE_DELTA_FAILED。</summary>
    public static ErrorObject ApplyDelta(string surface)
        => ErrorObject.Of(ErrorCodes.ProfileDeltaFailed, "fake applyDelta failure", "apply", surface, retryable: false,
            details: new Dictionary<string, object?> { ["reason"] = "fake-apply-delta" });

    /// <summary>rebuild 故障：仅 rebuild 变体返回 E_PROFILE_REBUILD_FAILED。</summary>
    public static ErrorObject Rebuild(string surface)
        => ErrorObject.Of(ErrorCodes.ProfileRebuildFailed, "fake rebuild failure", "apply", surface, retryable: false,
            details: new Dictionary<string, object?> { ["reason"] = "fake-rebuild" });
}

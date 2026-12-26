using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>处理 commit：注入故障优先，校验 prepared 与请求匹配后先写外部状态，再回响应、发 state Active 与 firstFrame。</summary>
internal sealed class CommitHandler : OperationHandlerBase
{
    /// <summary>创建 commit 处理器。</summary>
    /// <param name="options">worker 配置。</param>
    /// <param name="store">外部状态存储。</param>
    /// <param name="log">日志器。</param>
    /// <param name="state">共享状态机。</param>
    /// <param name="errors">错误对象工厂。</param>
    /// <param name="shutdownToken">shutdown 取消令牌。</param>
    public CommitHandler(
        FakeWorkerOptions options,
        ExternalStateStore store,
        WorkerLog log,
        WorkerState state,
        WorkerErrorFactory errors,
        CancellationToken shutdownToken)
        : base(options, store, log, state, errors, shutdownToken)
    {
    }

    /// <summary>执行 commit；commit/commit-hang/crash-before-commit 故障先于入参校验，挂起时返回 null。</summary>
    /// <param name="request">commit 请求 envelope。</param>
    /// <returns>操作结果；挂起故障时返回 null（不回复）。</returns>
    public async Task<OperationOutcome?> ExecuteAsync(WireEnvelope request)
    {
        // Method-level fault injection takes precedence over payload/state validation.
        if (Options.Fault == FakeFaults.Commit)
        {
            return FailOutcome(FaultErrors.Commit(Options.Surface));
        }
        if (Options.Fault == FakeFaults.CommitHang)
        {
            Log.Warn("fault", "commit-hang: suppressing reply for at least 60s (health/stop stay responsive)");
            await HangAsync().ConfigureAwait(false);
            return null;
        }
        if (Options.Fault == FakeFaults.CrashBeforeCommit)
        {
            // Hard crash BEFORE any external write, state change or reply. Exit code 13.
            Log.Error("fault", "crash-before-commit: exiting with code 13 without writing external state or replying");
            Environment.Exit(WorkerExitCodes.CrashBeforeCommit);
            return null; // unreachable
        }
        return TryCommit(request);
    }

    /// <summary>校验 commit 请求与 prepared 匹配，写入外部状态成功后完成提交。</summary>
    /// <param name="request">commit 请求 envelope。</param>
    /// <returns>成功或校验/写外部失败的操作结果。</returns>
    private OperationOutcome? TryCommit(WireEnvelope request)
    {
        var payload = PayloadCodec.Decode<CommitPayload>(request.Payload);
        if (payload is null) return FailOutcome(Errors.Commit("commit payload is missing or invalid", "invalid-payload"));

        var prepared = State.Prepared;
        if (prepared is null) return FailOutcome(Errors.Stale("commit has no prepared generation to commit", "no-prepared-generation"));

        var targetError = ValidateTarget(request, payload, prepared);
        if (targetError is not null) return FailOutcome(targetError);
        if (!TryWriteExternal(prepared)) return FailOutcome(Errors.Commit("failed to write fake external state", "external-write-failed"));
        return CompleteCommit(prepared);
    }

    /// <summary>按契约顺序校验 commit 的 payload generation、envelope generation、routeId 与 configDigest。</summary>
    /// <param name="request">commit 请求 envelope。</param>
    /// <param name="payload">已解码的 commit payload。</param>
    /// <param name="prepared">当前 prepared 快照。</param>
    /// <returns>首个校验错误或 null。</returns>
    private ErrorObject? ValidateTarget(WireEnvelope request, CommitPayload payload, GenerationSnapshot prepared)
    {
        var payloadGeneration = payload.Generation ?? "";
        if (string.IsNullOrWhiteSpace(payloadGeneration) || !string.Equals(payloadGeneration, prepared.Generation, StringComparison.Ordinal))
        {
            return Errors.Stale("commit generation does not match the prepared generation", "generation-mismatch");
        }
        if (!string.IsNullOrWhiteSpace(request.Generation) && !string.Equals(request.Generation, prepared.Generation, StringComparison.Ordinal))
        {
            return Errors.Stale("commit envelope generation does not match the prepared generation", "envelope-generation-mismatch");
        }
        if (!string.Equals(payload.RouteId ?? "", prepared.RouteId, StringComparison.Ordinal))
        {
            return Errors.Commit("commit routeId does not match the prepared route", "route-mismatch");
        }
        if (!string.Equals(payload.ConfigDigest ?? "", prepared.ConfigDigest, StringComparison.Ordinal))
        {
            return Errors.Commit("commit configDigest does not match the prepared configDigest", "config-digest-mismatch");
        }
        return null;
    }

    /// <summary>把 prepared 的外观写入 fake 外部状态文件；失败时只记录异常类型并返回 false。</summary>
    /// <param name="prepared">已校验通过的 prepared 快照。</param>
    /// <returns>写入成功时为 true。</returns>
    private bool TryWriteExternal(GenerationSnapshot prepared)
    {
        var external = new FakeExternalState
        {
            Surface = Options.Surface,
            Generation = prepared.Generation,
            RouteId = prepared.RouteId,
            ConfigDigest = prepared.ConfigDigest,
            ThemeId = prepared.ThemeId,
            ThemeVersion = prepared.ThemeVersion,
            WrittenBy = "fake-worker",
            WrittenAt = Time.NowIso(),
        };
        try
        {
            Store.Write(external);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("external", "failed to write fake external state during commit", ("error", ex.GetType().Name));
            return false;
        }
    }

    /// <summary>提交成功后置 Active，并组装“响应先、state Active 次、firstFrame 最后”的事件顺序。</summary>
    /// <param name="prepared">已 commit 的 prepared 快照。</param>
    /// <returns>commit 操作结果。</returns>
    private OperationOutcome CompleteCommit(GenerationSnapshot prepared)
    {
        var oldState = State.Label;
        State.MarkCommitted(prepared);

        var outcome = new OperationOutcome(WorkerReply.Success(WireMessageFactory.BuildCommitResult(prepared), prepared.Generation));
        // Required ordering on the wire: commit response, then state Active, then firstFrame.
        outcome.PostEvents.Add(new OutboundEvent(
            "state",
            WireMessageFactory.BuildStateEvent(WorkerStates.Active, oldState, prepared.Generation, prepared.RouteId, "commit"),
            prepared.Generation));
        AddFirstFrame(outcome, prepared);
        return outcome;
    }

    /// <summary>在非 first-frame 故障下追加 firstFrame 事件；first-frame 故障只记 warning 并抑制事件。</summary>
    /// <param name="outcome">commit 操作结果（PostEvents 已含 state Active）。</param>
    /// <param name="prepared">已 commit 的 prepared 快照。</param>
    private void AddFirstFrame(OperationOutcome outcome, GenerationSnapshot prepared)
    {
        if (Options.Fault != FakeFaults.FirstFrameHang)
        {
            outcome.PostEvents.Add(new OutboundEvent("firstFrame", WireMessageFactory.BuildFirstFrame(prepared), prepared.Generation));
            return;
        }
        Log.Warn("fault", "first-frame: commit succeeds and state becomes Active, but firstFrame is suppressed");
    }
}

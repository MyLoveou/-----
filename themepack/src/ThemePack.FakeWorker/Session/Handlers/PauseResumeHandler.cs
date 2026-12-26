using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>
/// 覆盖式 pause/resume：两者都把 effective 原因集合替换为 payload.reasons（去重）；
/// 仅当 envelope 带 generation 且与当前代不符时返回 E_IPC_STALE_GENERATION。
/// </summary>
internal sealed class PauseResumeHandler : OperationHandlerBase
{
    /// <summary>创建 pause/resume 处理器。</summary>
    /// <param name="options">worker 配置。</param>
    /// <param name="store">外部状态存储（本处理器不使用，仅为统一依赖）。</param>
    /// <param name="log">日志器。</param>
    /// <param name="state">共享状态机。</param>
    /// <param name="errors">错误对象工厂。</param>
    /// <param name="shutdownToken">shutdown 取消令牌。</param>
    public PauseResumeHandler(
        FakeWorkerOptions options,
        ExternalStateStore store,
        WorkerLog log,
        WorkerState state,
        WorkerErrorFactory errors,
        CancellationToken shutdownToken)
        : base(options, store, log, state, errors, shutdownToken)
    {
    }

    /// <summary>执行 pause 或 resume：覆盖暂停原因、推导状态，并在状态字面变化时于响应后发 state 事件。</summary>
    /// <param name="request">pause/resume 请求 envelope。</param>
    /// <param name="isPause">true 为 pause，false 为 resume；仅影响响应类型、resumed 语义与事件 reason。</param>
    /// <returns>操作结果。</returns>
    public OperationOutcome? ExecuteAsync(WireEnvelope request, bool isPause)
    {
        // Covering semantics (confirmed with the supervisor contract): BOTH pause and resume replace
        // the effective reason set with payload.reasons. resume([]) clears; resume([a]) keeps a.
        var payload = PayloadCodec.Decode<PausePayload>(request.Payload) ?? new PausePayload();
        var incoming = CollectReasons(payload);

        var current = State.Current;
        var envelopeGeneration = request.Generation ?? "";
        if (!string.IsNullOrWhiteSpace(envelopeGeneration) && current is not null && !string.Equals(envelopeGeneration, current.Generation, StringComparison.Ordinal))
        {
            return FailOutcome(Errors.PauseResumeStale("pause/resume generation does not match the current generation", "generation-mismatch"));
        }

        var oldState = State.Label;
        State.ReplacePausedReasons(incoming);
        var effectiveReasons = State.GetEffectiveReasons();
        var replyGeneration = current?.Generation ?? request.Generation;
        var reply = isPause
            ? WorkerReply.Success(WireMessageFactory.BuildPauseResult(effectiveReasons), replyGeneration)
            : WorkerReply.Success(WireMessageFactory.BuildResumeResult(effectiveReasons), replyGeneration);

        var outcome = new OperationOutcome(reply);
        if (!string.Equals(oldState, State.Label, StringComparison.Ordinal))
        {
            outcome.PostEvents.Add(new OutboundEvent(
                "state",
                WireMessageFactory.BuildStateEvent(State.Label, oldState, current?.Generation, current?.RouteId, isPause ? "pause" : "resume"),
                current?.Generation));
        }
        return outcome;
    }

    /// <summary>把 payload.reasons 收集为 ordinal 去重集合，忽略 null/空字符串原因。</summary>
    /// <param name="payload">已解码的 pause payload（reasons 可为 null）。</param>
    /// <returns>去重后的原因集合。</returns>
    private static HashSet<string> CollectReasons(PausePayload payload)
    {
        var incoming = new HashSet<string>(StringComparer.Ordinal);
        if (payload.Reasons is null) return incoming;
        foreach (var reason in payload.Reasons)
        {
            if (!string.IsNullOrEmpty(reason)) incoming.Add(reason);
        }
        return incoming;
    }
}

using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>
/// 处理 applyDelta：仅校验代/摘要并记录新 configDigest，不解释 pointer、不真正应用值。
/// 成功后先同步外部状态再更新内存中的 active/prepared 摘要。
/// </summary>
internal sealed class ApplyDeltaHandler : OperationHandlerBase
{
    /// <summary>创建 applyDelta 处理器。</summary>
    /// <param name="options">worker 配置。</param>
    /// <param name="store">外部状态存储。</param>
    /// <param name="log">日志器。</param>
    /// <param name="state">共享状态机。</param>
    /// <param name="errors">错误对象工厂。</param>
    /// <param name="shutdownToken">shutdown 取消令牌。</param>
    public ApplyDeltaHandler(
        FakeWorkerOptions options,
        ExternalStateStore store,
        WorkerLog log,
        WorkerState state,
        WorkerErrorFactory errors,
        CancellationToken shutdownToken)
        : base(options, store, log, state, errors, shutdownToken)
    {
    }

    /// <summary>执行 applyDelta；apply-delta 故障对两种变体都优先，rebuild 故障只在 rebuild=true 时生效。</summary>
    /// <param name="request">applyDelta 请求 envelope。</param>
    /// <returns>操作结果。</returns>
    public OperationOutcome? ExecuteAsync(WireEnvelope request)
    {
        // apply-delta fault wins for both in-place and rebuild variants; it takes precedence over validation.
        if (Options.Fault == FakeFaults.ApplyDelta)
        {
            return FailOutcome(FaultErrors.ApplyDelta(Options.Surface));
        }

        var payload = PayloadCodec.Decode<ApplyDeltaPayload>(request.Payload);
        if (payload is null) return FailOutcome(Errors.Delta("applyDelta payload is missing or invalid", "invalid-payload"));

        var rebuild = payload.Rebuild;
        if (rebuild && Options.Fault == FakeFaults.Rebuild)
        {
            return FailOutcome(FaultErrors.Rebuild(Options.Surface));
        }

        var current = State.Current;
        if (current is null)
        {
            return FailOutcome(rebuild
                ? Errors.Rebuild("applyDelta rebuild has no prepared or active generation", "no-active-or-prepared")
                : Errors.Delta("applyDelta has no prepared or active generation", "no-active-or-prepared"));
        }

        var validationError = Validate(request, payload, current, rebuild);
        if (validationError is not null) return FailOutcome(validationError);
        return Complete(current, payload.ConfigDigest, rebuild);
    }

    /// <summary>校验 generation（payload 缺失时回退 envelope）、configDigest 与 in-place 的 baseConfigDigest。</summary>
    /// <param name="request">applyDelta 请求 envelope。</param>
    /// <param name="payload">已解码的 applyDelta payload。</param>
    /// <param name="current">当前生效代快照。</param>
    /// <param name="rebuild">是否 rebuild 变体（rebuild 不要求 baseConfigDigest）。</param>
    /// <returns>首个校验错误或 null。</returns>
    private ErrorObject? Validate(WireEnvelope request, ApplyDeltaPayload payload, GenerationSnapshot current, bool rebuild)
    {
        var payloadGeneration = payload.Generation ?? "";
        var envelopeGeneration = request.Generation ?? "";
        if (string.IsNullOrWhiteSpace(payloadGeneration) && !string.IsNullOrWhiteSpace(envelopeGeneration))
        {
            payloadGeneration = envelopeGeneration;
        }
        if (string.IsNullOrWhiteSpace(payloadGeneration))
        {
            return Errors.Stale("applyDelta requires a generation", "missing-generation");
        }
        if (!string.IsNullOrWhiteSpace(envelopeGeneration) && !string.Equals(envelopeGeneration, payloadGeneration, StringComparison.Ordinal))
        {
            return Errors.Stale("applyDelta envelope generation does not match the payload generation", "envelope-generation-mismatch");
        }
        if (!string.Equals(payloadGeneration, current.Generation, StringComparison.Ordinal))
        {
            return Errors.Stale("applyDelta generation does not match the current generation", "generation-mismatch");
        }
        if (string.IsNullOrWhiteSpace(payload.ConfigDigest))
        {
            return rebuild
                ? Errors.Rebuild("applyDelta rebuild requires a non-empty configDigest", "missing-config-digest")
                : Errors.Delta("applyDelta requires a non-empty configDigest", "missing-config-digest");
        }
        if (rebuild) return null;
        if (string.IsNullOrWhiteSpace(payload.BaseConfigDigest))
        {
            return Errors.Delta("applyDelta in-place requires baseConfigDigest", "missing-base-config-digest");
        }
        if (!string.Equals(payload.BaseConfigDigest, current.ConfigDigest, StringComparison.Ordinal))
        {
            return Errors.Delta("baseConfigDigest does not match the current configDigest", "base-config-digest-mismatch");
        }
        return null;
    }

    /// <summary>先写外部状态（保留 generation/routeId/themeId，仅更新 digest 与时间），再更新内存摘要并组装成功响应。</summary>
    /// <param name="current">当前生效代快照。</param>
    /// <param name="newDigest">payload 提供的新 configDigest。</param>
    /// <param name="rebuild">是否 rebuild 变体（决定成功 payload 与失败错误码）。</param>
    /// <returns>成功或写外部失败的操作结果。</returns>
    private OperationOutcome? Complete(GenerationSnapshot current, string newDigest, bool rebuild)
    {
        var external = new FakeExternalState
        {
            Surface = Options.Surface,
            Generation = current.Generation,
            RouteId = current.RouteId,
            ConfigDigest = newDigest,
            ThemeId = current.ThemeId,
            ThemeVersion = current.ThemeVersion,
            WrittenBy = "fake-worker",
            WrittenAt = Time.NowIso(),
        };
        try
        {
            Store.Write(external);
        }
        catch (Exception ex)
        {
            Log.Error("external", "failed to update fake external state during applyDelta", ("error", ex.GetType().Name));
            return FailOutcome(rebuild
                ? Errors.Rebuild("failed to update fake external state", "external-write-failed")
                : Errors.Delta("failed to update fake external state", "external-write-failed"));
        }

        // The fake only records the new digest; it never interprets option pointers or applies real visuals.
        State.UpdateDigest(current.Generation, newDigest);
        Log.Info("applyDelta", rebuild ? "rebuild digest recorded" : "in-place delta digest recorded", ("generation", current.Generation), ("configDigest", newDigest));
        return rebuild
            ? new OperationOutcome(WorkerReply.Success(new ApplyDeltaRebuildResult { Rebuilt = true, ConfigDigest = newDigest }, current.Generation))
            : new OperationOutcome(WorkerReply.Success(new ApplyDeltaInPlaceResult { Applied = true, ConfigDigest = newDigest }, current.Generation));
    }
}

using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>处理 prepare：注入故障优先，随后校验入参并读取配置，成功时置 Ready 并在响应前发 state 事件。</summary>
internal sealed class PrepareHandler : OperationHandlerBase
{
    /// <summary>创建 prepare 处理器。</summary>
    /// <param name="options">worker 配置。</param>
    /// <param name="store">外部状态存储（本处理器不使用，仅为统一依赖）。</param>
    /// <param name="log">日志器。</param>
    /// <param name="state">共享状态机。</param>
    /// <param name="errors">错误对象工厂。</param>
    /// <param name="shutdownToken">shutdown 取消令牌。</param>
    public PrepareHandler(
        FakeWorkerOptions options,
        ExternalStateStore store,
        WorkerLog log,
        WorkerState state,
        WorkerErrorFactory errors,
        CancellationToken shutdownToken)
        : base(options, store, log, state, errors, shutdownToken)
    {
    }

    /// <summary>执行 prepare；故障 prepare/prepare-hang/stale-generation 先于入参校验，挂起时返回 null。</summary>
    /// <param name="request">prepare 请求 envelope。</param>
    /// <returns>操作结果；挂起故障时返回 null（不回复）。</returns>
    public async Task<OperationOutcome?> ExecuteAsync(WireEnvelope request)
    {
        // Method-level fault injection takes precedence over payload/state validation.
        if (Options.Fault == FakeFaults.Prepare)
        {
            return FailOutcome(FaultErrors.Prepare(Options.Surface));
        }
        if (Options.Fault == FakeFaults.PrepareHang)
        {
            Log.Warn("fault", "prepare-hang: suppressing reply for at least 60s (health/stop stay responsive)");
            await HangAsync().ConfigureAwait(false);
            return null;
        }
        if (Options.Fault == FakeFaults.StaleGeneration)
        {
            return FailOutcome(FaultErrors.StaleGeneration(Options.Surface));
        }
        return TryPrepare(request);
    }

    /// <summary>校验 envelope generation、payload 字段与 configuration 文件；全部通过后生成快照并应用状态迁移。</summary>
    /// <param name="request">prepare 请求 envelope。</param>
    /// <returns>成功或校验失败的操作结果。</returns>
    private OperationOutcome? TryPrepare(WireEnvelope request)
    {
        var payload = PayloadCodec.Decode<PreparePayload>(request.Payload);
        if (payload is null) return FailOutcome(Errors.Prepare("prepare payload is missing or invalid", "invalid-payload"));
        if (string.IsNullOrWhiteSpace(request.Generation)) return FailOutcome(Errors.Prepare("prepare requires a non-empty envelope generation", "missing-generation"));

        var payloadError = ValidatePayload(payload);
        if (payloadError is not null) return FailOutcome(payloadError);

        if (!ConfigReader.TryRead(payload.ConfigPath, out var config, out var reason) || config is null)
        {
            return FailOutcome(Errors.Prepare("prepare configPath must exist and contain a readable JSON object", reason));
        }
        return ApplyPrepare(BuildSnapshot(request, payload, config));
    }

    /// <summary>按原始顺序校验 mode/routeId/configDigest/configPath；返回 null 表示通过。</summary>
    /// <param name="payload">已解码的 prepare payload。</param>
    /// <returns>首个校验错误或 null。</returns>
    private ErrorObject? ValidatePayload(PreparePayload payload)
    {
        var mode = payload.Mode ?? "";
        if (mode.Length > 0 && !string.Equals(mode, "live", StringComparison.Ordinal))
        {
            return Errors.Prepare("unsupported prepare mode; this worker only supports live", "unsupported-mode");
        }
        if (string.IsNullOrWhiteSpace(payload.RouteId)) return Errors.Prepare("prepare routeId is required", "missing-route-id");
        if (string.IsNullOrWhiteSpace(payload.ConfigDigest)) return Errors.Prepare("prepare configDigest is required", "missing-config-digest");
        if (string.IsNullOrWhiteSpace(payload.ConfigPath)) return Errors.Prepare("prepare configPath is required", "missing-config-path");
        return null;
    }

    /// <summary>把 envelope generation、payload 字段与配置主题身份组装成新的代快照。</summary>
    /// <param name="request">prepare 请求 envelope（提供 generation）。</param>
    /// <param name="payload">已校验的 prepare payload。</param>
    /// <param name="config">从配置读出的主题身份。</param>
    /// <returns>新的代快照。</returns>
    private static GenerationSnapshot BuildSnapshot(WireEnvelope request, PreparePayload payload, ConfigSnapshot config) => new()
    {
        Generation = request.Generation!,
        RouteId = payload.RouteId,
        ConfigDigest = payload.ConfigDigest,
        ConfigPath = payload.ConfigPath,
        PresetId = payload.PresetId ?? "",
        PackRoot = payload.PackRoot ?? "",
        ThemeId = config.ThemeId,
        ThemeVersion = config.ThemeVersion,
    };

    /// <summary>把新快照置为 prepared/Ready，并在发生可见变化时于响应前追加 state Ready 事件。</summary>
    /// <param name="snapshot">新生成的代快照。</param>
    /// <returns>prepare 操作结果。</returns>
    private OperationOutcome ApplyPrepare(GenerationSnapshot snapshot)
    {
        var oldState = State.Label;
        var oldCurrent = State.Current;
        State.MarkPrepared(snapshot);

        var outcome = new OperationOutcome(WorkerReply.Success(WireMessageFactory.BuildPrepareResult(snapshot), snapshot.Generation));
        if (NeedsReadyEvent(oldState, oldCurrent, snapshot))
        {
            // state Ready is a process event; the terminal prepare response follows it.
            outcome.PreEvents.Add(new OutboundEvent(
                "state",
                WireMessageFactory.BuildStateEvent(WorkerStates.Ready, oldState, snapshot.Generation, snapshot.RouteId, "prepare-requested"),
                snapshot.Generation));
        }
        else
        {
            Log.Info("prepare", "idempotent prepare: state is already Ready for the same generation/route");
        }
        return outcome;
    }

    /// <summary>判断本次 prepare 是否需要发 state Ready：原状态/原生效代与新快照不同即需要。</summary>
    /// <param name="oldState">迁移前状态字面。</param>
    /// <param name="oldCurrent">迁移前生效代快照。</param>
    /// <param name="snapshot">新代快照。</param>
    /// <returns>需要发事件时为 true。</returns>
    private static bool NeedsReadyEvent(string oldState, GenerationSnapshot? oldCurrent, GenerationSnapshot snapshot)
        => !string.Equals(oldState, WorkerStates.Ready, StringComparison.Ordinal)
           || oldCurrent is null
           || !string.Equals(oldCurrent.Generation, snapshot.Generation, StringComparison.Ordinal)
           || !string.Equals(oldCurrent.RouteId, snapshot.RouteId, StringComparison.Ordinal);
}

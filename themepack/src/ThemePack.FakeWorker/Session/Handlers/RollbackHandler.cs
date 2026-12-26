using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>
/// 处理 rollback：restore 存在时按 restore 快照写外部状态并回到 Active；restore 为 null 时写 cleared 外部状态并回到 Idle。
/// </summary>
internal sealed class RollbackHandler : OperationHandlerBase
{
    /// <summary>创建 rollback 处理器。</summary>
    /// <param name="options">worker 配置。</param>
    /// <param name="store">外部状态存储。</param>
    /// <param name="log">日志器。</param>
    /// <param name="state">共享状态机。</param>
    /// <param name="errors">错误对象工厂。</param>
    /// <param name="shutdownToken">shutdown 取消令牌。</param>
    public RollbackHandler(
        FakeWorkerOptions options,
        ExternalStateStore store,
        WorkerLog log,
        WorkerState state,
        WorkerErrorFactory errors,
        CancellationToken shutdownToken)
        : base(options, store, log, state, errors, shutdownToken)
    {
    }

    /// <summary>执行 rollback；rollback 故障优先于 payload 解码，restore 缺失/为 null 走 cleared 分支。</summary>
    /// <param name="request">rollback 请求 envelope。</param>
    /// <returns>操作结果。</returns>
    public OperationOutcome? ExecuteAsync(WireEnvelope request)
    {
        if (Options.Fault == FakeFaults.Rollback)
        {
            return FailOutcome(FaultErrors.Rollback(Options.Surface));
        }
        var payload = PayloadCodec.Decode<RollbackPayload>(request.Payload);
        if (payload is null) return FailOutcome(Errors.Rollback("rollback payload is missing or invalid", "invalid-payload"));
        return payload.Restore is { } restore ? Restore(restore) : Clear();
    }

    /// <summary>restore 分支：读取 restore 配置（若可读）、写外部状态、重建并同时设置 active/prepared，回到 Active。</summary>
    /// <param name="restore">restore 快照。</param>
    /// <returns>成功或写外部失败的操作结果。</returns>
    private OperationOutcome? Restore(RollbackRestore restore)
    {
        var oldState = State.Label;
        var oldCurrent = State.Current;
        var restoreGeneration = string.IsNullOrWhiteSpace(restore.Generation) ? null : restore.Generation;
        var configPath = restore.ConfigPath ?? "";

        // themeId/themeVersion are unknown for a restore unless the restored config is readable.
        var restoredConfig = TryReadRestoredConfig(configPath);
        if (!TryWriteRestoreExternal(restore, restoreGeneration, restoredConfig))
        {
            return FailOutcome(Errors.Rollback("failed to write fake external state", "external-write-failed"));
        }

        var snapshot = BuildRestoredSnapshot(restore, restoreGeneration, configPath, restoredConfig);
        State.MarkRestored(snapshot);

        var reply = WorkerReply.SuccessElement(RawJson.RollbackResult(restoreGeneration, visible: true), restoreGeneration, generationSet: true);
        var outcome = new OperationOutcome(reply);
        if (NeedsActiveEvent(oldState, oldCurrent, snapshot))
        {
            outcome.PostEvents.Add(new OutboundEvent(
                "state",
                WireMessageFactory.BuildStateEvent(WorkerStates.Active, oldState, snapshot.Generation, snapshot.RouteId, "rollback"),
                snapshot.Generation));
        }
        return outcome;
    }

    /// <summary>restore:null 分支：写 cleared 外部状态（显式 null），清空 prepared/active 并回到 Idle。</summary>
    /// <returns>成功或写外部失败的操作结果。</returns>
    private OperationOutcome? Clear()
    {
        var oldState = State.Label;
        var oldCurrent = State.Current;
        try
        {
            Store.WriteCleared(Time.NowIso());
        }
        catch (Exception ex)
        {
            Log.Error("external", "failed to write cleared fake external state during rollback", ("error", ex.GetType().Name));
            return FailOutcome(Errors.Rollback("failed to write cleared fake external state", "external-write-failed"));
        }

        State.MarkCleared();
        var reply = WorkerReply.SuccessElement(RawJson.RollbackResult(null, visible: false), generation: null, generationSet: true);
        var outcome = new OperationOutcome(reply);
        if (!string.Equals(oldState, WorkerStates.Idle, StringComparison.Ordinal) || oldCurrent is not null)
        {
            outcome.PostEvents.Add(new OutboundEvent(
                "state",
                WireMessageFactory.BuildStateEvent(WorkerStates.Idle, oldState, null, null, "rollback"),
                null));
        }
        return outcome;
    }

    /// <summary>尝试读取 restore 配置以取得 themeId/themeVersion；路径为空或不可读时返回 null。</summary>
    /// <param name="configPath">restore 快照中的 configPath。</param>
    /// <returns>配置主题身份快照或 null。</returns>
    private static ConfigSnapshot? TryReadRestoredConfig(string configPath)
    {
        if (string.IsNullOrWhiteSpace(configPath)) return null;
        return ConfigReader.TryRead(configPath, out var read, out _) ? read : null;
    }

    /// <summary>按 restore 快照写入 fake 外部状态；失败时只记录异常类型并返回 false。</summary>
    /// <param name="restore">restore 快照。</param>
    /// <param name="restoreGeneration">规范化后的 restore generation（空白视为 null）。</param>
    /// <param name="restoredConfig">从 restore 配置读出的主题身份，可为 null。</param>
    /// <returns>写入成功时为 true。</returns>
    private bool TryWriteRestoreExternal(RollbackRestore restore, string? restoreGeneration, ConfigSnapshot? restoredConfig)
    {
        var external = new FakeExternalState
        {
            Surface = Options.Surface,
            Generation = restoreGeneration ?? "",
            RouteId = restore.RouteId ?? "",
            ConfigDigest = restore.ConfigDigest ?? "",
            ThemeId = restoredConfig?.ThemeId ?? "",
            ThemeVersion = restoredConfig?.ThemeVersion ?? "",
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
            Log.Error("external", "failed to write fake external state during rollback", ("error", ex.GetType().Name));
            return false;
        }
    }

    /// <summary>由 restore 快照构建新的代快照（active 与 prepared 共用其来源）。</summary>
    /// <param name="restore">restore 快照。</param>
    /// <param name="restoreGeneration">规范化后的 restore generation（空白视为 null）。</param>
    /// <param name="configPath">restore 配置路径。</param>
    /// <param name="restoredConfig">从 restore 配置读出的主题身份，可为 null。</param>
    /// <returns>新的代快照。</returns>
    private static GenerationSnapshot BuildRestoredSnapshot(
        RollbackRestore restore,
        string? restoreGeneration,
        string configPath,
        ConfigSnapshot? restoredConfig) => new()
    {
        Generation = restoreGeneration ?? "",
        RouteId = restore.RouteId ?? "",
        ConfigDigest = restore.ConfigDigest ?? "",
        ConfigPath = configPath,
        ThemeId = restoredConfig?.ThemeId ?? "",
        ThemeVersion = restoredConfig?.ThemeVersion ?? "",
    };

    /// <summary>判断 rollback restore 是否需要发 state Active：原状态/原生效代与恢复快照不同即需要。</summary>
    /// <param name="oldState">迁移前状态字面。</param>
    /// <param name="oldCurrent">迁移前生效代快照。</param>
    /// <param name="snapshot">恢复后的代快照。</param>
    /// <returns>需要发事件时为 true。</returns>
    private static bool NeedsActiveEvent(string oldState, GenerationSnapshot? oldCurrent, GenerationSnapshot snapshot)
        => !string.Equals(oldState, WorkerStates.Active, StringComparison.Ordinal)
           || oldCurrent is null
           || !string.Equals(oldCurrent.Generation, snapshot.Generation, StringComparison.Ordinal)
           || !string.Equals(oldCurrent.RouteId, snapshot.RouteId, StringComparison.Ordinal);
}

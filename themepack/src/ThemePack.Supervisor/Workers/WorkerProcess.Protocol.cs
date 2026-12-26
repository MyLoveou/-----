using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>WorkerProcess 的业务协议阶段：prepare、commit、firstFrame 等待、rollback、applyDelta、pause 与 resume。</summary>
public sealed partial class WorkerProcess
{
    /// <summary>向 Worker 发送 prepare 请求并更新代际、配置摘要与 Ready 状态；IPC 超时映射为 WorkerPrepareTimeout。</summary>
    /// <param name="plan">要准备的 Worker 计划，提供路由、预设、包根目录与配置摘要。</param>
    /// <param name="correlationId">事务关联 ID。</param>
    /// <param name="ct">取消令牌。</param>
    public async Task PrepareAsync(WorkerPlan plan, string correlationId, CancellationToken ct = default)
    {
        try
        {
            await RequestAsync("prepare", new PreparePayload
            {
                Mode = "live",
                RouteId = plan.RouteId,
                PresetId = plan.PresetId,
                PackRoot = plan.PackRoot,
                ConfigPath = plan.ConfigPath,
                ConfigDigest = plan.ConfigDigest,
                Assets = new(),
            }, correlationId, plan.Generation, _options.PrepareTimeout, ct);
            Generation = plan.Generation;
            ConfigDigest = plan.ConfigDigest;
            State = "Ready";
        }
        catch (ThemePackException ex) when (ex.Error.Code == ErrorCodes.IpcTimeout)
        {
            throw new ThemePackException(ErrorCodes.WorkerPrepareTimeout, ex.Message, "prepare", Surface, false,
                new() { ["timeoutMs"] = (int)_options.PrepareTimeout.TotalMilliseconds });
        }
    }

    /// <summary>向 Worker 发送 commit 请求并更新代际、配置摘要与 Active 状态；IPC 超时映射为 WorkerCommitFailed。</summary>
    /// <param name="generation">要提交的配置代际。</param>
    /// <param name="routeId">渲染路由标识。</param>
    /// <param name="configDigest">已准备配置的摘要。</param>
    /// <param name="correlationId">事务关联 ID。</param>
    /// <param name="ct">取消令牌。</param>
    public async Task CommitAsync(string generation, string routeId, string configDigest, string correlationId, CancellationToken ct = default)
    {
        try
        {
            await RequestAsync("commit", new CommitPayload { Generation = generation, RouteId = routeId, ConfigDigest = configDigest },
                correlationId, generation, _options.CommitTimeout, ct);
            Generation = generation;
            ConfigDigest = configDigest;
            State = "Active";
        }
        catch (ThemePackException ex) when (ex.Error.Code == ErrorCodes.IpcTimeout)
        {
            throw new ThemePackException(ErrorCodes.WorkerCommitFailed, ex.Message, "apply", Surface, false,
                new() { ["timeoutMs"] = (int)_options.CommitTimeout.TotalMilliseconds });
        }
    }

    /// <summary>等待指定代际的 firstFrame 事件；期间持续轮询，超时或 Worker 退出时抛出对应错误。</summary>
    /// <param name="generation">等待首帧的配置代际。</param>
    /// <param name="ct">取消令牌。</param>
    public async Task WaitForFirstFrameAsync(string generation, CancellationToken ct = default)
    {
        if (_firstFrames.TryGetValue(generation, out _)) return;
        var delay = Task.Delay(_options.FirstFrameTimeout, ct);
        var exitTask = _processExitTcs?.Task ?? Task.CompletedTask;
        while (true)
        {
            if (_firstFrames.ContainsKey(generation)) return;
            if (exitTask.IsCompleted)
                throw new ThemePackException(ErrorCodes.WorkerCrashed, "worker exited before first frame", "first-frame", Surface);
            var finished = await Task.WhenAny(delay, exitTask, Task.Delay(25, ct));
            if (finished == delay)
                throw new ThemePackException(ErrorCodes.WorkerFirstFrameTimeout, $"firstFrame timeout after {_options.FirstFrameTimeout.TotalMilliseconds:0}ms", "first-frame", Surface);
            if (finished == exitTask) continue;
            if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
        }
    }

    /// <summary>向 Worker 发送 rollback 请求，按 payload 中的代际回滚；等待时间沿用提交超时。</summary>
    /// <param name="payload">回滚负载，包含目标代际与可选的恢复配置。</param>
    /// <param name="correlationId">事务关联 ID。</param>
    /// <param name="ct">取消令牌。</param>
    public async Task RollbackAsync(RollbackPayload payload, string correlationId, CancellationToken ct = default)
    {
        await RequestAsync("rollback", payload, correlationId, payload.Generation, _options.CommitTimeout, ct);
    }

    /// <summary>向 Worker 发送 applyDelta 请求以增量应用配置，并在成功后更新记录的配置摘要。</summary>
    /// <param name="payload">增量变更负载，包含代际、新摘要与变更列表。</param>
    /// <param name="opId">实时变更操作 ID；当前协议由调用方在负载中携带，此处仅保留签名。</param>
    /// <param name="correlationId">事务关联 ID。</param>
    /// <param name="ct">取消令牌。</param>
    public async Task ApplyDeltaAsync(ApplyDeltaPayload payload, string opId, string correlationId, CancellationToken ct = default)
    {
        await RequestAsync("applyDelta", payload, correlationId, payload.Generation, _options.PrepareTimeout, ct);
        ConfigDigest = payload.ConfigDigest;
    }

    /// <summary>向 Worker 发送 pause 请求，携带暂停原因列表。</summary>
    /// <param name="reasons">暂停原因列表。</param>
    /// <param name="correlationId">系统关联 ID。</param>
    /// <param name="ct">取消令牌。</param>
    public async Task PauseAsync(List<string> reasons, string correlationId, CancellationToken ct = default)
        => await RequestAsync("pause", new PausePayload { Reasons = reasons }, correlationId, Generation, _options.RequestTimeout, ct);

    /// <summary>向 Worker 发送 resume 请求，携带恢复原因列表。</summary>
    /// <param name="reasons">恢复原因列表。</param>
    /// <param name="correlationId">系统关联 ID。</param>
    /// <param name="ct">取消令牌。</param>
    public async Task ResumeAsync(List<string> reasons, string correlationId, CancellationToken ct = default)
        => await RequestAsync("resume", new PausePayload { Reasons = reasons }, correlationId, Generation, _options.RequestTimeout, ct);
}

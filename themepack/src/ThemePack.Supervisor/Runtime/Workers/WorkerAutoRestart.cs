using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>工作进程崩溃监控与自动重启：检测死亡进程、按退避策略重试拉起，耗尽后进入安全模式。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>单个工作进程自动重启的最大尝试次数。</summary>
    private const int AutoRestartMaxAttempts = 3;

    /// <summary>自动重启的基础退避时长，按尝试次数线性增长。</summary>
    private static readonly TimeSpan AutoRestartBackoff = TimeSpan.FromMilliseconds(120);

    /// <summary>周期检查活动工作进程存活状态，并在写闸门内逐个尝试自动重启。</summary>
    /// <param name="ct">监控循环的取消令牌。</param>
    private async Task MonitorLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(150, ct); } catch (OperationCanceledException) { break; }
            if (_stopping || !_started) continue;
            if (!_gate.Wait(0)) continue;
            try
            {
                if (_stopping || !_started || _active is not { Enabled: true }) continue;
                var dead = SnapshotWorkers().Where(w => !w.IsAlive && !w.IsStopping).ToList();
                foreach (var w in dead)
                {
                    if (ct.IsCancellationRequested || _stopping) break;
                    if (_restartSuppressed.Contains(w.WorkerId)) continue;
                    await RestartWorkerWithRetryAsync(w, ct);
                }
            }
            catch (Exception ex)
            {
                _store.Log.Write("worker.monitor.error", new { error = ex.Message });
            }
            finally
            {
                _gate.Release();
            }
        }
    }

    /// <summary>对指定工作进程执行自动重启：记录尝试、按退避重试，所有尝试失败后进入耗尽处理。</summary>
    /// <param name="old">被判定为死亡的旧工作进程。</param>
    /// <param name="ct">重启流程的取消令牌。</param>
    private async Task RestartWorkerWithRetryAsync(WorkerProcess old, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= AutoRestartMaxAttempts; attempt++)
        {
            if (_stopping || ct.IsCancellationRequested) return;
            _store.Log.Write("worker.auto-restart.attempt", new { surface = old.Surface, attempt, oldPid = old.Pid, oldWorkerId = old.WorkerId });
            var outcome = await TryRestartWorkerAsync(old, attempt, ct);
            if (outcome != false) return;
            if (attempt < AutoRestartMaxAttempts)
            {
                try { await Task.Delay(AutoRestartBackoff * attempt, ct); } catch { return; }
            }
        }
        await ExhaustAutoRestartAsync(old);
    }

    /// <summary>尝试为旧的死亡工作进程拉起一个新替代进程：成功时换入列表并释放旧进程，失败时记录失败日志。</summary>
    /// <param name="old">被判定为死亡的旧工作进程。</param>
    /// <param name="attempt">当前尝试序号（从 1 开始）。</param>
    /// <param name="ct">重启流程的取消令牌。</param>
    /// <returns>成功返回 true；失败返回 false；活动状态已不存在时返回 null 以终止整个重试流程。</returns>
    private async Task<bool?> TryRestartWorkerAsync(WorkerProcess old, int attempt, CancellationToken ct)
    {
        if (_active == null) return null;
        try
        {
            var theme = S0Themes.FindByThemeId(_active.ThemeId) ?? throw Fail(ErrorCodes.ApplyValidationFailed, "active theme missing", "apply");
            var profile = _store.LoadProfile(_active.ThemeId, _active.ProfileId) ?? throw Fail(ErrorCodes.ApplyValidationFailed, "active profile missing", "apply");
            var tag = "restart-" + Ids.NewNonce()[..8];
            var (_, plans) = BuildBindingsAndPlans(theme, profile, tag);
            var plan = plans.Single(p => p.Surface == old.Surface);
            var replacement = await StartReplacementWorkerAsync(plan, tag, ct);
            ReplaceWorker(old.WorkerId, replacement);
            _store.Log.Write("worker.auto-restarted", new
            {
                surface = old.Surface, attempt, oldPid = old.Pid, newPid = replacement.Pid,
                workerId = replacement.WorkerId, bootId = replacement.BootId, generation = replacement.Generation,
            });
            try { await old.DisposeAsync(); } catch { }
            return true;
        }
        catch (Exception ex)
        {
            _store.Log.Write("worker.auto-restart.failed", new { surface = old.Surface, attempt, error = ex.Message, code = (ex as ThemePackException)?.Error.Code });
            return false;
        }
    }

    /// <summary>启动单个替代工作进程并完成准备、提交与首帧健康校验；任一步失败时停止候选进程并重新抛出。</summary>
    /// <param name="plan">替代工作进程的启动计划。</param>
    /// <param name="tag">重启标签，用于日志文件名。</param>
    /// <param name="ct">重启流程的取消令牌。</param>
    private async Task<WorkerProcess> StartReplacementWorkerAsync(WorkerPlan plan, string tag, CancellationToken ct)
    {
        List<WorkerProcess>? candidates = null;
        try
        {
            candidates = await StartWorkersAsync(new List<WorkerPlan> { plan }, tag, ct);
            await PrepareWorkersAsync(candidates, tag, ct);
            await CommitAndCheckWorkersAsync(candidates, tag, ct);
            return candidates[0];
        }
        catch
        {
            if (candidates != null) { try { await StopWorkersAsync(candidates); } catch { } }
            throw;
        }
    }

    /// <summary>用新进程替换活动列表中指定旧工作进程；旧进程不在列表时把新进程追加到末尾。</summary>
    /// <param name="oldWorkerId">被替换的旧工作进程 ID。</param>
    /// <param name="replacement">替代工作进程。</param>
    private void ReplaceWorker(string oldWorkerId, WorkerProcess replacement)
    {
        lock (_workersLock)
        {
            var idx = _workers.FindIndex(x => x.WorkerId == oldWorkerId);
            if (idx >= 0) _workers[idx] = replacement;
            else _workers.Add(replacement);
        }
    }

    /// <summary>自动重启耗尽后抑制该进程继续重试，标记活动状态为安全模式并记录耗尽日志。</summary>
    /// <param name="old">自动重启耗尽的旧工作进程。</param>
    private Task ExhaustAutoRestartAsync(WorkerProcess old)
    {
        _restartSuppressed.Add(old.WorkerId);
        if (_active != null)
        {
            MarkActiveSafeMode();
            _store.Log.Write("state.safe-mode", new { reason = "worker-auto-restart-exhausted", surface = old.Surface });
        }
        _store.Log.Write("worker.auto-restart.exhausted", new
        {
            surface = old.Surface, oldPid = old.Pid, attempts = AutoRestartMaxAttempts, errorCode = ErrorCodes.WorkerAutoRestartExhausted,
        });
        return Task.CompletedTask;
    }
}

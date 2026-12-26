using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>工作进程的启动、准备、提交校验、停止与替换等基础操作。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>最近一次被替换下来的旧工作进程集合，供提交后停止旧进程使用。</summary>
    private List<WorkerProcess>? _oldWorkersForStop;

    /// <summary>按计划逐个启动工作进程并挂接日志事件；任一失败时停止已启动的进程并重新抛出。</summary>
    /// <param name="plans">待启动的工作进程计划列表。</param>
    /// <param name="txId">事务 ID 或启动标签，用于日志与事件关联。</param>
    /// <param name="ct">启动期间的取消令牌。</param>
    private async Task<List<WorkerProcess>> StartWorkersAsync(List<WorkerPlan> plans, string txId, CancellationToken ct)
    {
        var workers = new List<WorkerProcess>();
        try
        {
            foreach (var plan in plans)
            {
                var w = new WorkerProcess(_options, plan);
                w.EventSink = (evt, data) => _store.Log.Write(evt, new { workerId = w.WorkerId, surface = w.Surface, txId, data }, txId);
                workers.Add(w);
                _store.Log.Write("worker.spawning", new { surface = w.Surface, plan.ProviderId, plan.Generation, plan.Fault }, txId);
                await w.StartAsync(ct);
                _store.Log.Write("worker.started", new { workerId = w.WorkerId, surface = w.Surface, pid = w.Pid, txId }, txId);
            }
            return workers;
        }
        catch
        {
            await StopWorkersAsync(workers);
            throw;
        }
    }

    /// <summary>逐个对工作进程执行 describe 与 prepare，并记录已准备日志。</summary>
    /// <param name="workers">已启动的工作进程列表。</param>
    /// <param name="txId">事务 ID 或启动标签。</param>
    /// <param name="ct">准备期间的取消令牌。</param>
    private async Task PrepareWorkersAsync(List<WorkerProcess> workers, string txId, CancellationToken ct)
    {
        foreach (var w in workers)
        {
            await w.DescribeAsync(txId, ct);
            await w.PrepareAsync(w.Plan, txId, ct);
            _store.Log.Write("worker.prepared", new { workerId = w.WorkerId, surface = w.Surface, generation = w.Generation, configDigest = w.ConfigDigest, txId }, txId);
        }
    }

    /// <summary>提交所有工作进程，等待首帧并逐个执行健康检查；任一步失败即抛出。</summary>
    /// <param name="workers">已准备的工作进程列表。</param>
    /// <param name="txId">事务 ID 或启动标签。</param>
    /// <param name="ct">提交与校验期间的取消令牌。</param>
    private async Task CommitAndCheckWorkersAsync(List<WorkerProcess> workers, string txId, CancellationToken ct)
    {
        foreach (var w in workers)
        {
            _store.Log.Write("worker.commit.sending", new { workerId = w.WorkerId, surface = w.Surface, txId }, txId);
            await w.CommitAsync(w.Plan.Generation, w.Plan.RouteId, w.Plan.ConfigDigest, txId, ct);
        }
        foreach (var w in workers)
        {
            await w.WaitForFirstFrameAsync(w.Plan.Generation, ct);
            _store.Log.Write("worker.first-frame", new { workerId = w.WorkerId, surface = w.Surface, txId }, txId);
        }
        foreach (var w in workers)
        {
            var h = await w.HealthAsync("sys-health-" + txId + "-" + w.Surface, ct);
            if (h == null || h.Status != "healthy")
                throw new ThemePackException(ErrorCodes.ApplyHealthFailed, $"worker health check failed for {w.Surface}", "apply", w.Surface);
        }
    }

    /// <summary>尽力停止并释放给定的工作进程，单个进程的失败不影响其余进程清理。</summary>
    /// <param name="workers">待停止的工作进程集合。</param>
    private async Task StopWorkersAsync(IEnumerable<WorkerProcess> workers)
    {
        foreach (var w in workers)
        {
            try { await w.StopAsync(); } catch { }
            try { await w.DisposeAsync(); } catch { }
        }
    }

    /// <summary>停止所有活动工作进程并清空当前工作进程列表。</summary>
    private async Task StopAllLiveWorkersAsync()
    {
        await StopWorkersAsync(SnapshotWorkers());
        lock (_workersLock) _workers.Clear();
    }

    /// <summary>记录被替换下来的旧工作进程集合，并把活动进程列表替换为新进程集合。</summary>
    /// <param name="newWorkers">替换后的新工作进程列表。</param>
    private void ReplaceWorkers(List<WorkerProcess> newWorkers)
    {
        lock (_workersLock)
        {
            _oldWorkersForStop = new List<WorkerProcess>(_workers);
            _workers.Clear();
            _workers.AddRange(newWorkers);
        }
    }

    /// <summary>返回最近一次被替换下来的旧工作进程快照；尚未替换时返回空列表。</summary>
    private List<WorkerProcess> TakePreviousWorkersSnapshotAndClearForStop()
        => _oldWorkersForStop ?? new List<WorkerProcess>();
}

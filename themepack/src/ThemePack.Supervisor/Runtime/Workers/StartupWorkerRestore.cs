using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>启动时将持久化的活动状态重建为真实运行的工作进程集合。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>按持久化活动状态重新解析档案与计划，启动、准备并提交全部工作进程，最后替换活动进程集合。</summary>
    /// <param name="ct">启动工作进程的取消令牌。</param>
    private async Task StartLiveWorkersAsync(CancellationToken ct)
    {
        var active = _active!;
        var theme = S0Themes.FindByThemeId(active.ThemeId) ?? throw Fail(ErrorCodes.ApplyValidationFailed, "active theme missing from S0 catalog", "apply");
        var profile = _store.LoadProfile(active.ThemeId, active.ProfileId) ?? throw Fail(ErrorCodes.ApplyValidationFailed, "active profile missing", "apply");
        var tag = "startup-" + Ids.NewNonce()[..8];
        var (_, plans) = BuildBindingsAndPlans(theme, profile, tag);
        var workers = await StartWorkersAsync(plans, tag, ct);
        try
        {
            await PrepareWorkersAsync(workers, tag, ct);
            await CommitAndCheckWorkersAsync(workers, tag, ct);
        }
        catch
        {
            await StopWorkersAsync(workers);
            throw;
        }
        lock (_workersLock)
        {
            _workers.Clear();
            _workers.AddRange(workers);
        }
        _store.Log.Write("workers.restored", new
        {
            activeGeneration = active.Generation,
            count = workers.Count,
            pids = workers.Select(w => w.Pid).ToArray(),
        });
    }
}

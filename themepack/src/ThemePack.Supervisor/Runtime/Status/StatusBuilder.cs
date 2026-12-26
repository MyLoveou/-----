using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>status.get 控制响应的状态快照构建。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>汇总监督器、活动/上一版本/基线状态、档案、外部摘要与工作进程信息为状态对象。</summary>
    private object BuildStatus()
    {
        var workers = SnapshotWorkers();
        var profile = _active != null ? _store.LoadProfile(_active.ThemeId, _active.ProfileId) : null;
        return new
        {
            sessionId = _options.SessionId,
            supervisorPid = SupervisorPid,
            supervisorVersion = _options.SupervisorVersion,
            dataRoot = _store.DataRoot,
            active = _active,
            previous = _previous,
            profile,
            baselineCaptured = _baseline != null,
            baseline = _baseline == null ? null : new
            {
                _baseline.BaselineId,
                _baseline.CapturedAt,
                _baseline.CaptureComplete,
                _baseline.ExternalDigest,
                snapshotCount = _baseline.ExternalSnapshots.Count,
                gaps = _baseline.Gaps,
            },
            externalDigest = _store.CurrentExternalDigest(),
            workers = workers.Select(w => new
            {
                w.WorkerId, w.Surface, w.State, w.Generation, w.ConfigDigest, w.Pid, w.LastError, w.LastHealthStatus,
            }),
            workerCount = workers.Count,
            builtAt = Time.NowIso(),
        };
    }
}

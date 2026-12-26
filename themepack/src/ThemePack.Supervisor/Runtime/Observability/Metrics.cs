using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>运行指标采集与调试快照输出。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>采样监督器与所有活动工作进程的进程指标，写入 CSV 并记录采样日志。</summary>
    /// <param name="label">指标行的可选标签，用于区分采样时机。</param>
    public void CaptureMetrics(string? label = null)
    {
        var rows = new List<ProcessMetric>();
        var sup = ProcessMetrics.Sample(SupervisorPid, "supervisor", null, null, "supervisor");
        if (sup != null) rows.Add(sup);
        foreach (var w in SnapshotWorkers())
        {
            var m = ProcessMetrics.Sample(w.Pid, "worker", w.Surface, w.Generation, label);
            if (m != null) rows.Add(m);
        }
        ProcessMetrics.WriteCsv(_store.MetricsPath, rows);
        _store.Log.Write("metrics.sampled", new { rows = rows.Select(r => new { r.Name, r.Pid, r.Surface, r.CpuTotalMs, r.WorkingSetBytes, r.PrivateBytes, r.Handles, r.Threads }), label });
    }

    /// <summary>把数据根、控制管道、活动/上一版本/基线标记与工作进程摘要序列化为 JSON。</summary>
    public string SnapshotToJson() => TpJson.Serialize(new
    {
        dataRoot = _store.DataRoot,
        controlPipe = _controlPipeName,
        active = _active,
        previous = _previous,
        baselineCaptured = _baseline != null,
        workers = SnapshotWorkers().Select(w => new { w.WorkerId, w.BootId, w.Surface, w.State, w.Generation, w.ConfigDigest, w.Pid, w.LastError }),
    });
}

using System.Diagnostics;
using ThemePack.Core;
using ThemePack.Supervisor;

namespace ThemePack.S0Harness;

/// <summary>故障注入场景：A 已生效时让 B 的 widgets worker 首帧挂起，验证报错、A 保留、外部状态恢复与证据输出。</summary>
public static class FailureScenario
{
    /// <summary>在独立故障数据根上注入首帧故障，记录步骤与检查，并复制日志和指标证据。</summary>
    public static async Task RunAsync(HarnessPaths paths, CheckRecorder recorder)
    {
        await using var scope = await RuntimeScope.StartAsync(paths.FaultRoot);
        var sup = scope.Runtime;
        await sup.ApplyAsync(S0Themes.A.ThemeId);
        sup.Options.Faults[$"widgets@{S0Themes.B.Generation}"] = FakeFaults.FirstFrameHang;
        var stopwatch = Stopwatch.StartNew();
        ThemePackException? fault = null;
        try { await sup.ApplyAsync(S0Themes.B.ThemeId); }
        catch (ThemePackException ex) { fault = ex; }
        recorder.AddStep(new { step = "fault.first-frame.apply.B", ms = Math.Round(stopwatch.Elapsed.TotalMilliseconds, 1), error = fault?.Error.Code });
        CheckFaultOutcome(paths.FaultRoot, sup, fault, recorder);
        EvidenceCopier.CopyLog(sup, paths.OutDir, "supervisor-fault-firstframe.log");
        EvidenceCopier.CopyMetrics(sup, paths.OutDir, "after-firstframe-fault", "metrics-after-firstframe-fault.csv");
    }

    /// <summary>断言首帧故障被正确报告，A 仍生效、B 未成为 Previous、B 的 Profile 未提交、外部状态恢复为 A 且 A 仍有 2 个 worker。</summary>
    private static void CheckFaultOutcome(string faultRoot, SupervisorRuntime sup, ThemePackException? fault, CheckRecorder recorder)
    {
        recorder.Check("firstFrame fault is reported", fault?.Error.Code == ErrorCodes.WorkerFirstFrameTimeout);
        recorder.Check("A remains active after B firstFrame failure", sup.Active?.Generation == S0Themes.A.Generation);
        recorder.Check("failed B is not previous", sup.Previous == null);
        recorder.Check("external wallpaper restored to A", SharedFile.ReadAllText(ScopePaths.External(faultRoot, Surfaces.Wallpaper)).Contains(S0Themes.A.Generation));
        recorder.Check("external widgets restored to A", SharedFile.ReadAllText(ScopePaths.External(faultRoot, Surfaces.Widgets)).Contains(S0Themes.A.Generation));
        recorder.Check("A still has two live workers", sup.SnapshotWorkers().Count == 2);
        recorder.Check("B profile was not committed", !File.Exists(ScopePaths.Profile(faultRoot, S0Themes.B.ThemeId)));
    }
}

using System.Diagnostics;
using System.Text.Json;
using ThemePack.Core;
using ThemePack.Supervisor;

namespace ThemePack.S0Harness;

/// <summary>主流程场景：通过控制管道鉴权、首次应用 A、切换 B、回滚、停用/启用、在线 Profile 修改、worker 自动重启，并拷贝证据。</summary>
public sealed class HappyPathScenario
{
    /// <summary>证据输出路径集合。</summary>
    private readonly HarnessPaths _paths;

    /// <summary>检查与步骤记录器。</summary>
    private readonly CheckRecorder _recorder;

    /// <summary>被测的 Supervisor 运行时。</summary>
    private readonly SupervisorRuntime _sup;

    /// <summary>已认证的控制管道客户端。</summary>
    private readonly ControlClient _client;

    /// <summary>保存路径、记录器、运行时与客户端。</summary>
    private HappyPathScenario(HarnessPaths paths, CheckRecorder recorder, SupervisorRuntime sup, ControlClient client)
    {
        _paths = paths;
        _recorder = recorder;
        _sup = sup;
        _client = client;
    }

    /// <summary>启动主流程作用域，验证错误令牌被拒绝后连接正式客户端并执行全部步骤。</summary>
    public static async Task RunAsync(HarnessPaths paths, CheckRecorder recorder)
    {
        await using var scope = await RuntimeScope.StartAsync(paths.DataRoot);
        var sup = scope.Runtime;
        await CheckWrongTokenRejectedAsync(sup, recorder);
        await using var client = await ControlClient.ConnectAsync(sup.ControlPipeName, sup.ControlToken);
        var scenario = new HappyPathScenario(paths, recorder, sup, client);
        await scenario.RunAllStepsAsync();
    }

    /// <summary>验证错误令牌被拒绝，且拒绝后日志不含控制令牌与管道名。</summary>
    private static async Task CheckWrongTokenRejectedAsync(SupervisorRuntime sup, CheckRecorder recorder)
    {
        var wrongRejected = false;
        try
        {
            await using var wrong = await ControlClient.ConnectAsync(sup.ControlPipeName, "wrong-token");
        }
        catch (ThemePackException ex) when (ex.Error.Code == ErrorCodes.ControlUnauthorized)
        {
            wrongRejected = true;
        }
        recorder.Check("control rejects wrong token", wrongRejected);
        var logBefore = SharedFile.ReadAllText(sup.SupervisorLogPath);
        recorder.Check("token not in log after rejected auth", !logBefore.Contains(sup.ControlToken));
        recorder.Check("pipe name not in log after rejected auth", !logBefore.Contains(sup.ControlPipeName));
    }

    /// <summary>依次执行主流程的各个检查步骤，顺序与既有报告一致。</summary>
    private async Task RunAllStepsAsync()
    {
        await CheckInitialStatusAsync();
        await ApplyThemeAAsync();
        await ApplyThemeBAsync();
        await RollbackToAAsync();
        var reenabled = await DisableThenReenableAsync();
        await ApplyProfileInPlaceAsync(reenabled);
        await RestartKilledWorkerAsync();
        FinalizeEvidence();
    }

    /// <summary>检查初始状态没有 Active，并记录 status.initial 步骤耗时。</summary>
    private async Task CheckInitialStatusAsync()
    {
        var started = _recorder.Mark();
        var status = (await _client.RequestRawAsync("status.get"))!.Value;
        _recorder.Check("initial status has no active", HasNoActive(status));
        _recorder.AddStep(new { step = "status.initial", ms = _recorder.ElapsedSince(started) });
    }

    /// <summary>首次应用 A：检查 Active、worker 数、Profile 版本、基线采集与外部写入，并记录顺序与指标证据。</summary>
    private async Task ApplyThemeAAsync()
    {
        var started = _recorder.Mark();
        var applied = await _client.RequestRawAsync("apply.start", new ApplyParams { ThemeId = S0Themes.A.ThemeId });
        var txId = applied!.Value.GetProperty("txId").GetString();
        _recorder.AddStep(new { step = "apply.A", ms = _recorder.ElapsedSince(started), txId });
        var status = (await _client.RequestRawAsync("status.get"))!.Value;
        _recorder.Check("A is active", Generation(status) == S0Themes.A.Generation);
        _recorder.Check("A has 2 live workers", status.GetProperty("workerCount").GetInt32() == 2);
        _recorder.Check("A profile revision 1", status.GetProperty("profile").GetProperty("revision").GetInt32() == 1);
        _recorder.Check("baseline captured on first apply", status.GetProperty("baselineCaptured").GetBoolean());
        _recorder.Check("previous is null after first apply", HasNoPrevious(status));
        _recorder.Check("baseline snapshot contains pre-theme state", SharedFile.ReadAllText(ScopePaths.BaselineSnapshot(_paths.DataRoot)).Contains("pre-theme"));
        _recorder.Check("external wallpaper now reflects A", SharedFile.ReadAllText(ScopePaths.External(_paths.DataRoot, Surfaces.Wallpaper)).Contains(S0Themes.A.Generation));
        EvidenceCopier.CopyMetrics(_sup, _paths.OutDir, "after-apply-A", "metrics-after-apply-A.csv");
        CheckBaselinePrecedesWorkerHello();
    }

    /// <summary>切到 B：检查 Active 为 B、Previous 为 A、worker 数为 2，并采集指标证据。</summary>
    private async Task ApplyThemeBAsync()
    {
        var started = _recorder.Mark();
        var applied = await _client.RequestRawAsync("apply.start", new ApplyParams { ThemeId = S0Themes.B.ThemeId });
        var txId = applied!.Value.GetProperty("txId").GetString();
        _recorder.AddStep(new { step = "apply.B", ms = _recorder.ElapsedSince(started), txId });
        var status = (await _client.RequestRawAsync("status.get"))!.Value;
        _recorder.Check("B is active", Generation(status) == S0Themes.B.Generation);
        _recorder.Check("previous is A after switch", PreviousGeneration(status) == S0Themes.A.Generation);
        _recorder.Check("B has 2 live workers", status.GetProperty("workerCount").GetInt32() == 2);
        EvidenceCopier.CopyMetrics(_sup, _paths.OutDir, "after-apply-B", "metrics-after-apply-B.csv");
    }

    /// <summary>回滚到 A：检查 Active 回到 A、Previous 冻结为 B，并采集指标证据。</summary>
    private async Task RollbackToAAsync()
    {
        var started = _recorder.Mark();
        var rolled = await _client.RequestRawAsync("rollback.start");
        var txId = rolled!.Value.GetProperty("txId").GetString();
        _recorder.AddStep(new { step = "rollback.A", ms = _recorder.ElapsedSince(started), txId });
        var status = (await _client.RequestRawAsync("status.get"))!.Value;
        _recorder.Check("rollback makes A active again", Generation(status) == S0Themes.A.Generation);
        _recorder.Check("rollback freezes B as new previous", PreviousGeneration(status) == S0Themes.B.Generation);
        EvidenceCopier.CopyMetrics(_sup, _paths.OutDir, "after-rollback", "metrics-after-rollback.csv");
    }

    /// <summary>停用后检查 Active 保留但 enabled=false、worker 清零、基线保留、Profile 保留；再应用 A 重新启用并返回该状态。</summary>
    private async Task<JsonElement> DisableThenReenableAsync()
    {
        var started = _recorder.Mark();
        await _client.RequestRawAsync("theme.disable");
        _recorder.AddStep(new { step = "disable", ms = _recorder.ElapsedSince(started) });
        var statusDisabled = (await _client.RequestRawAsync("status.get"))!.Value;
        _recorder.Check("disable keeps Active but enabled=false", statusDisabled.GetProperty("active").GetProperty("enabled").GetBoolean() == false);
        _recorder.Check("disable leaves zero workers", statusDisabled.GetProperty("workerCount").GetInt32() == 0);
        _recorder.Check("disable keeps baseline", statusDisabled.GetProperty("baselineCaptured").GetBoolean());
        _recorder.Check("disable keeps profile", statusDisabled.TryGetProperty("profile", out var profile) && profile.ValueKind != JsonValueKind.Null);

        started = _recorder.Mark();
        await _client.RequestRawAsync("apply.start", new ApplyParams { ThemeId = S0Themes.A.ThemeId });
        _recorder.AddStep(new { step = "re-enable.apply.A", ms = _recorder.ElapsedSince(started) });
        var statusReenabled = (await _client.RequestRawAsync("status.get"))!.Value;
        _recorder.Check("re-enable makes A enabled with 2 workers", statusReenabled.GetProperty("active").GetProperty("enabled").GetBoolean() && statusReenabled.GetProperty("workerCount").GetInt32() == 2);
        return statusReenabled;
    }

    /// <summary>在线修改 Profile：检查版本与 stateEpoch 推进、worker 未重启、覆盖值持久化，并采集指标证据。</summary>
    private async Task ApplyProfileInPlaceAsync(JsonElement statusReenabled)
    {
        var revisionBefore = statusReenabled.GetProperty("profile").GetProperty("revision").GetInt32();
        var epochBefore = statusReenabled.GetProperty("active").GetProperty("stateEpoch").GetInt32();
        var pidsBefore = _sup.SnapshotWorkers().Select(worker => worker.Pid).OrderBy(pid => pid).ToArray();
        var started = _recorder.Mark();
        var applied = await _client.RequestRawAsync("profile.apply", CreatePlaybackRateProfileParams(revisionBefore, 1.25));
        _recorder.AddStep(new { step = "profile.apply.wallpaper.playback-rate", ms = _recorder.ElapsedSince(started), opId = applied!.Value.GetProperty("opId").GetString() });
        var status = (await _client.RequestRawAsync("status.get"))!.Value;
        _recorder.Check("profile.apply commits new profile revision", status.GetProperty("active").GetProperty("profileRevision").GetInt32() == revisionBefore + 1);
        _recorder.Check("profile.apply advances stateEpoch", status.GetProperty("active").GetProperty("stateEpoch").GetInt32() == epochBefore + 1);
        _recorder.Check("profile.apply keeps workers (no restart)", pidsBefore.SequenceEqual(_sup.SnapshotWorkers().Select(worker => worker.Pid).OrderBy(pid => pid)));
        _recorder.Check("profile override persisted", status.GetProperty("profile").GetProperty("overrides").TryGetProperty(S0OptionIds.WallpaperPlaybackRate, out var rate) && Math.Abs(rate.GetDouble() - 1.25) < 0.0001);
        EvidenceCopier.CopyMetrics(_sup, _paths.OutDir, "after-profile-apply", "metrics-after-profile-apply.csv");
    }

    /// <summary>构造只修改壁纸播放速率的 ProfileApplyParams（effect-first in-place 选项）。</summary>
    private static ProfileApplyParams CreatePlaybackRateProfileParams(int expectedRevision, double value) => new()
    {
        ExpectedRevision = expectedRevision,
        Changes = new() { new OptionChange { OptionId = S0OptionIds.WallpaperPlaybackRate, Value = JsonSerializer.SerializeToElement(value) } },
    };

    /// <summary>强杀 widgets worker：等待自动重启日志与替代进程，检查 Active 不变量和新 PID，并采集指标证据。</summary>
    private async Task RestartKilledWorkerAsync()
    {
        var before = (await _client.RequestRawAsync("status.get"))!.Value;
        var oldWidget = before.GetProperty("workers").EnumerateArray().First(worker => worker.GetProperty("surface").GetString() == "widgets");
        var oldWidgetPid = oldWidget.GetProperty("pid").GetInt32();
        var epochBefore = before.GetProperty("active").GetProperty("stateEpoch").GetInt32();
        var revisionBefore = before.GetProperty("active").GetProperty("profileRevision").GetInt32();
        var transactionBefore = before.GetProperty("active").GetProperty("transactionId").GetString();
        using (var widgetProcess = Process.GetProcessById(oldWidgetPid)) { widgetProcess.Kill(); }
        var restartedLogged = await LogWait.WaitForEventAsync(_sup.SupervisorLogPath, "worker.auto-restarted", 12000);
        var after = (await _client.RequestRawAsync("status.get"))!.Value;
        var newWidget = after.GetProperty("workers").EnumerateArray().Single(worker => worker.GetProperty("surface").GetString() == "widgets");
        _recorder.Check("killed worker is auto-restarted within timeout", restartedLogged);
        _recorder.Check("auto-restart does not change Active epoch/profile/tx",
            after.GetProperty("active").GetProperty("stateEpoch").GetInt32() == epochBefore
            && after.GetProperty("active").GetProperty("profileRevision").GetInt32() == revisionBefore
            && after.GetProperty("active").GetProperty("transactionId").GetString() == transactionBefore);
        _recorder.Check("auto-restart yields a new live worker PID", newWidget.GetProperty("pid").GetInt32() != oldWidgetPid && after.GetProperty("workerCount").GetInt32() == 2);
        _recorder.AddStep(new { step = "worker.auto-restart (kill widgets)", killedPid = oldWidgetPid, newPid = newWidget.GetProperty("pid").GetInt32() });
        EvidenceCopier.CopyMetrics(_sup, _paths.OutDir, "after-worker-auto-restart", "metrics-after-auto-restart.csv");
    }

    /// <summary>收尾：检查日志不泄露令牌与管道名，复制日志与脱敏后的顶层状态文件。</summary>
    private void FinalizeEvidence()
    {
        var log = SharedFile.ReadAllText(_sup.SupervisorLogPath);
        _recorder.Check("control token never in supervisor log", !log.Contains(_sup.ControlToken));
        _recorder.Check("control pipe name never in supervisor log", !log.Contains(_sup.ControlPipeName));
        EvidenceCopier.CopyLog(_sup, _paths.OutDir, "supervisor-happy.log");
        EvidenceCopier.CopyHappyState(_paths.DataRoot, _paths.OutDir);
    }

    /// <summary>检查日志中 baseline.captured 位于 worker.hello 之前，并附带两者的下标详情。</summary>
    private void CheckBaselinePrecedesWorkerHello()
    {
        var log = SharedFile.ReadAllText(_sup.SupervisorLogPath);
        var baselineIndex = log.IndexOf("\"event\":\"baseline.captured\"", StringComparison.Ordinal);
        var helloIndex = log.IndexOf("\"event\":\"worker.hello\"", StringComparison.Ordinal);
        _recorder.Check("baseline.captured precedes worker hello/external write", baselineIndex >= 0 && helloIndex > baselineIndex, new { iBase = baselineIndex, iHello = helloIndex });
    }

    /// <summary>判断 status.get 响应中的 active 是否缺失或为 null。</summary>
    private static bool HasNoActive(JsonElement status)
        => !status.TryGetProperty("active", out var active) || active.ValueKind == JsonValueKind.Null;

    /// <summary>判断 status.get 响应中的 previous 是否缺失或为 null。</summary>
    private static bool HasNoPrevious(JsonElement status)
        => !status.TryGetProperty("previous", out var previous) || previous.ValueKind == JsonValueKind.Null;

    /// <summary>读取 status.get 响应中 Active 的 generation 字符串。</summary>
    private static string? Generation(JsonElement status)
        => status.GetProperty("active").GetProperty("generation").GetString();

    /// <summary>读取 status.get 响应中 Previous 的 generation 字符串。</summary>
    private static string? PreviousGeneration(JsonElement status)
        => status.GetProperty("previous").GetProperty("active").GetProperty("generation").GetString();
}

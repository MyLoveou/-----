using System.Diagnostics;
using System.Text.Json;
using ThemePack.Core;
using ThemePack.Supervisor;
using Xunit;

namespace ThemePack.S0.Tests;

/// <summary>S0 加固测试：Job Object 关闭回收、worker 自动重启与 SafeMode、提交中途强杀后的启动恢复。</summary>
public class S0HardeningTests
{
    /// <summary>场景：Job 句柄关闭时，按 KILL_ON_JOB_CLOSE 终止已分配的长寿测试子进程树。</summary>
    [Fact]
    public async Task JobObject_KillsProcessWhenHandleCloses()
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c ping -t 127.0.0.1",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("failed to start test child");
        using var job = JobObject.Create();
        job.Assign(process);
        await Task.Delay(350);
        Assert.False(process.HasExited, "long-running test child should still be alive before job close");
        job.Dispose();
        var exited = await TestProcesses.TryWaitForExitAsync(process, 4000);
        Assert.True(exited, "closing a KILL_ON_JOB_CLOSE job must terminate the assigned process tree");
    }

    /// <summary>场景：强杀 widgets worker 后被自动重启，Active 的 epoch/Profile/事务等字段不变，新 PID 存活且摘要一致。</summary>
    [Fact]
    public async Task KilledWorker_IsAutoRestartedWithoutChangingActiveState()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        var before = env.Sup.Active!;
        var oldWorker = env.Sup.SnapshotWorkers().Single(worker => worker.Surface == Surfaces.Widgets);
        TestProcesses.KillById(oldWorker.Pid);
        await env.WaitForLogAsync("worker.auto-restarted", 1, 12000);

        var after = env.Sup.Active!;
        AssertRestartKeepsActive(before, after);
        AssertReplacementWorker(env, oldWorker.Pid, oldWorker.ConfigDigest);
        Assert.Contains("worker.auto-restarted", SharedFile.ReadAllText(env.LogPath));
    }

    /// <summary>场景：自动重启连续失败 3 次后进入 SafeMode 并停止重试，Active 的 epoch/Profile/Generation 不变。</summary>
    [Fact]
    public async Task AutoRestartExhausted_SetsSafeMode_AndStopsRetrying()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        env.Options.Faults[$"wallpaper@{S0Themes.A.Generation}"] = FakeFaults.CrashOnStart;
        var oldWorker = env.Sup.SnapshotWorkers().Single(worker => worker.Surface == Surfaces.Wallpaper);
        TestProcesses.KillById(oldWorker.Pid);
        await env.WaitForLogAsync("worker.auto-restart.exhausted", 1, 15000);
        await Task.Delay(600);

        var active = env.Sup.Active!;
        Assert.True(active.SafeMode);
        Assert.Equal(1, active.StateEpoch);
        Assert.Equal(1, active.ProfileRevision);
        Assert.Equal(S0Themes.A.Generation, active.Generation);
        var log = SharedFile.ReadAllText(env.LogPath);
        Assert.Contains("state.safe-mode", log);
        Assert.Equal(3, SharedFile.CountOccurrences(log, "\"event\":\"worker.auto-restart.attempt\""));
        // 重试耗尽后应抑制后续重启尝试
        await Task.Delay(500);
        Assert.Equal(3, SharedFile.CountOccurrences(SharedFile.ReadAllText(env.LogPath), "\"event\":\"worker.auto-restart.attempt\""));
    }

    /// <summary>场景：B 提交中途强杀 supervisor，Job 回收 worker；不带故障重启后恢复 A、中断事务标记已恢复并可再次干净应用 B。</summary>
    [Fact]
    public async Task CrashMidCommit_JobKillsWorkers_StartupRecoveryRestoresA_AndBAppliesAgain()
    {
        using var temp = TempDirectory.Create("themepack-s0-crash-");
        var root = temp.Path;
        SupervisorHostInfo? firstHost = null;
        SupervisorHostInfo? secondHost = null;
        try
        {
            var fault = $"widgets@{S0Themes.B.Generation}=" + FakeFaults.CommitHang;
            firstHost = await SupervisorHost.StartAsync(root, fault);
            var interruptedTx = await CrashDuringCommitAsync(firstHost, root);
            firstHost.Dispose();
            firstHost = null;

            secondHost = await SupervisorHost.StartAsync(root);
            await VerifyRecoveredHostAsync(secondHost, root, interruptedTx);
        }
        finally
        {
            firstHost?.Dispose();
            secondHost?.Dispose();
        }
    }

    /// <summary>断言自动重启前后 Active 的 Generation/StateEpoch/ProfileRevision/TransactionId 不变且未进入 SafeMode。</summary>
    private static void AssertRestartKeepsActive(ActiveState before, ActiveState after)
    {
        Assert.Equal(before.Generation, after.Generation);
        Assert.Equal(before.StateEpoch, after.StateEpoch);
        Assert.Equal(before.ProfileRevision, after.ProfileRevision);
        Assert.Equal(before.TransactionId, after.TransactionId);
        Assert.False(after.SafeMode);
    }

    /// <summary>断言 widgets 被替换为新 PID 的存活 worker，摘要与原 worker 一致，且总 worker 数仍为 2。</summary>
    private static void AssertReplacementWorker(TestEnv env, int oldPid, string oldConfigDigest)
    {
        var workers = env.Sup.SnapshotWorkers();
        Assert.Equal(2, workers.Count);
        var replacement = workers.Single(worker => worker.Surface == Surfaces.Widgets);
        Assert.NotEqual(oldPid, replacement.Pid);
        Assert.True(replacement.IsAlive);
        Assert.Equal(oldConfigDigest, replacement.ConfigDigest);
    }

    /// <summary>在提交挂起期间强杀 supervisor：观察 Active 仍为 A、2 个 worker 被 Job 回收，并返回中断事务的 txId。</summary>
    private static async Task<string> CrashDuringCommitAsync(SupervisorHostInfo host, string root)
    {
        var logPath = Path.Combine(root, "logs", "supervisor.log");
        await using var client = await ControlClient.ConnectAsync(host.ControlPipe, host.ControlToken);
        await using var observer = await ControlClient.ConnectAsync(host.ControlPipe, host.ControlToken);
        await client.RequestRawAsync("apply.start", new ApplyParams { ThemeId = S0Themes.A.ThemeId });
        var pendingB = client.RequestRawAsync("apply.start", new ApplyParams { ThemeId = S0Themes.B.ThemeId });
        await LogWaiter.WaitForEventAsync(logPath, "worker.commit.sending", 4, 10000);
        // ControlClient 每个连接串行处理请求，因此用第二条连接观察状态
        var status = (await observer.RequestRawAsync("status.get"))!.Value;
        Assert.Equal(S0Themes.A.Generation, TestJson.ActiveGeneration(status));
        var workerPids = status.GetProperty("workers").EnumerateArray().Select(worker => worker.GetProperty("pid").GetInt32()).ToArray();
        Assert.Equal(2, workerPids.Length);
        await LogWaiter.WaitForFileContainsAsync(Path.Combine(root, "external", "wallpaper.json"), S0Themes.B.Generation, 5000);
        // 只强杀 supervisor 进程本身（不杀整棵树）：Job 的 KILL_ON_JOB_CLOSE 必须回收 worker
        host.Process.Kill();
        await TestProcesses.WaitForExitAsync(host.Process, 10000);
        try { await pendingB.WaitAsync(TimeSpan.FromSeconds(2)); } catch { /* 管道已关闭 */ }
        await Task.Delay(800);
        foreach (var pid in workerPids)
        {
            Assert.False(TestProcesses.IsAlive(pid), $"worker {pid} should be terminated with the supervisor Job Object");
        }
        return FindInterruptedTransactionId(root);
    }

    /// <summary>找出唯一一个非终态事务并断言其状态属于提交前/提交中阶段，返回其 txId。</summary>
    private static string FindInterruptedTransactionId(string root)
    {
        var txFiles = Directory.GetFiles(Path.Combine(root, "transactions"), "tx-*.json")
            .Where(file => !file.EndsWith(".pre.json", StringComparison.Ordinal))
            .ToArray();
        var interrupted = txFiles.Select(TestJson.ReadElement)
            .Where(journal => journal.GetProperty("state").GetString() is not ("Committed" or "Aborted" or "RolledBack" or "Failed"))
            .ToArray();
        Assert.Single(interrupted);
        var journal = interrupted[0];
        var txId = journal.GetProperty("txId").GetString()!;
        Assert.Contains(journal.GetProperty("state").GetString(), new[] { "Committing", "HealthChecking", "Preparing", "Validating" });
        return txId;
    }

    /// <summary>重启后检查恢复后的状态、日志与中断事务，再验证可以重新干净地应用 B 并经 app.exit 以 0 退出。</summary>
    private static async Task VerifyRecoveredHostAsync(SupervisorHostInfo host, string root, string interruptedTx)
    {
        await using var client = await ControlClient.ConnectAsync(host.ControlPipe, host.ControlToken);
        var status = (await client.RequestRawAsync("status.get"))!.Value;
        Assert.Equal(S0Themes.A.Generation, TestJson.ActiveGeneration(status));
        Assert.True(TestJson.HasNoPrevious(status));
        Assert.Equal(2, status.GetProperty("workerCount").GetInt32());
        Assert.Contains(S0Themes.A.Generation, File.ReadAllText(Path.Combine(root, "external", "wallpaper.json")));
        Assert.Contains(S0Themes.A.Generation, File.ReadAllText(Path.Combine(root, "external", "widgets.json")));
        Assert.False(File.Exists(Path.Combine(root, "profiles", S0Themes.B.ThemeId, "default.json")));
        AssertRecoveredJournal(root, interruptedTx);
        AssertRecoveryLog(root);
        await ApplyBAfterRecoveryAsync(client, host);
    }

    /// <summary>断言中断事务恢复后状态为 RolledBack 且带 recovered=true 标记。</summary>
    private static void AssertRecoveredJournal(string root, string interruptedTx)
    {
        var recovered = TestJson.ReadElement(Path.Combine(root, "transactions", interruptedTx + ".json"));
        Assert.Equal("RolledBack", recovered.GetProperty("state").GetString());
        Assert.True(recovered.GetProperty("recovered").GetBoolean());
    }

    /// <summary>断言重启后的日志同时包含 tx.recovered 与 workers.restored 事件。</summary>
    private static void AssertRecoveryLog(string root)
    {
        var log = SharedFile.ReadAllText(Path.Combine(root, "logs", "supervisor.log"));
        Assert.Contains("\"event\":\"tx.recovered\"", log);
        Assert.Contains("\"event\":\"workers.restored\"", log);
    }

    /// <summary>恢复后再次应用 B：检查提交成功、Active=B、Previous=A，app.exit 返回 exiting 且宿主以 0 退出。</summary>
    private static async Task ApplyBAfterRecoveryAsync(ControlClient client, SupervisorHostInfo host)
    {
        var applyB = await client.RequestRawAsync("apply.start", new ApplyParams { ThemeId = S0Themes.B.ThemeId });
        Assert.True(applyB!.Value.GetProperty("committed").GetBoolean());
        var statusB = (await client.RequestRawAsync("status.get"))!.Value;
        Assert.Equal(S0Themes.B.Generation, TestJson.ActiveGeneration(statusB));
        Assert.Equal(S0Themes.A.Generation, TestJson.PreviousGeneration(statusB));
        Assert.True((await client.RequestRawAsync("app.exit"))!.Value.GetProperty("exiting").GetBoolean());
        await TestProcesses.WaitForExitAsync(host.Process, 15000);
        Assert.Equal(0, host.Process.ExitCode);
    }
}

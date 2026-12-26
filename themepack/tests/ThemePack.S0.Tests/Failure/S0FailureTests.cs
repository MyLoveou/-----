using ThemePack.Core;
using ThemePack.Supervisor;
using Xunit;

namespace ThemePack.S0.Tests;

/// <summary>S0 应用失败测试：提交失败、提交前崩溃、准备挂起、坏 JSON 握手与陈旧代校验失败。</summary>
public class S0FailureTests
{
    /// <summary>场景：B 的 widgets worker 提交失败，回滚后 A 仍生效，外部状态与 worker 恢复，事务终态为 RolledBack。</summary>
    [Fact]
    public async Task CommitFailure_RollsBack_To_A()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        env.Options.Faults[$"widgets@{S0Themes.B.Generation}"] = FakeFaults.Commit;

        var ex = await Assert.ThrowsAsync<ThemePackException>(() => env.Sup.ApplyAsync(S0Themes.B.ThemeId));
        Assert.Equal(ErrorCodes.WorkerCommitFailed, ex.Error.Code);
        ApplyAssertions.AssertAIsActive(env);
        ApplyAssertions.AssertTwoLiveWorkers(env);
        ApplyAssertions.AssertTransactionState(env, "RolledBack");
    }

    /// <summary>场景：B 的 widgets worker 在提交前崩溃，回滚后 A 仍生效、外部状态恢复为 A 且保留 2 个 worker。</summary>
    [Fact]
    public async Task CrashBeforeCommit_RollsBack_To_A()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        env.Options.Faults[$"widgets@{S0Themes.B.Generation}"] = FakeFaults.CrashBeforeCommit;

        var ex = await Assert.ThrowsAsync<ThemePackException>(() => env.Sup.ApplyAsync(S0Themes.B.ThemeId));
        Assert.Equal(ErrorCodes.WorkerCrashed, ex.Error.Code);
        ApplyAssertions.AssertAIsActive(env);
        ApplyAssertions.AssertTwoWorkers(env);
    }

    /// <summary>场景：B 的 widgets worker 准备阶段挂起触发超时，候选 worker 被清理，A 与原有 2 个 worker PID 均保留。</summary>
    [Fact]
    public async Task PrepareHang_TimesOut_AndCleansCandidateWorkers()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        var oldPids = env.Sup.SnapshotWorkers().Select(worker => worker.Pid).ToHashSet();
        env.Options.Faults[$"widgets@{S0Themes.B.Generation}"] = FakeFaults.PrepareHang;

        var ex = await Assert.ThrowsAsync<ThemePackException>(() => env.Sup.ApplyAsync(S0Themes.B.ThemeId));
        Assert.Equal(ErrorCodes.WorkerPrepareTimeout, ex.Error.Code);
        Assert.Equal(S0Themes.A.Generation, env.Sup.Active!.Generation);
        Assert.Null(env.Sup.Previous);
        var workers = env.Sup.SnapshotWorkers();
        Assert.Equal(2, workers.Count);
        Assert.All(workers, worker => Assert.Contains(worker.Pid, oldPids));
    }

    /// <summary>场景：首次应用时 wallpaper worker 返回坏 JSON 握手，应用失败但不改外部状态，基线已采集，无残留 worker，事务为 Aborted。</summary>
    [Fact]
    public async Task BadJsonHandshake_FailsWithoutChangingExternalState()
    {
        await using var env = await TestEnv.CreateAsync();
        env.Options.Faults[$"wallpaper@{S0Themes.A.Generation}"] = FakeFaults.BadJson;

        var ex = await Assert.ThrowsAsync<ThemePackException>(() => env.Sup.ApplyAsync(S0Themes.A.ThemeId));
        Assert.Equal(ErrorCodes.IpcMalformed, ex.Error.Code);
        Assert.Null(env.Sup.Active);
        Assert.Null(env.Sup.Previous);
        Assert.NotNull(env.Sup.Baseline);
        Assert.Contains("pre-theme", env.External(Surfaces.Wallpaper));
        Assert.False(env.ProfileExists(S0Themes.A.ThemeId));
        Assert.Empty(env.Sup.SnapshotWorkers());
        ApplyAssertions.AssertTransactionState(env, "Aborted");
    }

    /// <summary>场景：worker 回报陈旧 generation，被拒绝为校验失败，Active 仍为空且外部壁纸保持主题前状态。</summary>
    [Fact]
    public async Task StaleGeneration_Fault_RejectedAsValidationFailure()
    {
        await using var env = await TestEnv.CreateAsync();
        env.Options.Faults[$"wallpaper@{S0Themes.A.Generation}"] = FakeFaults.StaleGeneration;

        var ex = await Assert.ThrowsAsync<ThemePackException>(() => env.Sup.ApplyAsync(S0Themes.A.ThemeId));
        Assert.Equal(ErrorCodes.ApplyStaleGeneration, ex.Error.Code);
        Assert.Null(env.Sup.Active);
        Assert.Contains("pre-theme", env.External(Surfaces.Wallpaper));
    }
}

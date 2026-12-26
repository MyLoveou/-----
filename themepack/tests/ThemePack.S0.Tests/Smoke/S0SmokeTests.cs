using System.Text.Json;
using ThemePack.Core;
using ThemePack.Supervisor;
using Xunit;

namespace ThemePack.S0.Tests;

/// <summary>S0 冒烟测试：首次应用与基线顺序、A→B→回滚往返、准备失败与首帧失败回滚。</summary>
public class S0SmokeTests
{
    /// <summary>场景：首次应用 A 提交成功，基线在 worker hello/外部写入之前采集，Profile 与状态落盘。</summary>
    [Fact]
    public async Task ApplyFirst_A_Commits_And_BaselineIsCapturedBeforeExternalWrite()
    {
        await using var env = await TestEnv.CreateAsync();
        Assert.Null(env.Sup.Active);
        Assert.Null(env.Sup.Baseline);

        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        AssertActiveA(env);
        AssertBaselineCapturedBeforeWorkers(env);
        AssertLogOrdering(env);
        AssertProfilePersisted(env);
    }

    /// <summary>场景：A 生效后切到 B，Previous 记录 A 与 Profile 快照；显式回滚让 A 重新生效且 Profile 版本递增，再次回滚回到 B。</summary>
    [Fact]
    public async Task Switch_A_to_B_Then_Rollback_RoundTrips()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        var activeA = env.Sup.Active!;

        await env.Sup.ApplyAsync(S0Themes.B.ThemeId);
        AssertSwitchedToB(env, activeA);

        await env.Sup.RollbackAsync();
        AssertRolledBackToA(env);

        await env.Sup.RollbackAsync();
        Assert.Equal(S0Themes.B.Generation, env.Sup.Active!.Generation);
        Assert.Equal(S0Themes.A.Generation, env.Sup.Previous!.Active.Generation);
    }

    /// <summary>场景：B 的 widgets worker 准备失败，A 保持 Active 且状态未变，Previous 为空，B 的 Profile 未提交，事务以 Aborted 收尾。</summary>
    [Fact]
    public async Task PrepareFailure_LeavesActiveA_AndPreviousNull()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        var before = env.ActiveText();
        env.Options.Faults[$"widgets@{S0Themes.B.Generation}"] = FakeFaults.Prepare;

        var ex = await Assert.ThrowsAsync<ThemePackException>(() => env.Sup.ApplyAsync(S0Themes.B.ThemeId));
        Assert.Equal(ErrorCodes.WorkerPrepareFailed, ex.Error.Code);
        Assert.Equal(S0Themes.A.Generation, env.Sup.Active!.Generation);
        Assert.Null(env.Sup.Previous);
        Assert.Equal(before, env.ActiveText());
        Assert.Contains(S0Themes.A.Generation, env.External(Surfaces.Wallpaper));
        Assert.False(env.ProfileExists(S0Themes.B.ThemeId));
        ApplyAssertions.AssertTwoLiveWorkers(env);
        Assert.Contains("Aborted", File.ReadAllText(env.TransactionPath(env.LastTxId)));
    }

    /// <summary>场景：B 的 widgets worker 首帧超时，回滚后 A 仍生效、外部状态恢复为 A、两个 worker 存活、事务为 RolledBack。</summary>
    [Fact]
    public async Task FirstFrameFailure_RollsBackToA_RestoresExternal()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        env.Options.Faults[$"widgets@{S0Themes.B.Generation}"] = FakeFaults.FirstFrameHang;
        var ex = await Assert.ThrowsAsync<ThemePackException>(() => env.Sup.ApplyAsync(S0Themes.B.ThemeId));
        Assert.Equal(ErrorCodes.WorkerFirstFrameTimeout, ex.Error.Code);
        ApplyAssertions.AssertAIsActive(env);
        ApplyAssertions.AssertTwoLiveWorkers(env);
        ApplyAssertions.AssertTransactionState(env, "RolledBack");
    }

    /// <summary>断言首次应用后 Active 为 A、epoch/Profile 版本为 1、两个 worker 存活且 Previous 为空。</summary>
    private static void AssertActiveA(TestEnv env)
    {
        var active = env.Sup.Active!;
        Assert.NotNull(active);
        Assert.Equal(S0Themes.A.Generation, active.Generation);
        Assert.Equal(S0Themes.A.ThemeId, active.ThemeId);
        Assert.Equal(1, active.StateEpoch);
        Assert.Equal(1, active.ProfileRevision);
        Assert.True(active.Enabled);
        Assert.False(active.SafeMode);
        Assert.Equal(2, active.Bindings.Count);
        Assert.Null(env.Sup.Previous);
        var workers = env.Sup.SnapshotWorkers();
        Assert.Equal(2, workers.Count);
        Assert.All(workers, worker => Assert.True(worker.IsAlive));
    }

    /// <summary>断言基线已完成采集且保存了主题应用前的壁纸；当前外部壁纸与 widgets 均反映 A。</summary>
    private static void AssertBaselineCapturedBeforeWorkers(TestEnv env)
    {
        Assert.NotNull(env.Sup.Baseline);
        var baseline = env.Sup.Baseline!;
        Assert.True(baseline.CaptureComplete);
        Assert.True(File.Exists(env.StatePath("baseline.json")));
        var baselineWallpaper = File.ReadAllText(env.StatePath("snapshots", "baseline", "wallpaper.json"));
        Assert.Contains("pre-theme", baselineWallpaper);
        Assert.DoesNotContain(S0Themes.A.Generation, baselineWallpaper);
        Assert.Contains(S0Themes.A.Generation, env.External(Surfaces.Wallpaper));
        Assert.Contains(S0Themes.A.Generation, env.External(Surfaces.Widgets));
    }

    /// <summary>断言日志中 baseline.captured 早于 worker.hello 与 worker.first-frame，且包含 state.committed。</summary>
    private static void AssertLogOrdering(TestEnv env)
    {
        var log = File.ReadAllText(env.Sup.SupervisorLogPath);
        var baselineIndex = log.IndexOf("\"event\":\"baseline.captured\"", StringComparison.Ordinal);
        var helloIndex = log.IndexOf("\"event\":\"worker.hello\"", StringComparison.Ordinal);
        var firstFrameIndex = log.IndexOf("\"event\":\"worker.first-frame\"", StringComparison.Ordinal);
        Assert.True(baselineIndex >= 0, "baseline.captured missing");
        Assert.True(helloIndex > baselineIndex, $"expected baseline before worker hello: base={baselineIndex}, hello={helloIndex}");
        Assert.True(firstFrameIndex > helloIndex);
        Assert.Contains("state.committed", log);
    }

    /// <summary>断言 A 的默认 Profile 已落盘且 revision 为 1、themeId 为 A。</summary>
    private static void AssertProfilePersisted(TestEnv env)
    {
        Assert.True(env.ProfileExists(S0Themes.A.ThemeId));
        var profile = JsonSerializer.Deserialize<Profile>(env.ProfileText(S0Themes.A.ThemeId), TpJson.Options)!;
        Assert.Equal(1, profile.Revision);
        Assert.Equal(S0Themes.A.ThemeId, profile.ThemeId);
    }

    /// <summary>断言切换到 B 后 Active 为 B、epoch 递增、Previous 记录 A 及其 Profile 快照，两个 worker 均为 B 代。</summary>
    private static void AssertSwitchedToB(TestEnv env, ActiveState activeA)
    {
        var activeB = env.Sup.Active!;
        Assert.Equal(S0Themes.B.Generation, activeB.Generation);
        Assert.Equal(activeA.StateEpoch + 1, activeB.StateEpoch);
        Assert.NotNull(env.Sup.Previous);
        Assert.Equal(S0Themes.A.Generation, env.Sup.Previous!.Active.Generation);
        Assert.Equal(S0Themes.A.ThemeId, env.Sup.Previous.Active.ThemeId);
        Assert.Equal(1, env.Sup.Previous.ProfileSnapshot.Revision);
        Assert.Equal(2, env.Sup.SnapshotWorkers().Count);
        Assert.All(env.Sup.SnapshotWorkers(), worker => Assert.Equal(S0Themes.B.Generation, worker.Generation));
    }

    /// <summary>断言回滚后 Active 回到 A、Previous 冻结为 B、A 的 Profile 版本为 2 且两个 worker 均为 A 代。</summary>
    private static void AssertRolledBackToA(TestEnv env)
    {
        var rolled = env.Sup.Active!;
        Assert.Equal(S0Themes.A.Generation, rolled.Generation);
        Assert.True(rolled.Enabled);
        Assert.Equal(S0Themes.A.ThemeId, rolled.ThemeId);
        Assert.NotNull(env.Sup.Previous);
        Assert.Equal(S0Themes.B.Generation, env.Sup.Previous!.Active.Generation);
        Assert.NotNull(env.Sup.Previous.ProfileSnapshot);
        Assert.True(env.ProfileExists(S0Themes.A.ThemeId));
        var profileA = JsonSerializer.Deserialize<Profile>(env.ProfileText(S0Themes.A.ThemeId), TpJson.Options)!;
        Assert.Equal(2, profileA.Revision);
        Assert.Equal(profileA.Revision, rolled.ProfileRevision);
        Assert.Equal(2, env.Sup.SnapshotWorkers().Count);
        Assert.All(env.Sup.SnapshotWorkers(), worker => Assert.Equal(S0Themes.A.Generation, worker.Generation));
        Assert.Contains(S0Themes.A.Generation, env.External(Surfaces.Wallpaper));
    }
}

using ThemePack.Core;
using Xunit;

namespace ThemePack.S0.Tests;

/// <summary>失败回滚场景的公共断言：A 仍生效、Previous 为空、外部状态恢复为 A、worker 数量与存活状态，以及事务日志终态。</summary>
public static class ApplyAssertions
{
    /// <summary>断言 A 仍是 Active、Previous 为 null，且壁纸与 widgets 的外部状态都恢复为 A。</summary>
    public static void AssertAIsActive(TestEnv env)
    {
        Assert.Equal(S0Themes.A.Generation, env.Sup.Active!.Generation);
        Assert.Null(env.Sup.Previous);
        Assert.Contains(S0Themes.A.Generation, env.External(Surfaces.Wallpaper));
        Assert.Contains(S0Themes.A.Generation, env.External(Surfaces.Widgets));
    }

    /// <summary>断言当前恰有 2 个 worker，且全部存活。</summary>
    public static void AssertTwoLiveWorkers(TestEnv env)
    {
        var workers = env.Sup.SnapshotWorkers();
        Assert.Equal(2, workers.Count);
        Assert.All(workers, worker => Assert.True(worker.IsAlive));
    }

    /// <summary>断言当前恰有 2 个 worker（不检查存活，对应只验证数量的场景）。</summary>
    public static void AssertTwoWorkers(TestEnv env)
        => Assert.Equal(2, env.Sup.SnapshotWorkers().Count);

    /// <summary>断言最近一次事务日志的 state 字段等于期望终态（如 RolledBack 或 Aborted）。</summary>
    public static void AssertTransactionState(TestEnv env, string expectedState)
        => Assert.Equal(expectedState, env.TransactionJournal().GetProperty("state").GetString());
}

using System.Text.Json;
using ThemePack.Core;
using ThemePack.Supervisor;
using Xunit;

namespace ThemePack.S0.Tests;

/// <summary>S0 Profile 在线测试：原地修改、重建仅影响目标面、失败回滚与 revision 冲突。</summary>
public class S0ProfileTests
{
    /// <summary>场景：原地修改壁纸播放速率，不重启 worker、不改事务与时间戳，推进 Profile 版本与 stateEpoch，并持久化 op/pre 日志。</summary>
    [Fact]
    public async Task ProfileApply_InPlace_IsEffectFirst_AndPersists()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        var before = env.Sup.Active!;
        var beforePid = env.Sup.SnapshotWorkers().Single(worker => worker.Surface == Surfaces.Wallpaper).Pid;
        var result = await env.Sup.ProfileApplyAsync(ProfileParams.With(S0OptionIds.WallpaperPlaybackRate, 1.5, expectedRevision: 1));
        var after = env.Sup.Active!;
        AssertInPlaceStatePreserved(env, before, beforePid, after);
        AssertPersistedProfile(env, after);
        AssertOpJournal(env, result);
    }

    /// <summary>场景：修改 widgets 字号走重建路径，两个 worker 的 PID 均不变，Profile 版本推进到 2，widgets 摘要变化且与外部配置一致。</summary>
    [Fact]
    public async Task ProfileApply_Rebuild_ChangesOnlyTargetSurface()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        var beforeWallpaper = env.Sup.SnapshotWorkers().Single(worker => worker.Surface == Surfaces.Wallpaper);
        var beforeWidgets = env.Sup.SnapshotWorkers().Single(worker => worker.Surface == Surfaces.Widgets);
        var oldWidgetsDigest = beforeWidgets.ConfigDigest;
        await env.Sup.ProfileApplyAsync(ProfileParams.With(S0OptionIds.WidgetsFontSize, 18, expectedRevision: 1));
        Assert.Equal(beforeWallpaper.Pid, env.Sup.SnapshotWorkers().Single(worker => worker.Surface == Surfaces.Wallpaper).Pid);
        Assert.Equal(beforeWidgets.Pid, env.Sup.SnapshotWorkers().Single(worker => worker.Surface == Surfaces.Widgets).Pid);
        var active = env.Sup.Active!;
        Assert.Equal(2, active.ProfileRevision);
        var font = active.Bindings.Single(binding => binding.Surface == Surfaces.Widgets);
        Assert.NotEqual(oldWidgetsDigest, font.ConfigDigest);
        var external = TestJson.Parse(env.External(Surfaces.Widgets));
        Assert.Equal(font.ConfigDigest, external.GetProperty("configDigest").GetString());
    }

    /// <summary>场景：Profile 增量应用失败，Active 与 Profile 文本保持原样，版本与 epoch 不变，最新 op 日志为已回滚或失败终态。</summary>
    [Fact]
    public async Task ProfileApply_FailedDelta_LeavesProfileAndActiveUnchanged()
    {
        await using var env = await TestEnv.CreateAsync();
        env.Options.Faults[$"widgets@{S0Themes.A.Generation}"] = FakeFaults.ApplyDelta;
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        var beforeActive = env.ActiveText();
        var beforeProfile = env.ProfileText(S0Themes.A.ThemeId);

        var ex = await Assert.ThrowsAsync<ThemePackException>(() => env.Sup.ProfileApplyAsync(ProfileParams.With(S0OptionIds.WidgetsFontSize, 18, expectedRevision: 1)));
        Assert.Equal(ErrorCodes.ProfileDeltaFailed, ex.Error.Code);
        Assert.Equal(beforeActive, env.ActiveText());
        Assert.Equal(beforeProfile, env.ProfileText(S0Themes.A.ThemeId));
        var active = env.Sup.Active!;
        Assert.Equal(1, active.ProfileRevision);
        Assert.Equal(1, active.StateEpoch);
        var opFiles = Directory.GetFiles(env.StatePath("ops"), "op-*.json")
            .Where(file => !file.EndsWith(".pre.json", StringComparison.Ordinal))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .ToArray();
        Assert.NotEmpty(opFiles);
        var op = TestJson.ReadElement(opFiles[0]);
        Assert.True(op.GetProperty("state").GetString() is "RolledBack" or "Failed");
    }

    /// <summary>场景：以错误的 ExpectedRevision 提交 Profile 修改，返回 ProfileRevisionConflict，Active 的版本与 epoch 均不变。</summary>
    [Fact]
    public async Task ProfileApply_RevisionConflict_DoesNotApply()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);

        var ex = await Assert.ThrowsAsync<ThemePackException>(() => env.Sup.ProfileApplyAsync(ProfileParams.With(S0OptionIds.WallpaperPlaybackRate, 1.25, expectedRevision: 99)));
        Assert.Equal(ErrorCodes.ProfileRevisionConflict, ex.Error.Code);
        Assert.Equal(1, env.Sup.Active!.ProfileRevision);
        Assert.Equal(1, env.Sup.Active.StateEpoch);
    }

    /// <summary>断言原地修改后版本/epoch 各加 1，Generation/TransactionId/时间戳与壁纸 worker PID 均不变。</summary>
    private static void AssertInPlaceStatePreserved(TestEnv env, ActiveState before, int beforePid, ActiveState after)
    {
        Assert.Equal(2, after.ProfileRevision);
        Assert.Equal(2, after.StateEpoch);
        Assert.Equal(before.Generation, after.Generation);
        Assert.Equal(before.TransactionId, after.TransactionId);
        Assert.Equal(before.AppliedAt, after.AppliedAt);
        Assert.Equal(before.LastHealthyAt, after.LastHealthyAt);
        Assert.Equal(beforePid, env.Sup.SnapshotWorkers().Single(worker => worker.Surface == Surfaces.Wallpaper).Pid);
    }

    /// <summary>断言 Profile 已持久化新版本与覆盖值，且壁纸外部状态中的 configDigest 与 Active 绑定一致。</summary>
    private static void AssertPersistedProfile(TestEnv env, ActiveState after)
    {
        var profile = JsonSerializer.Deserialize<Profile>(env.ProfileText(S0Themes.A.ThemeId), TpJson.Options)!;
        Assert.Equal(2, profile.Revision);
        Assert.True(profile.Overrides.ContainsKey(S0OptionIds.WallpaperPlaybackRate));
        Assert.Equal(1.5, profile.Overrides[S0OptionIds.WallpaperPlaybackRate].GetDouble());
        var binding = after.Bindings.Single(item => item.Surface == Surfaces.Wallpaper);
        var external = TestJson.Parse(env.External(Surfaces.Wallpaper));
        Assert.Equal(binding.ConfigDigest, external.GetProperty("configDigest").GetString());
    }

    /// <summary>断言 op/pre 日志均已落盘：op 为 Committed，pre 中记录修改前的 Profile revision 1。</summary>
    private static void AssertOpJournal(TestEnv env, object result)
    {
        var opId = result.GetType().GetProperty("opId")!.GetValue(result)!.ToString()!;
        var opPath = env.StatePath("ops", opId + ".json");
        var prePath = env.StatePath("ops", opId + ".pre.json");
        Assert.True(File.Exists(opPath));
        Assert.True(File.Exists(prePath));
        var op = TestJson.ReadElement(opPath);
        Assert.Equal("Committed", op.GetProperty("state").GetString());
        var pre = TestJson.ReadElement(prePath);
        Assert.Equal(1, pre.GetProperty("profile").GetProperty("revision").GetInt32());
    }
}

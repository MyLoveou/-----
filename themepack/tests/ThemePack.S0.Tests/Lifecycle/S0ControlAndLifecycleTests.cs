using System.Text.Json;
using ThemePack.Core;
using ThemePack.Supervisor;
using Xunit;

namespace ThemePack.S0.Tests;

/// <summary>S0 控制与生命周期测试：控制管道鉴权、并发 Apply 忙碌、停用/重启用、恢复基线、卸载、重启恢复与指标采集。</summary>
public class S0ControlAndLifecycleTests
{
    /// <summary>场景：控制管道拒绝错误令牌，正确令牌可应用 A 并读到 2 个 worker，日志全程不出现令牌与管道名。</summary>
    [Fact]
    public async Task ControlPipe_RejectsWrongToken_AcceptsAuthedCalls_AndNeverLogsToken()
    {
        await using var env = await TestEnv.CreateAsync(control: true);
        await Assert.ThrowsAsync<ThemePackException>(async () =>
        {
            await using var bad = await ControlClient.ConnectAsync(env.Sup.ControlPipeName, "definitely-wrong-token");
        });
        Assert.DoesNotContain(env.Sup.ControlToken, SharedFile.ReadAllText(env.LogPath));

        await using var client = await ControlClient.ConnectAsync(env.Sup.ControlPipeName, env.Sup.ControlToken);
        var status0 = await client.RequestRawAsync("status.get");
        Assert.True(TestJson.HasNoActive(status0!.Value));

        var applied = await client.RequestRawAsync("apply.start", new ApplyParams { ThemeId = S0Themes.A.ThemeId });
        Assert.True(applied!.Value.GetProperty("committed").GetBoolean());
        var status1 = await client.RequestRawAsync("status.get");
        Assert.Equal(S0Themes.A.Generation, TestJson.ActiveGeneration(status1!.Value));
        Assert.Equal(2, status1.Value.GetProperty("workerCount").GetInt32());

        var logAfter = SharedFile.ReadAllText(env.LogPath);
        Assert.DoesNotContain(env.Sup.ControlToken, logAfter);
        Assert.DoesNotContain(env.Sup.ControlPipeName, logAfter);
    }

    /// <summary>场景：B 提交挂起期间第二个 Apply 得到可重试的 ApplyBusy；首个 Apply 最终失败并回滚到 A。</summary>
    [Fact]
    public async Task SetUpAndSecondConcurrentApply_GetsBusy_WhileFirstFailsCleanly()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        env.Options.Faults[$"widgets@{S0Themes.B.Generation}"] = FakeFaults.CommitHang;
        var first = env.Sup.ApplyAsync(S0Themes.B.ThemeId);
        await env.WaitForLogAsync("worker.commit.sending", count: 4, timeoutMs: 6000);

        var busy = await Assert.ThrowsAsync<ThemePackException>(() => env.Sup.ApplyAsync(S0Themes.A.ThemeId));
        Assert.Equal(ErrorCodes.ApplyBusy, busy.Error.Code);
        Assert.True(busy.Error.Retryable);

        var failed = await Assert.ThrowsAsync<ThemePackException>(() => first);
        Assert.Equal(ErrorCodes.WorkerCommitFailed, failed.Error.Code);
        Assert.Equal(S0Themes.A.Generation, env.Sup.Active!.Generation);
        Assert.Null(env.Sup.Previous);
        Assert.Contains(S0Themes.A.Generation, env.External(Surfaces.Wallpaper));
        ApplyAssertions.AssertTwoWorkers(env);
    }

    /// <summary>场景：停用保留 Active/Profile/基线但关闭 enabled 并清空 worker；重新应用 A 后启用、epoch 再递增且 Profile 文本不变。</summary>
    [Fact]
    public async Task Disable_ThenReenable_PreservesProfileAndBaseline()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        var before = env.Sup.Active!;
        var profileBefore = env.ProfileText(S0Themes.A.ThemeId);

        await env.Sup.DisableAsync();
        AssertDisabled(env, before, profileBefore);

        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        var reenabled = env.Sup.Active!;
        Assert.True(reenabled.Enabled);
        Assert.Equal(before.StateEpoch + 2, reenabled.StateEpoch);
        Assert.Equal(2, env.Sup.SnapshotWorkers().Count);
        Assert.Equal(profileBefore, env.ProfileText(S0Themes.A.ThemeId));
    }

    /// <summary>场景：用户手动改壁纸后恢复基线先报冲突；确认覆盖后 Active/Previous 清空、外部状态恢复主题前内容、基线保留且 Profile 保留。</summary>
    [Fact]
    public async Task RestoreBaseline_ConflictNeedsConfirmation_ThenRestoresPreThemeExternal()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        // 模拟用户在主题之外手动修改壁纸
        File.WriteAllText(env.ScopePath("external", "wallpaper.json"), "{\"surface\":\"wallpaper\",\"generation\":\"user-manual-change\"}");

        var conflict = await Assert.ThrowsAsync<ThemePackException>(() => env.Sup.RestoreBaselineAsync(new RestoreBaselineParams()));
        Assert.Equal(ErrorCodes.ApplyBaselineConflict, conflict.Error.Code);
        Assert.Equal(S0Themes.A.Generation, env.Sup.Active!.Generation);
        Assert.Contains("user-manual-change", env.External(Surfaces.Wallpaper));

        await env.Sup.RestoreBaselineAsync(new RestoreBaselineParams { AllowOverwriteExternal = true });
        Assert.Null(env.Sup.Active);
        Assert.Null(env.Sup.Previous);
        Assert.Empty(env.Sup.SnapshotWorkers());
        Assert.False(File.Exists(env.StatePath("active.1.json")));
        Assert.False(File.Exists(env.StatePath("previous.1.json")));
        Assert.Contains("pre-theme", env.External(Surfaces.Wallpaper));
        Assert.Contains("pre-theme", env.External(Surfaces.Widgets));
        Assert.NotNull(env.Sup.Baseline);
        Assert.True(env.ProfileExists(S0Themes.A.ThemeId));
    }

    /// <summary>场景：卸载时移除 A 的 Profile 但保留基线；再次应用 B 后卸载选择保留 Profile，并给出 removeProfile-false 原因。</summary>
    [Fact]
    public async Task Uninstall_RemoveProfile_AndKeepProfileVariants()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        var removal = await env.Sup.UninstallAsync(new UninstallParams { RemoveProfile = true });
        Assert.Null(env.Sup.Active);
        Assert.Null(env.Sup.Previous);
        Assert.False(env.ProfileExists(S0Themes.A.ThemeId));
        Assert.NotNull(env.Sup.Baseline);
        Assert.True(File.Exists(env.StatePath("baseline.json")));
        Assert.Empty(env.Sup.SnapshotWorkers());
        var removalJson = JsonSerializer.SerializeToElement(removal);
        Assert.False(removalJson.GetProperty("profileRetained").GetBoolean());
        Assert.True(removalJson.GetProperty("baselineRetained").GetBoolean());

        // 再次应用 B，然后卸载时选择保留 Profile
        await env.Sup.ApplyAsync(S0Themes.B.ThemeId);
        var retained = await env.Sup.UninstallAsync(new UninstallParams { RemoveProfile = false });
        Assert.Null(env.Sup.Active);
        Assert.True(env.ProfileExists(S0Themes.B.ThemeId));
        var retainedJson = JsonSerializer.SerializeToElement(retained);
        Assert.True(retainedJson.GetProperty("profileRetained").GetBoolean());
        Assert.Equal("removeProfile-false", retainedJson.GetProperty("profileRetentionReason").GetString());
    }

    /// <summary>场景：Supervisor 重启后从磁盘恢复 Active=B 与 Previous=A，并恢复 B 的 2 个存活 worker；随后回滚到 A 仍正常。</summary>
    [Fact]
    public async Task SupervisorRestart_ReloadsPersistedActiveAndPrevious_ThenRollbackWorks()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        await env.Sup.ApplyAsync(S0Themes.B.ThemeId);
        Assert.Equal(S0Themes.B.Generation, env.Sup.Active!.Generation);
        Assert.Equal(S0Themes.A.Generation, env.Sup.Previous!.Active.Generation);

        await env.RestartAsync();
        Assert.Equal(S0Themes.B.Generation, env.Sup.Active!.Generation);
        Assert.Equal(S0Themes.A.Generation, env.Sup.Previous!.Active.Generation);
        // 重启后应为持久化的 Active 代恢复存活 worker
        var workers = env.Sup.SnapshotWorkers();
        Assert.Equal(2, workers.Count);
        Assert.All(workers, worker => { Assert.True(worker.IsAlive); Assert.Equal(S0Themes.B.Generation, worker.Generation); });
        Assert.NotNull(env.Sup.Baseline);
        Assert.Contains("supervisor.started", File.ReadAllText(env.Sup.SupervisorLogPath));

        await env.Sup.RollbackAsync();
        Assert.Equal(S0Themes.A.Generation, env.Sup.Active!.Generation);
        Assert.Equal(S0Themes.B.Generation, env.Sup.Previous!.Active.Generation);
        Assert.Equal(2, env.Sup.SnapshotWorkers().Count);
        Assert.Contains(S0Themes.A.Generation, env.External(Surfaces.Wallpaper));
    }

    /// <summary>场景：采集指标 CSV 应包含表头、1 行 supervisor 与 2 行 worker，并带工作集/私有字节/CPU 时间列。</summary>
    [Fact]
    public async Task ProcessMetrics_CaptureSupervisorAndWorkers()
    {
        await using var env = await TestEnv.CreateAsync();
        await env.Sup.ApplyAsync(S0Themes.A.ThemeId);
        env.Sup.CaptureMetrics("after-apply-a");
        Assert.True(File.Exists(env.Sup.MetricsPath));
        var lines = File.ReadAllLines(env.Sup.MetricsPath);
        Assert.Equal(4, lines.Length); // 表头 + supervisor + 2 个 worker
        Assert.Contains(lines, line => line.Contains(",supervisor,"));
        Assert.Equal(2, lines.Count(line => line.Contains(",worker,")));
        Assert.Contains("workingSetBytes", lines[0]);
        Assert.Contains("privateBytes", lines[0]);
        Assert.Contains("cpuTotalMs", lines[0]);
    }

    /// <summary>断言停用后的状态：enabled=false、epoch 递增、Generation 不变、worker 清零、外部状态与 Profile/基线保留。</summary>
    private static void AssertDisabled(TestEnv env, ActiveState before, string profileBefore)
    {
        var disabled = env.Sup.Active!;
        Assert.False(disabled.Enabled);
        Assert.Equal(before.StateEpoch + 1, disabled.StateEpoch);
        Assert.Equal(S0Themes.A.Generation, disabled.Generation);
        Assert.Empty(env.Sup.SnapshotWorkers());
        Assert.Contains(S0Themes.A.Generation, env.External(Surfaces.Wallpaper));
        Assert.Equal(profileBefore, env.ProfileText(S0Themes.A.ThemeId));
        Assert.NotNull(env.Sup.Baseline);
        Assert.True(File.Exists(env.StatePath("baseline.json")));
    }
}

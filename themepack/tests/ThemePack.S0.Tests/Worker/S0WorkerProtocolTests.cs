using System.Text.Json;
using ThemePack.Core;
using ThemePack.Supervisor;
using Xunit;

namespace ThemePack.S0.Tests;

/// <summary>Worker 直连协议测试：不经过 Supervisor，直接驱动 WorkerProcess 走完整生命周期。</summary>
public class S0WorkerProtocolTests
{
    /// <summary>场景：直连 WorkerProcess 依次执行 Describe/Prepare/Commit/WaitForFirstFrame/Pause/Resume/Rollback/Stop，验证外部写入与 cleared 标记。</summary>
    [Fact]
    public async Task WorkerDirectProtocol_PrepareCommitPauseResumeRollbackStop()
    {
        using var temp = TempDirectory.Create("themepack-s0-worker-");
        var root = temp.Path;
        var plan = CreatePlan(root);
        await using var worker = new WorkerProcess(CreateOptions(root), plan);
        await worker.StartAsync();
        await worker.DescribeAsync("tx-direct");
        await worker.PrepareAsync(plan, "tx-direct");
        await worker.CommitAsync(plan.Generation, plan.RouteId, plan.ConfigDigest, "tx-direct");
        await worker.WaitForFirstFrameAsync(plan.Generation);
        Assert.Equal(plan.Generation, ExternalGeneration(root));

        await worker.PauseAsync(new List<string> { "fullscreen:1" }, "sys-test");
        await worker.ResumeAsync(new List<string>(), "sys-test");
        await worker.RollbackAsync(new RollbackPayload { Generation = plan.Generation, Restore = null, Reason = "test-clear" }, "tx-direct");
        var cleared = TestJson.Parse(File.ReadAllText(Path.Combine(root, "external", "wallpaper.json")));
        Assert.True(cleared.TryGetProperty("cleared", out var clearedFlag) && clearedFlag.GetBoolean());
        await worker.StopAsync();
        Assert.False(worker.IsAlive);
    }

    /// <summary>在临时根下写入直连测试配置，并构造指向它的 wallpaper WorkerPlan。</summary>
    private static WorkerPlan CreatePlan(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, "external"));
        Directory.CreateDirectory(Path.Combine(root, "logs"));
        var configPath = Path.Combine(root, "config.json");
        var config = new
        {
            themeId = "direct.test",
            themeVersion = "1.0.0",
            generation = "sha256:" + new string('a', 64),
            surface = "wallpaper",
            presetId = "dark",
            options = new { },
        };
        File.WriteAllText(configPath, JsonSerializer.Serialize(config));
        return new WorkerPlan
        {
            Surface = Surfaces.Wallpaper,
            ProviderId = "fake.wallpaper",
            ProviderVersion = "0.1.0",
            Generation = config.generation,
            ThemeId = config.themeId,
            ThemeVersion = config.themeVersion,
            RouteId = "fake",
            PresetId = "dark",
            PackRoot = root,
            ConfigPath = configPath,
            ConfigDigest = TpJson.Sha256Prefixed(File.ReadAllText(configPath)),
            LogPath = Path.Combine(root, "logs", "worker.log"),
        };
    }

    /// <summary>构造直连 worker 使用的 SupervisorOptions：不启动控制服务器，并指定各阶段超时。</summary>
    private static SupervisorOptions CreateOptions(string root) => new()
    {
        DataRoot = root,
        StartControlServer = false,
        HandshakeTimeout = TimeSpan.FromSeconds(4),
        PrepareTimeout = TimeSpan.FromSeconds(2),
        CommitTimeout = TimeSpan.FromSeconds(1),
        FirstFrameTimeout = TimeSpan.FromSeconds(1),
    };

    /// <summary>读取 worker 直连写入的 external/wallpaper.json 中的 generation 字段。</summary>
    private static string? ExternalGeneration(string root)
    {
        var external = TestJson.Parse(File.ReadAllText(Path.Combine(root, "external", "wallpaper.json")));
        return external.GetProperty("generation").GetString();
    }
}

using System.Diagnostics;
using ThemePack.Core;
using ThemePack.Supervisor;
using Xunit;

namespace ThemePack.S0.Tests;

/// <summary>独立 Supervisor 宿主进程测试：真实可执行文件经控制管道应用主题，并通过 app.exit 干净退出。</summary>
public class S0ProcessHostTests
{
    /// <summary>场景：启动独立宿主，就绪行报告的数据根与临时目录一致；经控制管道应用 A 并读到 2 个 worker；app.exit 后退出码 0、日志无令牌、无残留进程。</summary>
    [Fact]
    public async Task StandaloneHost_AcceptsControlPipe_AppliesTheme_AndExitsCleanlyViaAppExit()
    {
        using var temp = TempDirectory.Create("themepack-s0-host-");
        var host = await SupervisorHost.StartAsync(temp.Path, readyTimeoutMs: 12000);
        try
        {
            Assert.Equal(temp.Path, host.DataRoot, ignoreCase: true);
            Assert.False(string.IsNullOrWhiteSpace(host.ControlToken));
            await ApplyAndExitAsync(host);
            await AssertHostExitedCleanlyAsync(host, temp.Path);
        }
        catch
        {
            var error = await host.ReadStandardErrorAsync();
            if (!string.IsNullOrWhiteSpace(error)) Console.Error.WriteLine(error);
            throw;
        }
        finally
        {
            host.Dispose();
        }
    }

    /// <summary>连接宿主控制管道，应用 A 并断言状态，然后发送 app.exit 并等待进程以 0 退出。</summary>
    private static async Task ApplyAndExitAsync(SupervisorHostInfo host)
    {
        await using var client = await ControlClient.ConnectAsync(host.ControlPipe, host.ControlToken);
        var applied = await client.RequestRawAsync("apply.start", new ApplyParams { ThemeId = S0Themes.A.ThemeId });
        Assert.True(applied!.Value.GetProperty("committed").GetBoolean());
        var status = (await client.RequestRawAsync("status.get"))!.Value;
        Assert.Equal(S0Themes.A.Generation, TestJson.ActiveGeneration(status));
        Assert.Equal(2, status.GetProperty("workerCount").GetInt32());

        var exit = await client.RequestRawAsync("app.exit");
        Assert.True(exit!.Value.GetProperty("exiting").GetBoolean());
        await TestProcesses.WaitForExitAsync(host.Process, 15000);
        Assert.Equal(0, host.Process.ExitCode);
    }

    /// <summary>断言退出后的日志不含控制令牌，且等待片刻后系统中不再有本次运行的 Supervisor 进程。</summary>
    private static async Task AssertHostExitedCleanlyAsync(SupervisorHostInfo host, string root)
    {
        var log = SharedFile.ReadAllText(Path.Combine(root, "logs", "supervisor.log"));
        Assert.DoesNotContain(host.ControlToken, log);
        // 宿主优雅退出后不应再残留本次运行的 Supervisor 进程
        await Task.Delay(150);
        Assert.DoesNotContain(host.Process.Id, Process.GetProcessesByName("ThemePack.Supervisor").Select(process => process.Id));
    }
}

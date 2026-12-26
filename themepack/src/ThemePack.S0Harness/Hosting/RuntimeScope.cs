using ThemePack.Supervisor;

namespace ThemePack.S0Harness;

/// <summary>托管的 Supervisor 运行时作用域：以 harness 固定超时选项启动，并在释放时尽力停止与清理。</summary>
public sealed class RuntimeScope : IAsyncDisposable
{
    /// <summary>本次运行使用的数据根。</summary>
    public string Root { get; }

    /// <summary>已启动的 Supervisor 运行时。</summary>
    public SupervisorRuntime Runtime { get; }

    /// <summary>保存数据根与已启动的运行时。</summary>
    private RuntimeScope(string root, SupervisorRuntime runtime)
    {
        Root = root;
        Runtime = runtime;
    }

    /// <summary>在指定数据根上启动带控制管道的 SupervisorRuntime，并应用 harness 固定的超时选项。</summary>
    public static async Task<RuntimeScope> StartAsync(string root)
    {
        var runtime = new SupervisorRuntime(CreateOptions(root));
        await runtime.StartAsync();
        return new RuntimeScope(root, runtime);
    }

    /// <summary>构造 harness 使用的 Supervisor 选项：开启控制管道并缩短各阶段超时。</summary>
    private static SupervisorOptions CreateOptions(string root) => new()
    {
        DataRoot = root,
        StartControlServer = true,
        HandshakeTimeout = TimeSpan.FromSeconds(4),
        PrepareTimeout = TimeSpan.FromSeconds(2),
        CommitTimeout = TimeSpan.FromSeconds(1.5),
        FirstFrameTimeout = TimeSpan.FromSeconds(1),
        StopTimeout = TimeSpan.FromMilliseconds(800),
    };

    /// <summary>先尽力停止再释放运行时；清理阶段的异常不向外传播，保证证据写入继续。</summary>
    public async ValueTask DisposeAsync()
    {
        try { await Runtime.StopAsync(); } catch { }
        try { await Runtime.DisposeAsync(); } catch { }
    }
}

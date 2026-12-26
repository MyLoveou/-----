using System.IO.Pipes;
using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>
/// S0 fake worker 进程入口（仅测试替身，不接真实 provider/桌面/IME）。
/// Supervisor 拥有命名管道服务端，本进程是客户端；启动故障检查先于配置加载与连接。
/// </summary>
internal static class Program
{
    /// <summary>连接 Supervisor 管道的超时秒数。</summary>
    private const int ConnectTimeoutSeconds = 5;

    /// <summary>进程入口：启动故障检查 → 加载配置 → 打开日志 → 连接管道 → 运行会话。</summary>
    /// <param name="args">命令行参数（S0 不使用，全部配置来自环境变量）。</param>
    /// <returns>进程退出码：0 正常 stop、1 管道关闭、2 启动失败、4 坏行、13 crash-before-commit。</returns>
    private static async Task<int> Main(string[] args)
    {
        // Startup fault injection is checked before anything else: no connection, no external writes.
        var earlyFault = EnvReader.Get(FakeWorkerEnv.Fault);
        if (string.Equals(earlyFault, FakeFaults.CrashOnStart, StringComparison.Ordinal))
        {
            Console.Error.WriteLine("fake-worker: fault crash-on-start; exiting 2 without connecting");
            return WorkerExitCodes.StartupFailure;
        }

        if (!FakeWorkerOptions.TryLoad(out var options, out var error) || options is null)
        {
            Console.Error.WriteLine("fake-worker: " + error);
            return WorkerExitCodes.StartupFailure;
        }

        using var log = new WorkerLog(options.LogPath, options.Secrets);
        LogStartup(log, options);

        var store = new ExternalStateStore(options.ExternalDir, options.Surface, log);
        using var pipe = new NamedPipeClientStream(".", options.Pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
        if (!await TryConnectAsync(pipe, log).ConfigureAwait(false)) return WorkerExitCodes.StartupFailure;

        log.Info("connect", "connected to supervisor pipe");
        var session = new FakeWorkerSession(options, pipe, store, log);
        return await session.RunAsync().ConfigureAwait(false);
    }

    /// <summary>记录启动摘要日志（只含配置身份字段，不含管道名或敏感值）。</summary>
    /// <param name="log">日志器。</param>
    /// <param name="options">已加载的 worker 配置。</param>
    private static void LogStartup(WorkerLog log, FakeWorkerOptions options)
    {
        log.Info("startup", "fake worker starting",
            ("workerId", options.WorkerId),
            ("bootId", options.BootId),
            ("surface", options.Surface),
            ("providerId", options.ProviderId),
            ("providerVersion", options.ProviderVersion),
            ("role", options.Role),
            ("pid", Environment.ProcessId),
            ("fault", options.Fault ?? "none"));
    }

    /// <summary>在 5 秒内连接命名管道；失败时只记录异常类型（异常 message 可能含管道名）并返回 false。</summary>
    /// <param name="pipe">命名管道客户端。</param>
    /// <param name="log">日志器。</param>
    /// <returns>连接成功时为 true。</returns>
    private static async Task<bool> TryConnectAsync(NamedPipeClientStream pipe, WorkerLog log)
    {
        try
        {
            using var connectCts = new CancellationTokenSource(TimeSpan.FromSeconds(ConnectTimeoutSeconds));
            await pipe.ConnectAsync(connectCts.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            // Exception messages from pipe APIs may contain the pipe name; log only the type.
            log.Error("connect", "could not connect to the supervisor pipe within 5s", ("error", ex.GetType().Name));
            return false;
        }
    }
}

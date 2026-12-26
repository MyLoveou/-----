using System.Diagnostics;
using System.Text.Json;
using ThemePack.Core;
using ThemePack.Supervisor;
using Xunit;

namespace ThemePack.S0.Tests;

/// <summary>每个测试独立的临时数据根与 SupervisorRuntime；通过真实命名管道驱动真实 fake worker 子进程。
/// 不触碰宿主壁纸/输入法/注册表，所有写入都发生在临时数据根下。</summary>
public sealed class TestEnv : IAsyncDisposable
{
    /// <summary>本测试实例使用的临时数据根绝对路径。</summary>
    public string Root { get; }

    /// <summary>创建 SupervisorRuntime 时使用的选项；测试可在运行中修改故障表等配置。</summary>
    public SupervisorOptions Options { get; }

    /// <summary>当前运行的 SupervisorRuntime；RestartAsync 会替换为重新启动的新实例。</summary>
    public SupervisorRuntime Sup { get; private set; } = null!;

    /// <summary>supervisor 日志文件路径（Root/logs/supervisor.log）。</summary>
    public string LogPath => ScopePath("logs", "supervisor.log");

    /// <summary>最近一次落盘事务的 txId；没有事务文件时返回空字符串。</summary>
    public string LastTxId
    {
        get
        {
            var directory = Path.Combine(Root, "transactions");
            if (!Directory.Exists(directory)) return "";
            var latest = Directory.GetFiles(directory, "tx-*.json")
                .Where(file => !file.EndsWith(".pre.json", StringComparison.Ordinal))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
            return latest == null ? "" : Path.GetFileNameWithoutExtension(latest);
        }
    }

    /// <summary>保存临时数据根与 Supervisor 选项。</summary>
    private TestEnv(string root, SupervisorOptions options)
    {
        Root = root;
        Options = options;
    }

    /// <summary>在系统临时目录下创建唯一数据根、启动 SupervisorRuntime，并返回就绪的测试环境。</summary>
    public static async Task<TestEnv> CreateAsync(Action<SupervisorOptions>? configure = null, bool control = true)
    {
        var root = Path.Combine(Path.GetTempPath(), "themepack-s0-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var options = CreateOptions(root, control);
        configure?.Invoke(options);
        var env = new TestEnv(root, options);
        env.Sup = new SupervisorRuntime(options);
        await env.Sup.StartAsync();
        return env;
    }

    /// <summary>构造测试用的 Supervisor 选项：收紧各阶段超时并可选开启控制管道。</summary>
    private static SupervisorOptions CreateOptions(string root, bool control) => new()
    {
        DataRoot = root,
        StartControlServer = control,
        HandshakeTimeout = TimeSpan.FromSeconds(4),
        PrepareTimeout = TimeSpan.FromMilliseconds(1500),
        CommitTimeout = TimeSpan.FromMilliseconds(1200),
        FirstFrameTimeout = TimeSpan.FromMilliseconds(700),
        HealthTimeout = TimeSpan.FromMilliseconds(1000),
        RequestTimeout = TimeSpan.FromSeconds(2),
        StopTimeout = TimeSpan.FromMilliseconds(800),
    };

    /// <summary>停止并释放当前运行时，再以相同数据根与选项启动新实例，用于重启恢复测试。</summary>
    public async Task RestartAsync()
    {
        await Sup.StopAsync();
        await Sup.DisposeAsync();
        Sup = new SupervisorRuntime(Options);
        await Sup.StartAsync();
    }

    /// <summary>读取 data-root/external/&lt;surface&gt;.json 的外部状态文本。</summary>
    public string External(string surface) => File.ReadAllText(ScopePath("external", surface + ".json"));

    /// <summary>读取已落盘的基线 state/baseline.json 文本。</summary>
    public string BaselineText() => File.ReadAllText(StatePath("baseline.json"));

    /// <summary>读取已落盘的 Active state/active.1.json 文本。</summary>
    public string ActiveText() => File.ReadAllText(StatePath("active.1.json"));

    /// <summary>读取已落盘的 Previous state/previous.1.json 文本。</summary>
    public string PreviousText() => File.ReadAllText(StatePath("previous.1.json"));

    /// <summary>读取指定主题默认 Profile 的落盘文本。</summary>
    public string ProfileText(string themeId) => File.ReadAllText(ProfilePath(themeId));

    /// <summary>判断指定主题默认 Profile 是否已落盘。</summary>
    public bool ProfileExists(string themeId) => File.Exists(ProfilePath(themeId));

    /// <summary>拼接数据根下任意相对路径段。</summary>
    public string ScopePath(params string[] segments) => Path.Combine(new[] { Root }.Concat(segments).ToArray());

    /// <summary>拼接 data-root/state 下的路径段。</summary>
    public string StatePath(params string[] segments) => Path.Combine(new[] { Root, "state" }.Concat(segments).ToArray());

    /// <summary>返回指定主题默认 Profile 的落盘路径。</summary>
    public string ProfilePath(string themeId) => ScopePath("profiles", themeId, "default.json");

    /// <summary>返回指定事务日志的落盘路径。</summary>
    public string TransactionPath(string txId) => ScopePath("transactions", txId + ".json");

    /// <summary>读取并解析最近一次事务日志（LastTxId 对应文件）的根元素。</summary>
    public JsonElement TransactionJournal() => TestJson.ReadElement(TransactionPath(LastTxId));

    /// <summary>等待 supervisor 日志中出现至少 count 行指定事件；超时抛出带日志尾部的 xUnit 失败。</summary>
    public Task WaitForLogAsync(string eventName, int count = 1, int timeoutMs = 5000)
        => LogWaiter.WaitForEventAsync(LogPath, eventName, count, timeoutMs);

    /// <summary>停止并释放运行时，随后尽力递归删除临时数据根（调试器附加时保留现场）。</summary>
    public async ValueTask DisposeAsync()
    {
        try { await Sup.StopAsync(); } catch { }
        try { await Sup.DisposeAsync(); } catch { }
        if (Debugger.IsAttached) return;
        try
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, true);
        }
        catch { }
    }
}

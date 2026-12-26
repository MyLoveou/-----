using ThemePack.Core;

namespace ThemePack.Supervisor.Hosting;

/// <summary>独立宿主的命令行参数：解析数据根目录与故障注入表，并据此构造 Supervisor 运行选项。</summary>
internal sealed class HostArguments
{
    /// <summary>数据根目录；未传 <c>--data-root</c> 时使用系统临时目录下的一次性目录。</summary>
    internal string DataRoot { get; private set; } = Path.Combine(Path.GetTempPath(), "themepack-s0-supervisor-" + Ids.NewNonce()[..8]);

    /// <summary>从 <c>--faults</c> 解析出的故障注入表，键为 surface@generation 或 surface@别名。</summary>
    internal Dictionary<string, string> Faults { get; } = new();

    /// <summary>解析命令行参数，支持 <c>--data-root &lt;dir&gt;</c> 与 <c>--faults a=b;c=d</c> 两种选项。</summary>
    /// <param name="args">进程启动参数。</param>
    /// <returns>解析完成的宿主参数。</returns>
    internal static HostArguments Parse(string[] args)
    {
        var parsed = new HostArguments();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--data-root" && i + 1 < args.Length) parsed.DataRoot = args[++i];
            else if (args[i] == "--faults" && i + 1 < args.Length) parsed.AddFaults(args[++i]);
        }
        return parsed;
    }

    /// <summary>把宿主参数转换为 Supervisor 运行选项，并设置独立宿主的固定超时。</summary>
    /// <returns>可直接交给 <c>SupervisorRuntime</c> 的运行选项。</returns>
    internal SupervisorOptions ToOptions()
    {
        var options = new SupervisorOptions
        {
            DataRoot = DataRoot,
            StartControlServer = true,
            HandshakeTimeout = SupervisorDefaults.HostHandshakeTimeout,
            PrepareTimeout = SupervisorDefaults.HostPrepareTimeout,
            CommitTimeout = SupervisorDefaults.HostCommitTimeout,
            FirstFrameTimeout = SupervisorDefaults.HostFirstFrameTimeout,
            StopTimeout = SupervisorDefaults.HostStopTimeout,
        };
        foreach (var kv in Faults) options.Faults[kv.Key] = kv.Value;
        return options;
    }

    /// <summary>把分号分隔的故障对列表解析进故障表，忽略空项与不含等号的项。</summary>
    /// <param name="spec">形如 <c>wallpaper@a=crashOnStart;widgets@*=hangCommit</c> 的故障配置。</param>
    private void AddFaults(string spec)
    {
        foreach (var pair in spec.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split('=', 2);
            if (kv.Length == 2) Faults[kv[0]] = kv[1];
        }
    }
}

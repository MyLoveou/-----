namespace ThemePack.S0Harness;

/// <summary>解析后的 S0 harness 命令行参数：输出目录、运行上下文与虚拟机标记。</summary>
public sealed class HarnessArguments
{
    /// <summary>证据输出目录的绝对路径。</summary>
    public string OutDir { get; }

    /// <summary>本次运行上下文（host 或 vm），保持命令行值的小写形式。</summary>
    public string RunContext { get; }

    /// <summary>是否以 Hyper-V guest 上下文运行；决定报告状态与已知限制文案。</summary>
    public bool IsVm { get; }

    /// <summary>保存解析后的输出目录、运行上下文与虚拟机标记。</summary>
    private HarnessArguments(string outDir, string runContext, bool isVm)
    {
        OutDir = outDir;
        RunContext = runContext;
        IsVm = isVm;
    }

    /// <summary>从命令行解析 --out 与 --context；未提供时沿用默认证据目录与 host 上下文。</summary>
    public static HarnessArguments Parse(string[] args)
    {
        var outValue = ValueAfter(args, "--out");
        var outDir = outValue != null ? Path.GetFullPath(outValue) : DefaultOutDir();
        var runContext = ValueAfter(args, "--context")?.ToLowerInvariant() ?? "host";
        return new HarnessArguments(outDir, runContext, runContext == "vm");
    }

    /// <summary>返回指定开关后的第一个参数值；开关缺值或未出现时返回 null。</summary>
    private static string? ValueAfter(string[] args, string flag)
    {
        var index = Array.IndexOf(args, flag);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    /// <summary>生成默认输出目录：仓库根下 experiments/poc-s0/evidence/时间戳。</summary>
    private static string DefaultOutDir()
        => Path.Combine(RepoRootLocator.Find(), "experiments", "poc-s0", "evidence", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
}

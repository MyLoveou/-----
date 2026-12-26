namespace ThemePack.S0Harness;

/// <summary>一次 harness 运行使用的证据输出目录与两个隔离数据根（主流程与故障注入）。</summary>
public sealed class HarnessPaths
{
    /// <summary>证据输出目录的绝对路径。</summary>
    public string OutDir { get; }

    /// <summary>主流程场景的数据根：OutDir/data-root。</summary>
    public string DataRoot { get; }

    /// <summary>故障注入场景的数据根：OutDir/fault-root。</summary>
    public string FaultRoot { get; }

    /// <summary>输出目录中是否已存在任一数据根；存在时必须拒绝复用旧输出目录。</summary>
    public bool HasExistingScopes => Directory.Exists(DataRoot) || Directory.Exists(FaultRoot);

    /// <summary>保存输出目录并派生主流程与故障注入的数据根路径。</summary>
    private HarnessPaths(string outDir)
    {
        OutDir = outDir;
        DataRoot = Path.Combine(outDir, "data-root");
        FaultRoot = Path.Combine(outDir, "fault-root");
    }

    /// <summary>创建证据输出目录（已存在时复用）并返回派生出的路径集合。</summary>
    public static HarnessPaths Create(string outDir)
    {
        Directory.CreateDirectory(outDir);
        return new HarnessPaths(outDir);
    }
}

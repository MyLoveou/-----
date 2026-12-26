using ThemePack.Supervisor;

namespace ThemePack.S0Harness;

/// <summary>把运行时指标、日志与顶层状态复制到证据目录，保持既有证据文件名与脱敏约定。</summary>
public static class EvidenceCopier
{
    /// <summary>采集指标并复制为证据目录中的 metrics-*.csv 文件。</summary>
    public static void CopyMetrics(SupervisorRuntime runtime, string outDir, string label, string fileName)
    {
        runtime.CaptureMetrics(label);
        File.Copy(runtime.MetricsPath, Path.Combine(outDir, fileName), true);
    }

    /// <summary>将 supervisor 日志复制到证据目录的指定文件名。</summary>
    public static void CopyLog(SupervisorRuntime runtime, string outDir, string fileName)
        => File.Copy(runtime.SupervisorLogPath, Path.Combine(outDir, fileName), true);

    /// <summary>复制主流程的顶层状态文件；控制令牌替换为脱敏占位文本后以 control.token.redacted 输出。</summary>
    public static void CopyHappyState(string dataRoot, string outDir)
    {
        foreach (var relativePath in new[] { "state/active.1.json", "state/previous.1.json", "state/baseline.json", "state/control.token" })
        {
            var source = Path.Combine(dataRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(source)) continue;
            var isToken = relativePath == "state/control.token";
            var destination = Path.Combine(outDir, isToken ? "control.token.redacted" : "happy-" + relativePath.Replace('/', '-'));
            if (isToken) File.WriteAllText(destination, "<redacted>");
            else File.Copy(source, destination, true);
        }
    }
}

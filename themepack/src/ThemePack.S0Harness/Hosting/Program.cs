namespace ThemePack.S0Harness;

/// <summary>S0 证据 harness 入口：解析参数、依次运行主流程与故障注入场景、写入报告并返回退出码。
/// 仅生成本地开发证据，不触碰宿主壁纸/输入法/注册表，也不声明 VM/M0-G1 证据。</summary>
public static class Program
{
    /// <summary>运行 S0 harness；全部检查通过返回 0，存在失败检查返回 1，输出目录已含数据根返回 2。</summary>
    public static async Task<int> Main(string[] args)
    {
        var arguments = HarnessArguments.Parse(args);
        var paths = HarnessPaths.Create(arguments.OutDir);
        if (paths.HasExistingScopes)
        {
            Console.Error.WriteLine("evidence output already contains data-root/fault-root; choose a new --out");
            return 2;
        }

        var recorder = new CheckRecorder();
        await HappyPathScenario.RunAsync(paths, recorder);
        await FailureScenario.RunAsync(paths, recorder);
        EvidenceHygiene.RedactScopeSecrets(new[] { paths.DataRoot, paths.FaultRoot });
        ReportWriter.Write(paths, recorder, arguments);
        return PrintSummary(recorder, paths.OutDir);
    }

    /// <summary>打印通过数量与证据目录，并根据失败检查数量返回进程退出码。</summary>
    private static int PrintSummary(CheckRecorder recorder, string outDir)
    {
        var failed = recorder.FailedCount;
        Console.WriteLine($"S0 harness: {recorder.Count - failed}/{recorder.Count} checks passed; evidence: {outDir}");
        return failed > 0 ? 1 : 0;
    }
}

using System.Runtime.InteropServices;
using System.Text.Json;
using ThemePack.Core;
using ThemePack.Supervisor;

namespace ThemePack.S0Harness;

/// <summary>组装并写出 report.json；字段与取值语义与既有 S0 evidence 报告保持一致。</summary>
public static class ReportWriter
{
    /// <summary>报告 JSON 序列化选项：缩进、camelCase 属性名与 UnsafeRelaxedJsonEscaping 编码。</summary>
    private static readonly JsonSerializerOptions ReportJson = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>按既有 schema 写出 report.json 到证据输出目录。</summary>
    public static void Write(HarnessPaths paths, CheckRecorder recorder, HarnessArguments arguments)
    {
        var report = new
        {
            schema = "themepack-s0-evidence/v1",
            generatedAt = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
            durationMs = Math.Round(recorder.Elapsed.TotalMilliseconds, 1),
            status = ResolveStatus(recorder, arguments.IsVm),
            stage = arguments.IsVm
                ? "M0 S0 partial prototype (Hyper-V guest run; NOT G1)"
                : "M0 S0 partial prototype (host local sandbox run; NOT VM, NOT G1)",
            runContext = arguments.RunContext,
            environment = BuildEnvironment(),
            dataRoots = new { happy = paths.DataRoot, fault = paths.FaultRoot },
            steps = recorder.Steps,
            checks = recorder.Checks,
            knownLimitations = KnownLimitations.For(arguments.IsVm),
        };
        File.WriteAllText(Path.Combine(paths.OutDir, "report.json"), JsonSerializer.Serialize(report, ReportJson));
    }

    /// <summary>根据检查结果与运行上下文给出报告状态字符串。</summary>
    private static string ResolveStatus(CheckRecorder recorder, bool isVm)
        => !recorder.AllPassed ? "FAIL" : isVm ? "PASS_VM_S0_SCOPE" : "PASS_LOCAL";

    /// <summary>采集机器、用户、系统、运行时、DOTNET_ROOT 与 worker 路径等环境信息。</summary>
    private static object BuildEnvironment()
    {
        var workerRuntime = PathLocator.FindFakeWorker();
        return new
        {
            machine = Environment.MachineName,
            user = Environment.UserName,
            os = RuntimeInformation.OSDescription,
            processArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
            framework = RuntimeInformation.FrameworkDescription,
            dotnetRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "(inherited/private found by PathLocator)",
            sdkPinned = "10.0.405",
            workerRuntime = File.Exists(workerRuntime) ? workerRuntime : null,
        };
    }
}

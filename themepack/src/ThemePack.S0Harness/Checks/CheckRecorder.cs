using System.Diagnostics;
using ThemePack.Core;

namespace ThemePack.S0Harness;

/// <summary>记录本次 harness 的全部检查、步骤与耗时，并在检查失败时立即向标准错误输出诊断。</summary>
public sealed class CheckRecorder
{
    /// <summary>覆盖整个 harness 运行的计时器，用于报告总耗时与各步骤耗时。</summary>
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

    /// <summary>按执行顺序保存的检查结果。</summary>
    private readonly List<CheckResult> _checks = new();

    /// <summary>按执行顺序保存的步骤记录（匿名对象，字段随步骤类型变化）。</summary>
    private readonly List<object> _steps = new();

    /// <summary>全部检查结果，顺序与 report.json 的 checks 数组一致。</summary>
    public IReadOnlyList<CheckResult> Checks => _checks;

    /// <summary>全部步骤记录，顺序与 report.json 的 steps 数组一致。</summary>
    public IReadOnlyList<object> Steps => _steps;

    /// <summary>已记录的检查总数。</summary>
    public int Count => _checks.Count;

    /// <summary>未通过的检查数量。</summary>
    public int FailedCount => _checks.Count(check => !check.Ok);

    /// <summary>是否全部检查均通过；没有检查时按全部通过处理。</summary>
    public bool AllPassed => _checks.All(check => check.Ok);

    /// <summary>整个 harness 运行至今的耗时。</summary>
    public TimeSpan Elapsed => _stopwatch.Elapsed;

    /// <summary>记录一条检查结果；失败时向标准错误输出检查名与详情。</summary>
    public void Check(string name, bool ok, object? detail = null)
    {
        _checks.Add(new CheckResult(name, ok, detail));
        if (!ok) Console.Error.WriteLine("CHECK FAILED: " + name + (detail == null ? "" : " | " + TpJson.Serialize(detail)));
    }

    /// <summary>记录一个步骤（匿名对象）；字段与顺序由调用方按既有报告格式提供。</summary>
    public void AddStep(object step) => _steps.Add(step);

    /// <summary>记录当前计时位置，供随后用 ElapsedSince 计算步骤耗时。</summary>
    public TimeSpan Mark() => _stopwatch.Elapsed;

    /// <summary>以毫秒为单位计算自 mark 起的耗时并保留一位小数，与既有报告一致。</summary>
    public double ElapsedSince(TimeSpan mark) => Math.Round((_stopwatch.Elapsed - mark).TotalMilliseconds, 1);
}

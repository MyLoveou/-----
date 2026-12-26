using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace ThemePack.Supervisor;

/// <summary>进程指标工具：按进程号采样 CPU/内存/句柄/线程数，并把采样行写成固定列顺序的 CSV 文件。</summary>
public static class ProcessMetrics
{
    /// <summary>指标 CSV 的表头列名，与 <c>FormatRow</c> 的列顺序保持一致。</summary>
    private const string CsvHeader = "sampledAt,name,pid,surface,generation,kind,cpuTotalMs,workingSetBytes,privateBytes,handles,threads";

    /// <summary>采样指定进程的指标；进程不存在或访问被拒绝时返回 null。</summary>
    /// <param name="pid">目标进程号。</param>
    /// <param name="name">进程角色名称，例如 supervisor 或 worker。</param>
    /// <param name="surface">可选的 Worker 外观表面。</param>
    /// <param name="generation">可选的 Worker 配置代际。</param>
    /// <param name="kind">可选的进程分类标签。</param>
    /// <returns>采样得到的指标行；采样失败时返回 null。</returns>
    public static ProcessMetric? Sample(int pid, string name, string? surface = null, string? generation = null, string? kind = null)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            return new ProcessMetric
            {
                Name = name,
                Pid = pid,
                CpuTotalMs = Math.Round(p.TotalProcessorTime.TotalMilliseconds, 3),
                WorkingSetBytes = p.WorkingSet64,
                PrivateBytes = p.PrivateMemorySize64,
                Handles = p.HandleCount,
                Threads = p.Threads.Count,
                Surface = surface,
                Generation = generation,
                Kind = kind,
            };
        }
        catch
        {
            return null;
        }
    }

    /// <summary>把指标行写成带表头的 CSV 文件，使用原子写入覆盖旧文件。</summary>
    /// <param name="path">目标 CSV 文件路径。</param>
    /// <param name="rows">要写入的指标行集合。</param>
    public static void WriteCsv(string path, IEnumerable<ProcessMetric> rows)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var sb = new StringBuilder();
        sb.AppendLine(CsvHeader);
        foreach (var r in rows) sb.AppendLine(FormatRow(r));
        AtomicFile.WriteAllText(path, sb.ToString());
    }

    /// <summary>把单条指标行格式化为 CSV 行，字符串字段按需转义，数值使用不变文化格式。</summary>
    /// <param name="r">要格式化的指标行。</param>
    /// <returns>不含换行的 CSV 行文本。</returns>
    private static string FormatRow(ProcessMetric r)
        => string.Join(",", new[]
        {
            r.SampledAt, Csv(r.Name), r.Pid.ToString(), Csv(r.Surface), Csv(r.Generation), Csv(r.Kind),
            r.CpuTotalMs.ToString("0.###", CultureInfo.InvariantCulture),
            r.WorkingSetBytes.ToString(), r.PrivateBytes.ToString(), r.Handles.ToString(), r.Threads.ToString(),
        });

    /// <summary>按 CSV 规则转义字段：空值输出为空串，含逗号或双引号时用双引号包裹并加倍内部双引号。</summary>
    /// <param name="v">原始字段值。</param>
    /// <returns>可安全放入 CSV 的字段文本。</returns>
    private static string Csv(string? v)
    {
        if (string.IsNullOrEmpty(v)) return "";
        return v.Contains(',') || v.Contains('"') ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }
}

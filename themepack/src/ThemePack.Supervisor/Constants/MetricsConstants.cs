namespace ThemePack.Supervisor;

/// <summary>进程指标 CSV 输出格式常量。</summary>
internal static class MetricsConstants
{
    /// <summary>metrics.csv 的表头；字段顺序与 <c>ProcessMetrics.WriteCsv</c> 的行列一致。</summary>
    public const string CsvHeader = "sampledAt,name,pid,surface,generation,kind,cpuTotalMs,workingSetBytes,privateBytes,handles,threads";
}

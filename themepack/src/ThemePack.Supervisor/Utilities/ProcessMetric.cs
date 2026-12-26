using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>单条进程指标采样：记录采样时间、进程身份、CPU、内存、句柄与线程数等字段。</summary>
public sealed class ProcessMetric
{
    /// <summary>采样时间（ISO 8601 UTC 字符串）。</summary>
    public string SampledAt { get; set; } = Time.NowIso();

    /// <summary>进程角色名称，例如 supervisor 或 worker。</summary>
    public string Name { get; set; } = "";

    /// <summary>进程号。</summary>
    public int Pid { get; set; }

    /// <summary>累计 CPU 时间（毫秒）。</summary>
    public double CpuTotalMs { get; set; }

    /// <summary>工作集内存字节数。</summary>
    public long WorkingSetBytes { get; set; }

    /// <summary>私有内存字节数。</summary>
    public long PrivateBytes { get; set; }

    /// <summary>进程当前句柄数。</summary>
    public int Handles { get; set; }

    /// <summary>进程当前线程数。</summary>
    public int Threads { get; set; }

    /// <summary>可选的 Worker 外观表面。</summary>
    public string? Surface { get; set; }

    /// <summary>可选的 Worker 配置代际。</summary>
    public string? Generation { get; set; }

    /// <summary>可选的进程分类标签，例如 supervisor、worker。</summary>
    public string? Kind { get; set; }
}

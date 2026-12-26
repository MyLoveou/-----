namespace ThemePack.Core;

/// <summary>worker 实例的身份与运行态摘要（不持久化），用于状态展示、诊断与监督。</summary>
public sealed class WorkerIdentity
{
    /// <summary>监督槽位分配的 worker 标识；同一路由重启后保持稳定，停止后不复用。</summary>
    public string WorkerId { get; set; } = "";

    /// <summary>本次进程启动的唯一标识；每次派生新进程重新生成，用于屏蔽旧启动的消息。</summary>
    public string BootId { get; set; } = "";

    /// <summary>worker 角色：live（当前主题）或 preview（预览）。</summary>
    public string Role { get; set; } = "live";

    /// <summary>worker 承载的表面标识（壁纸、小组件或桌宠）。</summary>
    public string Surface { get; set; } = "";

    /// <summary>worker 所属 provider 的标识。</summary>
    public string ProviderId { get; set; } = "";

    /// <summary>provider 的版本（SemVer）。</summary>
    public string ProviderVersion { get; set; } = "0.1.0";

    /// <summary>worker 进程的操作系统进程号，仅用于诊断与清理。</summary>
    public int Pid { get; set; }

    /// <summary>worker 当前状态（如 Stopped、Starting、Ready、Active、Failed）。</summary>
    public string State { get; set; } = "Stopped";

    /// <summary>worker 当前已加载或已提交的 generation。</summary>
    public string Generation { get; set; } = "";

    /// <summary>worker 当前已加载配置的摘要。</summary>
    public string ConfigDigest { get; set; } = "";

    /// <summary>该 worker 槽位的自动重启计数。</summary>
    public int RestartCount { get; set; }

    /// <summary>最近一次失败的说明或错误码；无失败记录时为空。</summary>
    public string? LastError { get; set; }
}

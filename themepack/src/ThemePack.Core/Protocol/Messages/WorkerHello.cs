namespace ThemePack.Core;

/// <summary>worker 启动后发送给 Supervisor 的握手消息（hello），声明身份、协议版本、能力与配置格式。</summary>
public sealed class WorkerHello
{
    /// <summary>worker 标识，由 Supervisor 分配并在握手时回显。</summary>
    public string WorkerId { get; set; } = "";

    /// <summary>本次启动的唯一标识，用于屏蔽旧启动的消息。</summary>
    public string BootId { get; set; } = "";

    /// <summary>worker 角色：live（当前主题）或 preview（预览）。</summary>
    public string Role { get; set; } = "live";

    /// <summary>worker 承载的表面标识。</summary>
    public string Surface { get; set; } = "";

    /// <summary>worker 所属 provider 的标识。</summary>
    public string ProviderId { get; set; } = "";

    /// <summary>provider 版本（SemVer）。</summary>
    public string ProviderVersion { get; set; } = "0.1.0";

    /// <summary>worker 支持的协议版本列表，默认仅支持 "1.0"。</summary>
    public List<string> ProtocolVersions { get; set; } = new() { "1.0" };

    /// <summary>worker 声明支持的能力列表。</summary>
    public List<WorkerCapability> Capabilities { get; set; } = new();

    /// <summary>worker 支持的配置格式列表。</summary>
    public List<WorkerConfigFormat> ConfigFormats { get; set; } = new();

    /// <summary>worker 进程的操作系统进程号。</summary>
    public int Pid { get; set; }

    /// <summary>worker 进程启动时间（ISO-8601 UTC）。</summary>
    public string StartedAt { get; set; } = Time.NowIso();
}

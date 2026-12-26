namespace ThemePack.Supervisor;

/// <summary>单个伪 Worker 的启动计划：描述它负责的表面、提供者、代际、主题、配置与故障注入。</summary>
public sealed class WorkerPlan
{
    /// <summary>该 Worker 负责的外观表面，对应 <c>Surfaces</c> 常量。</summary>
    public string Surface { get; set; } = "";

    /// <summary>提供者标识，例如 fake.wallpaper。</summary>
    public string ProviderId { get; set; } = "";

    /// <summary>提供者版本号。</summary>
    public string ProviderVersion { get; set; } = "0.1.0";

    /// <summary>本次计划对应的配置代际，通常为 sha256 前缀摘要。</summary>
    public string Generation { get; set; } = "";

    /// <summary>主题标识。</summary>
    public string ThemeId { get; set; } = "";

    /// <summary>主题版本号。</summary>
    public string ThemeVersion { get; set; } = "";

    /// <summary>渲染路由标识。</summary>
    public string RouteId { get; set; } = "fake";

    /// <summary>渲染预设标识。</summary>
    public string PresetId { get; set; } = "dark";

    /// <summary>主题包根目录。</summary>
    public string PackRoot { get; set; } = "";

    /// <summary>解析后的配置文件完整路径。</summary>
    public string ConfigPath { get; set; } = "";

    /// <summary>配置文件内容的 sha256 摘要。</summary>
    public string ConfigDigest { get; set; } = "";

    /// <summary>可选的故障注入名；非空时写入 Worker 环境变量以触发对应故障。</summary>
    public string? Fault { get; set; }

    /// <summary>该 Worker 的日志文件路径。</summary>
    public string LogPath { get; set; } = "";
}

namespace ThemePack.Core;

/// <summary>prepare 请求负载，告知 worker 使用哪份只读配置与素材完成加载准备。</summary>
public sealed class PreparePayload
{
    /// <summary>准备模式（如 live 或 preview）。</summary>
    public string Mode { get; set; } = "live";

    /// <summary>准备使用的路由标识。</summary>
    public string RouteId { get; set; } = "fake";

    /// <summary>准备使用的预设标识。</summary>
    public string PresetId { get; set; } = "dark";

    /// <summary>只读主题包根目录的路径。</summary>
    public string PackRoot { get; set; } = "";

    /// <summary>解析后的有效配置文件路径，是配置的权威来源。</summary>
    public string ConfigPath { get; set; } = "";

    /// <summary>有效配置的摘要，用于幂等判断与一致性校验。</summary>
    public string ConfigDigest { get; set; } = "";

    /// <summary>需要加载的素材引用列表。</summary>
    public List<AssetRefPayload> Assets { get; set; } = new();
}

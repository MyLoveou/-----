namespace ThemePack.Core;

/// <summary>worker 声明的单项能力及其可选特性与限制。</summary>
public sealed class WorkerCapability
{
    /// <summary>能力标识（如 wallpaper.video、wallpaper.pause.fullscreen）。</summary>
    public string Id { get; set; } = "";

    /// <summary>能力版本（SemVer）。</summary>
    public string Version { get; set; } = "1.0.0";

    /// <summary>该能力的可选特性列表（如 loop）；可为空。</summary>
    public List<string>? Features { get; set; }

    /// <summary>该能力的限制参数映射；可为空。</summary>
    public Dictionary<string, object?>? Limits { get; set; }
}

namespace ThemePack.Core;

/// <summary>worker 支持的配置格式及其版本列表。</summary>
public sealed class WorkerConfigFormat
{
    /// <summary>配置格式类别标识（如 wallpaper-native）。</summary>
    public string Kind { get; set; } = "";

    /// <summary>该配置格式支持的版本列表，默认支持 "1"。</summary>
    public List<string> Versions { get; set; } = new() { "1" };
}

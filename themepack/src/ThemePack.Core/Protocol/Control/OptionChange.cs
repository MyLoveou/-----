using System.Text.Json;

namespace ThemePack.Core;

/// <summary>单项选项变更，包含选项标识与要写入的新值。</summary>
public sealed class OptionChange
{
    /// <summary>选项标识（如 wallpaper.playback-rate）。</summary>
    public string OptionId { get; set; } = "";

    /// <summary>选项的新值，按该选项的值类型与约束校验。</summary>
    public JsonElement Value { get; set; }
}

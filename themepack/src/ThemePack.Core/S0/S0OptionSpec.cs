using System.Text.Json;

namespace ThemePack.Core;

/// <summary>S0 假主题选项的规格定义，描述选项在配置中的位置、应用模式、值类型与默认值。</summary>
public sealed class S0OptionSpec
{
    /// <summary>选项标识（如 wallpaper.playback-rate）。</summary>
    public string OptionId { get; set; } = "";

    /// <summary>选项归属的表面标识。</summary>
    public string Surface { get; set; } = "";

    /// <summary>选项在有效配置中的 JSON Pointer 位置。</summary>
    public string Pointer { get; set; } = "";

    /// <summary>选项的应用模式（in-place 或 rebuild）。</summary>
    public string ApplyMode { get; set; } = ApplyModes.InPlace;

    /// <summary>选项的值类型：number、string 或 bool。</summary>
    public string ValueKind { get; set; } = "number";

    /// <summary>选项的默认值（JSON 元素）。</summary>
    public JsonElement DefaultValue { get; set; }
}

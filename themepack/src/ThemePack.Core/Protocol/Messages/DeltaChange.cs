using System.Text.Json;

namespace ThemePack.Core;

/// <summary>单条配置增量变更，以 JSON Pointer 定位配置项并写入新值。</summary>
public sealed class DeltaChange
{
    /// <summary>目标配置项的 JSON Pointer 路径（如 /options/playbackRate）。</summary>
    public string Pointer { get; set; } = "";

    /// <summary>要写入该位置的新值。</summary>
    public JsonElement Value { get; set; }
}

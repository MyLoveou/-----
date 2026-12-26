using System.Text.Json;

namespace ThemePack.Core;

/// <summary>Profile 的冻结快照，随 PreviousState 保存，用于回滚时恢复旧的有效用户配置。</summary>
public sealed class ProfileSnapshot
{
    /// <summary>被冻结的 Profile 标识。</summary>
    public string ProfileId { get; set; } = "default";

    /// <summary>被冻结时的 Profile 修订号。</summary>
    public int Revision { get; set; }

    /// <summary>被冻结时生效的预设标识。</summary>
    public string PresetId { get; set; } = "dark";

    /// <summary>被冻结时的用户选项覆盖集合，键为选项标识（optionId）。</summary>
    public Dictionary<string, JsonElement> Overrides { get; set; } = new();

    /// <summary>被冻结时的用户停用表面标识列表。</summary>
    public List<string> DisabledSurfaces { get; set; } = new();
}

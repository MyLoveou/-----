using System.Text.Json;

namespace ThemePack.Core;

/// <summary>主题用户配置（Profile），保存预设、选项覆盖与用户停用的表面；按 themeId 隔离、跨 generation 共享。</summary>
public sealed class Profile
{
    /// <summary>Profile 文件格式版本，当前为 1。</summary>
    public int ProfileFormatVersion { get; set; } = 1;

    /// <summary>Profile 标识，v1 固定为 "default"。</summary>
    public string ProfileId { get; set; } = "default";

    /// <summary>该 Profile 所属主题的标识（反向 DNS，不含 generation）。</summary>
    public string ThemeId { get; set; } = "";

    /// <summary>Profile 修订号，每次成功写入递增，并用于乐观并发（CAS）校验。</summary>
    public int Revision { get; set; }

    /// <summary>当前生效的预设标识。</summary>
    public string PresetId { get; set; } = "dark";

    /// <summary>用户在预设之上覆盖的选项值，键为选项标识（optionId）。</summary>
    public Dictionary<string, JsonElement> Overrides { get; set; } = new();

    /// <summary>用户主动停用的表面标识列表。</summary>
    public List<string> DisabledSurfaces { get; set; } = new();

    /// <summary>Profile 最近一次成功写入的 UTC 时间（ISO-8601）。</summary>
    public string UpdatedAt { get; set; } = Time.NowIso();
}

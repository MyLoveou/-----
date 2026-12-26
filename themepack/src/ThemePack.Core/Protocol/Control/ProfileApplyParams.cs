namespace ThemePack.Core;

/// <summary>profile.apply 控制请求参数，以期望修订号做 CAS 并提交选项变更。</summary>
public sealed class ProfileApplyParams
{
    /// <summary>目标 Profile 标识，默认 "default"。</summary>
    public string ProfileId { get; set; } = "default";

    /// <summary>期望的 Profile 当前修订号，用于乐观并发控制。</summary>
    public int ExpectedRevision { get; set; }

    /// <summary>要应用的选项变更列表。</summary>
    public List<OptionChange> Changes { get; set; } = new();
}

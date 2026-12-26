namespace ThemePack.Core;

/// <summary>事务创建时解析并冻结的目标信息，后续阶段据此执行与恢复；除 recover 的恢复路径外不再变化。</summary>
public sealed class TransactionTarget
{
    /// <summary>事务目标的 generation；恢复基线或无目标时为空。</summary>
    public string? Generation { get; set; }

    /// <summary>目标主题标识，用于定位主题包与卸载清理。</summary>
    public string? ThemeId { get; set; }

    /// <summary>目标主题的 SemVer 版本。</summary>
    public string? ThemeVersion { get; set; }

    /// <summary>目标 Profile 标识，v1 为 "default"。</summary>
    public string? ProfileId { get; set; }

    /// <summary>回滚或恢复的来源（previous、baseline 或 none）。</summary>
    public string? RestoreFrom { get; set; }

    /// <summary>是否允许在基线存在缺口时执行部分恢复（restore-baseline 的请求选项）。</summary>
    public bool? AllowPartial { get; set; }

    /// <summary>是否允许覆盖与基线不一致的当前外部状态（restore-baseline 的请求选项）。</summary>
    public bool? AllowOverwriteExternal { get; set; }

    /// <summary>卸载时是否请求删除该主题的 Profile。</summary>
    public bool? RemoveProfile { get; set; }

    /// <summary>卸载时采用的恢复模式（restore-baseline 或 disable）；非卸载事务为空。</summary>
    public string? RestoreMode { get; set; }
}

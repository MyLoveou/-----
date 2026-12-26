namespace ThemePack.Core;

/// <summary>restore-baseline 控制请求参数，携带覆盖外部状态与部分恢复的授权。</summary>
public sealed class RestoreBaselineParams
{
    /// <summary>是否允许覆盖与基线不一致的当前外部状态，默认不允许。</summary>
    public bool AllowOverwriteExternal { get; set; }

    /// <summary>是否允许在基线存在缺口时执行部分恢复，默认不允许。</summary>
    public bool AllowPartial { get; set; }
}

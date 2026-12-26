namespace ThemePack.Core;

/// <summary>uninstall 控制请求参数，指定卸载时是否移除 Profile 或先恢复基线。</summary>
public sealed class UninstallParams
{
    /// <summary>卸载时是否请求删除该主题的 Profile，默认保留。</summary>
    public bool RemoveProfile { get; set; }

    /// <summary>卸载前是否先恢复安装前基线，默认不恢复。</summary>
    public bool RestoreBaseline { get; set; }
}

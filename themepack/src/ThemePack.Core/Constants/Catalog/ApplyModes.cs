namespace ThemePack.Core;

/// <summary>选项变更应用到表面的方式常量。</summary>
public static class ApplyModes
{
    /// <summary>原地增量应用：仅下发发生变化的配置片段。</summary>
    public const string InPlace = "in-place";

    /// <summary>重建应用：按目标配置重建整个表面后再生效。</summary>
    public const string Rebuild = "rebuild";
}

namespace ThemePack.Core;

/// <summary>S0 fake 主题的选项标识常量；Profile 覆盖键与协议载荷都引用这些稳定字符串，统一在此定义。</summary>
public static class S0OptionIds
{
    /// <summary>壁纸播放速率选项标识（number 类型，in-place 应用）。</summary>
    public const string WallpaperPlaybackRate = "wallpaper.playback-rate";

    /// <summary>小组件时钟格式选项标识（string 类型，in-place 应用）。</summary>
    public const string WidgetsClockFormat = "widgets.clock-format";

    /// <summary>小组件字号选项标识（number 类型，rebuild 应用）。</summary>
    public const string WidgetsFontSize = "widgets.theme-font-size";
}

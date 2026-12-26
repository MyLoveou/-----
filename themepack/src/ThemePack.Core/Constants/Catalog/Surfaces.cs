namespace ThemePack.Core;

/// <summary>主题表面标识常量，覆盖壁纸、桌面小组件、桌宠与输入法四类表面。</summary>
public static class Surfaces
{
    /// <summary>桌面壁纸表面标识。</summary>
    public const string Wallpaper = "wallpaper";

    /// <summary>桌面小组件表面标识。</summary>
    public const string Widgets = "widgets";

    /// <summary>桌面宠物表面标识。</summary>
    public const string Pet = "pet";

    /// <summary>输入法外观表面标识；该表面不经过 worker 进程。</summary>
    public const string Input = "input";

    /// <summary>全部受支持的表面标识，顺序为壁纸、小组件、桌宠、输入法。</summary>
    public static readonly string[] All = [Wallpaper, Widgets, Pet, Input];

    /// <summary>由 worker 进程承载的表面标识（壁纸、小组件、桌宠）；输入法不在其中。</summary>
    public static readonly string[] WorkerSurfaces = [Wallpaper, Widgets, Pet];
}

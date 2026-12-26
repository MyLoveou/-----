namespace ThemePack.S0Harness;

/// <summary>数据根内沿用既有布局的常用文件路径（外部状态、基线快照、Profile）。</summary>
public static class ScopePaths
{
    /// <summary>返回指定数据根下某个面的外部状态文件路径：external/&lt;surface&gt;.json。</summary>
    public static string External(string root, string surface) => Path.Combine(root, "external", surface + ".json");

    /// <summary>返回首次采集的壁纸基线快照路径：state/snapshots/baseline/wallpaper.json。</summary>
    public static string BaselineSnapshot(string root) => Path.Combine(root, "state", "snapshots", "baseline", "wallpaper.json");

    /// <summary>返回指定主题默认 Profile 的落盘路径。</summary>
    public static string Profile(string root, string themeId) => Path.Combine(root, "profiles", themeId, "default.json");
}

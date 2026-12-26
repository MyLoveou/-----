namespace ThemePack.S0Harness;

/// <summary>定位仓库根目录（包含 ThemePack.slnx 的目录），用于默认证据输出路径。</summary>
public static class RepoRootLocator
{
    /// <summary>从程序输出目录向上查找 ThemePack.slnx；找不到时退回当前工作目录。</summary>
    public static string Find()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "ThemePack.slnx"))) return directory.FullName;
        }
        return Directory.GetCurrentDirectory();
    }
}

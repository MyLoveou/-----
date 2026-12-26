namespace ThemePack.S0.Tests;

/// <summary>定位由解决方案构建出的独立 ThemePack.Supervisor.exe。</summary>
public static class SupervisorLocator
{
    /// <summary>从测试程序输出目录向上查找 Debug/Release 的 Supervisor 可执行文件；找不到时抛出 FileNotFoundException。</summary>
    public static string FindExecutable()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            foreach (var configuration in new[] { "Debug", "Release" })
            {
                var candidate = Path.Combine(directory.FullName, "src", "ThemePack.Supervisor", "bin", configuration, "net10.0-windows", "ThemePack.Supervisor.exe");
                if (File.Exists(candidate)) return candidate;
            }
        }
        throw new FileNotFoundException("ThemePack.Supervisor.exe not found; build solution first");
    }
}

namespace ThemePack.Supervisor;

/// <summary>路径定位工具：在工作区向上查找私有 dotnet 根目录与 ThemePack.FakeWorker.exe。</summary>
public static class PathLocator
{
    /// <summary>查找私有 dotnet 根目录：优先 DOTNET_ROOT 环境变量，否则从程序目录与 FakeWorker 目录向上查找 .tools/dotnet。</summary>
    /// <returns>包含 dotnet.exe 的目录路径；未找到时返回 null。</returns>
    public static string? FindDotnetRoot()
    {
        var env = Environment.GetEnvironmentVariable("DOTNET_ROOT");
        if (!string.IsNullOrEmpty(env) && File.Exists(Path.Combine(env, "dotnet.exe"))) return env;
        var candidates = new List<string> { AppContext.BaseDirectory };
        try { candidates.Add(Path.GetDirectoryName(PathLocator.FindFakeWorker()) ?? ""); } catch { }
        foreach (var start in candidates)
        {
            var found = FindDotnetRootUpwards(start);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>从起始目录逐级向上查找包含 dotnet.exe 的 .tools/dotnet 目录。</summary>
    /// <param name="start">起始目录路径。</param>
    /// <returns>找到的 dotnet 根目录；未找到时返回 null。</returns>
    private static string? FindDotnetRootUpwards(string start)
    {
        for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, ".tools", "dotnet");
            if (File.Exists(Path.Combine(p, "dotnet.exe"))) return p;
        }
        return null;
    }

    /// <summary>查找 ThemePack.FakeWorker.exe：优先 THEMEPACK_FAKE_WORKER 环境变量，否则从程序目录向上查找 Debug 再 Release 构建产物。</summary>
    /// <returns>伪 Worker 可执行文件的完整路径。</returns>
    public static string FindFakeWorker()
    {
        var env = Environment.GetEnvironmentVariable("THEMEPACK_FAKE_WORKER");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env)) return env;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            var candidate = FindFakeWorkerUnder(d.FullName);
            if (candidate != null) return candidate;
        }
        throw new FileNotFoundException("ThemePack.FakeWorker.exe not found; build the solution or set THEMEPACK_FAKE_WORKER.");
    }

    /// <summary>在指定根目录下依次查找伪 Worker 的 Debug 与 Release 构建产物。</summary>
    /// <param name="root">候选工作区根目录。</param>
    /// <returns>找到的可执行文件路径；未找到时返回 null。</returns>
    private static string? FindFakeWorkerUnder(string root)
    {
        foreach (var configuration in new[] { "Debug", "Release" })
        {
            var candidate = Path.Combine(root, "src", "ThemePack.FakeWorker", "bin", configuration, "net10.0-windows", "ThemePack.FakeWorker.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }
}

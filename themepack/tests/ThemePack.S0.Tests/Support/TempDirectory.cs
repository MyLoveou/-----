namespace ThemePack.S0.Tests;

/// <summary>测试专用临时目录：创建在系统临时目录下，释放时尽力递归删除。</summary>
public sealed class TempDirectory : IDisposable
{
    /// <summary>临时目录的绝对路径。</summary>
    public string Path { get; }

    /// <summary>保存临时目录路径。</summary>
    private TempDirectory(string path)
    {
        Path = path;
    }

    /// <summary>以指定前缀在系统临时目录下创建唯一子目录。</summary>
    public static TempDirectory Create(string prefix)
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return new TempDirectory(path);
    }

    /// <summary>尽力删除整个临时目录；删除失败不影响测试结果。</summary>
    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Path)) Directory.Delete(Path, true);
        }
        catch { }
    }
}

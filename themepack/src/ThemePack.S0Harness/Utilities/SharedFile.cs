using System.Text;

namespace ThemePack.S0Harness;

/// <summary>以共享方式读取仍可能被 worker/supervisor 写入的文件，避免读取时发生锁冲突。</summary>
public static class SharedFile
{
    /// <summary>安全读取完整文本；文件暂时不可读时返回空字符串。</summary>
    public static string ReadAllText(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }
        catch (IOException)
        {
            return "";
        }
    }
}

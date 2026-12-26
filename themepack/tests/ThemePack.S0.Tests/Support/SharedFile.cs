using System.Text;

namespace ThemePack.S0.Tests;

/// <summary>对可能同时被其他进程写入的文件（日志、外部状态）做共享读取，并统计事件与截取尾部。</summary>
public static class SharedFile
{
    /// <summary>以 FileShare.ReadWrite | Delete 安全读取整个文本文件；文件暂时不可读时返回空字符串。</summary>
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

    /// <summary>以共享方式安全读取全部行；文件暂时不可读时返回空数组。</summary>
    public static string[] ReadAllLines(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var lines = new List<string>();
            while (reader.ReadLine() is { } line) lines.Add(line);
            return lines.ToArray();
        }
        catch (IOException)
        {
            return Array.Empty<string>();
        }
    }

    /// <summary>统计日志中某事件名（形如 "event":"name"）所在的行数。</summary>
    public static int CountEventLines(string path, string eventName)
        => ReadAllLines(path).Count(line => line.Contains($"\"event\":\"{eventName}\""));

    /// <summary>统计文本中某个片段出现的次数（不重叠），等价于按该片段 Split 后减一。</summary>
    public static int CountOccurrences(string text, string needle)
    {
        if (needle.Length == 0) return 0;
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }
        return count;
    }

    /// <summary>返回文本末尾最多 maxChars 个字符；不足时返回原文。</summary>
    public static string Tail(string text, int maxChars)
        => text.Length <= maxChars ? text : text[^maxChars..];
}

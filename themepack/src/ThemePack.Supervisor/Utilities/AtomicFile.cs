using System.Text;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>原子文件写入工具：先写同目录临时文件并落盘，再通过替换或移动提交，避免出现半写文件。</summary>
public static class AtomicFile
{
    /// <summary>原子写入 UTF-8 文本：创建父目录、写临时文件、提交到目标路径，失败时清理临时文件。</summary>
    /// <param name="path">目标文件路径。</param>
    /// <param name="content">要写入的文本内容。</param>
    public static void WriteAllText(string path, string content)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(dir);
        var tmp = path + "." + Ids.NewNonce()[..8] + ".tmp";
        try
        {
            WriteTemporaryFile(tmp, content);
            CommitTemporaryFile(tmp, path);
        }
        finally
        {
            if (File.Exists(tmp)) try { File.Delete(tmp); } catch { }
        }
    }

    /// <summary>把 JSON 序列化结果原子写入目标文件。</summary>
    /// <typeparam name="T">待序列化值的类型。</typeparam>
    /// <param name="path">目标文件路径。</param>
    /// <param name="value">要序列化的值。</param>
    /// <param name="indented">是否输出缩进格式，默认缩进。</param>
    public static void WriteJson<T>(string path, T value, bool indented = true)
        => WriteAllText(path, TpJson.Serialize(value, indented));

    /// <summary>目标文件存在时删除它；不存在时静默返回。</summary>
    /// <param name="path">要删除的文件路径。</param>
    internal static void DeleteIfExists(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    /// <summary>以独占方式创建临时文件并写入全部字节，随后强制刷新到磁盘。</summary>
    /// <param name="tmp">临时文件路径，必须尚不存在。</param>
    /// <param name="content">要写入的文本内容。</param>
    private static void WriteTemporaryFile(string tmp, string content)
    {
        using var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        var bytes = Encoding.UTF8.GetBytes(content);
        fs.Write(bytes, 0, bytes.Length);
        fs.Flush(true);
    }

    /// <summary>把临时文件提交到目标路径：目标已存在时优先原子替换并保留 .bak，否则回退为覆盖移动或新建移动。</summary>
    /// <param name="tmp">已写完的临时文件路径。</param>
    /// <param name="path">目标文件路径。</param>
    private static void CommitTemporaryFile(string tmp, string path)
    {
        if (File.Exists(path))
        {
            try
            {
                File.Replace(tmp, path, path + ".bak", ignoreMetadataErrors: true);
                return;
            }
            catch
            {
                File.Move(tmp, path, true);
                return;
            }
        }
        File.Move(tmp, path);
    }
}

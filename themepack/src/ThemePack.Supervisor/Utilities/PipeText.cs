using System.Text;

namespace ThemePack.Supervisor;

/// <summary>管道文本流工具：统一命名管道上 UTF-8 无 BOM 的读取器与写入器参数，确保 JSONL 行以换行分隔。</summary>
internal static class PipeText
{
    /// <summary>在管道流上创建 UTF-8 文本读取器：关闭 BOM 探测、4 KB 缓冲并保留底层流。</summary>
    /// <param name="stream">已连接的命名管道流。</param>
    /// <returns>用于逐行读取 JSONL 信封的读取器。</returns>
    internal static StreamReader CreateReader(Stream stream)
        => new(stream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);

    /// <summary>在管道流上创建 UTF-8 文本写入器：4 KB 缓冲、手动刷新、换行符固定为 LF 并保留底层流。</summary>
    /// <param name="stream">已连接的命名管道流。</param>
    /// <returns>用于写入 JSONL 信封的写入器。</returns>
    internal static StreamWriter CreateWriter(Stream stream)
        => new(stream, new UTF8Encoding(false), bufferSize: 4096, leaveOpen: true) { AutoFlush = false, NewLine = "\n" };
}

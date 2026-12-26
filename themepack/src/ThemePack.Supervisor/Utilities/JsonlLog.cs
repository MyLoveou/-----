using System.Text;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>JSONL 事件日志器：在进程内按序递增序号，把每条事件追加为一行并强制落盘，写入冲突时短暂重试。</summary>
public sealed class JsonlLog
{
    /// <summary>日志文件路径。</summary>
    private readonly string _path;

    /// <summary>保护序号递增与追加写入的进程内互斥锁。</summary>
    private readonly object _gate = new();

    /// <summary>进程内单调递增的事件序号。</summary>
    private long _seq;

    /// <summary>创建日志器并确保日志文件所在目录存在。</summary>
    /// <param name="path">日志文件路径。</param>
    public JsonlLog(string path)
    {
        _path = path;
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
    }

    /// <summary>追加一条事件记录：字段固定为 seq、at、event、txId、data。</summary>
    /// <param name="evt">事件名，例如 worker.hello。</param>
    /// <param name="data">事件附带的数据对象，可为 null。</param>
    /// <param name="txId">可选的事务关联 ID。</param>
    public void Write(string evt, object? data = null, string? txId = null)
    {
        lock (_gate)
        {
            _seq++;
            var record = BuildRecord(evt, data, txId);
            AppendLineWithRetry(TpJson.Serialize(record) + "\n");
        }
    }

    /// <summary>日志文件路径。</summary>
    public string Path => _path;

    /// <summary>按固定字段顺序构造事件记录字典。</summary>
    /// <param name="evt">事件名。</param>
    /// <param name="data">事件数据对象。</param>
    /// <param name="txId">可选的事务关联 ID。</param>
    /// <returns>待序列化的事件记录。</returns>
    private Dictionary<string, object?> BuildRecord(string evt, object? data, string? txId)
    {
        return new Dictionary<string, object?>
        {
            ["seq"] = _seq,
            ["at"] = Time.NowIso(),
            ["event"] = evt,
            ["txId"] = txId,
            ["data"] = data,
        };
    }

    /// <summary>以共享读写的追加方式写入一行；遇到 IO 冲突时最多重试 5 次并线性退避。</summary>
    /// <param name="line">已序列化并以换行结尾的一行 JSONL 文本。</param>
    private void AppendLineWithRetry(string line)
    {
        var bytes = new UTF8Encoding(false).GetBytes(line);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var fs = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
                break;
            }
            catch (IOException) when (attempt < 5)
            {
                Thread.Sleep(10 * (attempt + 1));
            }
        }
    }
}

using System.Text;
using System.Text.Json;
using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>
/// 轻量、无外部依赖的 JSONL 日志器：配置了 THEMEPACK_FAKE_LOG 时每行写一个 JSON 对象，
/// 并把 warning/error 同步镜像到 stderr。所有输出字符串都会经过脱敏；日志永远 best-effort、不抛异常。
/// </summary>
internal sealed class WorkerLog : IDisposable
{
    /// <summary>串行化日志写入与释放的互斥门，避免文件行交错。</summary>
    private readonly object _gate = new();

    /// <summary>负责替换管道名与敏感环境变量值的脱敏器。</summary>
    private readonly SecretRedactor _redactor;

    /// <summary>JSONL 文件写入器；未配置日志路径或打开失败时为 null。</summary>
    private readonly StreamWriter? _writer;

    /// <summary>是否已释放；释放后不再写入任何日志。</summary>
    private bool _disposed;

    /// <summary>创建日志器；日志文件按需追加打开，失败时仅打印一条 stderr 警告并继续运行。</summary>
    /// <param name="path">JSONL 日志文件路径；null/空白表示不写文件日志。</param>
    /// <param name="secrets">需要脱敏的敏感值集合。</param>
    public WorkerLog(string? path, IEnumerable<string> secrets)
    {
        _redactor = new SecretRedactor(secrets);
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            _writer = OpenLogFile(path);
        }
        catch (Exception ex)
        {
            TryStderr($"fake-worker [warn] log-file: cannot open {FakeWorkerEnv.LogPath} ({ex.GetType().Name}); continuing without a log file");
            _writer = null;
        }
    }

    /// <summary>写一条 info 日志（只进文件，不镜像 stderr）。</summary>
    /// <param name="evt">事件类别短名。</param>
    /// <param name="msg">固定的人类可读说明（不含动态敏感值）。</param>
    /// <param name="fields">附加键值字段；值为 null 的字段会被省略。</param>
    public void Info(string evt, string msg, params (string Key, object? Value)[] fields)
        => Write("info", evt, msg, stderr: false, fields);

    /// <summary>写一条 warn 日志（同时镜像 stderr）。</summary>
    /// <param name="evt">事件类别短名。</param>
    /// <param name="msg">固定的人类可读说明（不含动态敏感值）。</param>
    /// <param name="fields">附加键值字段；值为 null 的字段会被省略。</param>
    public void Warn(string evt, string msg, params (string Key, object? Value)[] fields)
        => Write("warn", evt, msg, stderr: true, fields);

    /// <summary>写一条 error 日志（同时镜像 stderr）。</summary>
    /// <param name="evt">事件类别短名。</param>
    /// <param name="msg">固定的人类可读说明（不含动态敏感值）。</param>
    /// <param name="fields">附加键值字段；值为 null 的字段会被省略。</param>
    public void Error(string evt, string msg, params (string Key, object? Value)[] fields)
        => Write("error", evt, msg, stderr: true, fields);

    /// <summary>在互斥门下组装并写出单行日志，必要时镜像 stderr；任何异常都被吞掉。</summary>
    private void Write(string level, string evt, string msg, bool stderr, (string Key, object? Value)[] fields)
    {
        try
        {
            lock (_gate)
            {
                if (_disposed) return;
                var line = BuildLine(level, evt, msg, fields);
                WriteFileLine(line);
                if (stderr)
                {
                    TryStderr($"fake-worker [{level}] {Redact(evt)}: {Redact(msg)}");
                }
            }
        }
        catch
        {
            // Never let logging take down the worker.
        }
    }

    /// <summary>按 ts/level/evt/msg + 字段的顺序构造一行日志字典，并对所有字符串值脱敏。</summary>
    private Dictionary<string, object?> BuildLine(string level, string evt, string msg, (string Key, object? Value)[] fields)
    {
        var line = new Dictionary<string, object?>
        {
            ["ts"] = Time.NowIso(),
            ["level"] = level,
            ["evt"] = Redact(evt),
            ["msg"] = Redact(msg),
        };
        foreach (var (key, value) in fields)
        {
            if (value is null) continue;
            line[Redact(key)] = value is string text ? Redact(text) : value;
        }
        return line;
    }

    /// <summary>把一行日志序列化写入文件；写盘失败不影响协议处理。</summary>
    private void WriteFileLine(Dictionary<string, object?> line)
    {
        if (_writer is null) return;
        try
        {
            _writer.WriteLine(JsonSerializer.Serialize(line, TpJson.Options));
        }
        catch
        {
            // disk/logging failures must never break the protocol
        }
    }

    /// <summary>追加打开日志文件并返回 UTF-8 无 BOM、逐行刷新的写入器；父目录按需创建。</summary>
    private static StreamWriter OpenLogFile(string path)
    {
        var full = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var stream = new FileStream(full, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.WriteThrough);
        return new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
    }

    /// <summary>对文本做脱敏。</summary>
    private string Redact(string text) => _redactor.Redact(text);

    /// <summary>尽力写一行到 stderr；控制台不可用时静默忽略。</summary>
    private static void TryStderr(string text)
    {
        try { Console.Error.WriteLine(text); } catch { }
    }

    /// <summary>释放日志写入器；可重复调用。</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            try { _writer?.Dispose(); } catch { }
        }
    }
}

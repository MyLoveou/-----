using System.Text;
using System.Text.Json;
using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>
/// 只写 <c>&lt;externalDir&gt;\&lt;surface&gt;.json</c>：先写同目录临时文件并落盘，再原子替换目标文件。
/// surface 已在启动时校验，目标始终是 externalDir 的直接子文件；不触碰真实壁纸、IME、注册表或其它主机状态。
/// </summary>
internal sealed class ExternalStateStore
{
    /// <summary>Supervisor 提供的外部状态目录（唯一允许写入的目录）。</summary>
    private readonly string _dir;

    /// <summary>已校验的 surface，用于目标文件名与日志中的相对文件名。</summary>
    private readonly string _surface;

    /// <summary>外部状态文件绝对路径 <c>&lt;dir&gt;\&lt;surface&gt;.json</c>。</summary>
    private readonly string _file;

    /// <summary>用于记录外部状态写入结果的日志器。</summary>
    private readonly WorkerLog _log;

    /// <summary>创建外部状态存储。</summary>
    /// <param name="dir">Supervisor 提供的状态目录。</param>
    /// <param name="surface">已校验的 surface 标识。</param>
    /// <param name="log">日志器。</param>
    public ExternalStateStore(string dir, string surface, WorkerLog log)
    {
        _dir = dir;
        _surface = surface;
        _file = Path.Combine(dir, surface + ".json");
        _log = log;
    }

    /// <summary>外部状态文件的绝对路径。</summary>
    public string FilePath => _file;

    /// <summary>写入正常外部状态（补全 surface/writtenBy/writtenAt 后原子落盘）。</summary>
    /// <param name="state">待写入的外部状态文档。</param>
    public void Write(FakeExternalState state)
    {
        state.Surface = _surface;
        state.WrittenBy = "fake-worker";
        if (string.IsNullOrEmpty(state.WrittenAt)) state.WrittenAt = Time.NowIso();
        var json = TpJson.Serialize(state, indented: true) + "\n";
        WriteAtomic(json);
        _log.Info("external", "external state written", ("file", _surface + ".json"), ("generation", state.Generation), ("configDigest", state.ConfigDigest));
    }

    /// <summary>写入 cleared 外部状态：generation/routeId/configDigest 显式为 null，并带 cleared:true。</summary>
    /// <param name="writtenAt">写入时间；空串时取当前 UTC 时间。</param>
    public void WriteCleared(string writtenAt)
    {
        if (string.IsNullOrEmpty(writtenAt)) writtenAt = Time.NowIso();
        // Built by hand so the "generation": null key is present even though TpJson.Options omits nulls.
        var json =
            "{\n" +
            "  \"surface\": " + JsonSerializer.Serialize(_surface) + ",\n" +
            "  \"generation\": null,\n" +
            "  \"routeId\": null,\n" +
            "  \"configDigest\": null,\n" +
            "  \"themeId\": \"\",\n" +
            "  \"themeVersion\": \"\",\n" +
            "  \"writtenBy\": \"fake-worker\",\n" +
            "  \"writtenAt\": " + JsonSerializer.Serialize(writtenAt) + ",\n" +
            "  \"cleared\": true\n" +
            "}\n";
        WriteAtomic(json);
        _log.Info("external", "external state cleared", ("file", _surface + ".json"));
    }

    /// <summary>同目录临时文件（WriteThrough + Flush(true)）→ File.Move 原子替换；结束时尽力清理临时文件。</summary>
    private void WriteAtomic(string json)
    {
        // Lazily create the supervisor-provided directory; no other directory is ever written.
        Directory.CreateDirectory(_dir);
        var tmp = Path.Combine(_dir, $"{_surface}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp");
        try
        {
            var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(json);
            using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }
            File.Move(tmp, _file, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(tmp)) File.Delete(tmp);
            }
            catch
            {
                // Best-effort temp cleanup; the temp file is inside the allowed external dir.
            }
        }
    }
}

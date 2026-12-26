using System.IO.Pipes;
using System.Text;
using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>命名管道客户端传输层：统一写锁、sequence 递增、原始行写入、stop ack 与关闭清理。</summary>
internal sealed class TransportChannel
{
    /// <summary>worker 配置（workerId 用于 stamp 出站消息）。</summary>
    private readonly FakeWorkerOptions _opt;

    /// <summary>Supervisor 预建的命名管道客户端。</summary>
    private readonly NamedPipeClientStream _pipe;

    /// <summary>日志器。</summary>
    private readonly WorkerLog _log;

    /// <summary>shutdown 取消源；写失败或关闭时取消，用于唤醒挂起等待与读循环。</summary>
    private readonly CancellationTokenSource _shutdownCts;

    /// <summary>出站写锁：sequence 递增与写出在同一把锁下完成，保证线上顺序严格 +1。</summary>
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    /// <summary>UTF-8 无 BOM 的行读取器；Open 之前为 null。</summary>
    private StreamReader? _reader;

    /// <summary>UTF-8 无 BOM、AutoFlush、LF 换行的行写入器；Open 之前或写失败后为 null。</summary>
    private StreamWriter? _writer;

    /// <summary>已分配的最大出站 sequence；hello 为 1。</summary>
    private long _sequence;

    /// <summary>是否已进入关闭流程；置位后不再写出任何消息。</summary>
    private bool _closing;

    /// <summary>创建传输通道；读写器在 <see cref="Open"/> 中创建。</summary>
    /// <param name="opt">worker 配置。</param>
    /// <param name="pipe">已连接的命名管道客户端。</param>
    /// <param name="log">日志器。</param>
    /// <param name="shutdownCts">shutdown 取消源。</param>
    public TransportChannel(FakeWorkerOptions opt, NamedPipeClientStream pipe, WorkerLog log, CancellationTokenSource shutdownCts)
    {
        _opt = opt;
        _pipe = pipe;
        _log = log;
        _shutdownCts = shutdownCts;
    }

    /// <summary>已打开的入站行读取器；调用前必须先 <see cref="Open"/>。</summary>
    public StreamReader Reader => _reader!;

    /// <summary>按契约编码创建读写器：UTF-8 无 BOM、8K 缓冲、leaveOpen、逐行刷新、LF 换行。</summary>
    public void Open()
    {
        _reader = new StreamReader(_pipe, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), detectEncodingFromByteOrderMarks: false, bufferSize: 8192, leaveOpen: true);
        _writer = new StreamWriter(_pipe, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), bufferSize: 8192, leaveOpen: true)
        {
            AutoFlush = true,
            NewLine = "\n",
        };
    }

    /// <summary>在写锁内为出站 envelope 填入 protocolVersion、sequence、from、to、workerId 与 sentAt。</summary>
    /// <param name="envelope">待 stamp 的 envelope。</param>
    /// <returns>同一个已 stamp 的 envelope（便于链式使用）。</returns>
    private WireEnvelope StampOutbound(WireEnvelope envelope)
    {
        // Caller must hold _writeGate.
        envelope.ProtocolVersion = Wire.ProtocolVersion;
        envelope.Sequence = ++_sequence;
        envelope.From = _opt.WorkerId;
        envelope.To = "supervisor";
        envelope.WorkerId = _opt.WorkerId;
        envelope.SentAt = Time.NowIso();
        return envelope;
    }

    /// <summary>在写锁内发送一条 envelope；写失败时记日志、关闭写侧、取消 shutdown 并释放管道，不抛出。</summary>
    /// <param name="envelope">待发送的 envelope。</param>
    public async Task SendEnvelopeAsync(WireEnvelope envelope)
    {
        await _writeGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_closing || _writer is null) return;
            StampOutbound(envelope);
            var json = TpJson.Serialize(envelope);
            await _writer.WriteLineAsync(json).ConfigureAwait(false);
            await _writer.FlushAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.Warn("write", "failed to write to supervisor pipe", ("error", ex.GetType().Name));
            _closing = true;
            try { _shutdownCts.Cancel(); } catch { }
            try { _pipe.Dispose(); } catch { }
        }
        finally
        {
            _writeGate.Release();
        }
    }

    /// <summary>写一条不经 envelope 包装的原始行（仅 bad-json 握手故障使用）；失败只记日志。</summary>
    /// <param name="rawLine">要写入的原始文本行。</param>
    public async Task WriteRawLineAsync(string rawLine)
    {
        await _writeGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_closing || _writer is null) return;
            await _writer.WriteLineAsync(rawLine).ConfigureAwait(false);
            await _writer.FlushAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.Warn("write", "failed to write raw line", ("error", ex.GetType().Name));
        }
        finally
        {
            _writeGate.Release();
        }
    }

    /// <summary>写 stop ack 并立即关闭写侧，随后取消 shutdown 并释放读写器与管道（ack 是最后一条消息）。</summary>
    /// <param name="request">stop 请求 envelope。</param>
    public async Task AcknowledgeStopAsync(WireEnvelope request)
    {
        await _writeGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!_closing && _writer is not null)
            {
                var envelope = WireMessageFactory.BuildStopAck(request);
                try
                {
                    StampOutbound(envelope);
                    await _writer.WriteLineAsync(TpJson.Serialize(envelope)).ConfigureAwait(false);
                    await _writer.FlushAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _log.Warn("stop", "failed to write stopping ack", ("error", ex.GetType().Name));
                }
            }
            // From here on no further message (event or response) may be written; the stop ack is last.
            _closing = true;
        }
        finally
        {
            _writeGate.Release();
        }

        CancelShutdown();
        DisposeTransport();
    }

    /// <summary>会话结束时关闭传输：置 closing、取消 shutdown 并释放读写器与管道；不抛异常。</summary>
    public async Task CloseAsync()
    {
        try
        {
            await _writeGate.WaitAsync().ConfigureAwait(false);
        }
        catch
        {
            return;
        }
        try
        {
            _closing = true;
        }
        finally
        {
            _writeGate.Release();
        }

        CancelShutdown();
        DisposeTransport();
    }

    /// <summary>尽力取消 shutdown 取消源；已取消或已释放时静默忽略。</summary>
    public void CancelShutdown()
    {
        try { _shutdownCts.Cancel(); } catch { }
    }

    /// <summary>按写入器、读取器、管道的顺序逐个释放；每步异常单独吞掉。</summary>
    private void DisposeTransport()
    {
        try { _writer?.Dispose(); } catch { }
        try { _reader?.Dispose(); } catch { }
        try { _pipe.Dispose(); } catch { }
    }
}

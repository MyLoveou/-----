using System.Text.Json;
using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>执行 hello → welcome 握手：发送 hello、等待 welcome、核对 workerId/sessionId，并暂存提前到达的请求。</summary>
internal sealed class HandshakeRunner
{
    /// <summary>等待 welcome 的超时秒数。</summary>
    private const int WelcomeTimeoutSeconds = 10;

    /// <summary>worker 配置（身份与期望 sessionId）。</summary>
    private readonly FakeWorkerOptions _opt;

    /// <summary>日志器。</summary>
    private readonly WorkerLog _log;

    /// <summary>传输通道（发送 hello/原始行、读取 welcome）。</summary>
    private readonly TransportChannel _transport;

    /// <summary>握手期间提前收到的请求，握手完成后按到达顺序处理。</summary>
    private readonly List<WireEnvelope> _pending;

    /// <summary>shutdown 取消令牌；握手等待与之联动。</summary>
    private readonly CancellationToken _shutdownToken;

    /// <summary>创建握手执行器。</summary>
    /// <param name="opt">worker 配置。</param>
    /// <param name="log">日志器。</param>
    /// <param name="transport">传输通道。</param>
    /// <param name="pending">暂存提前到达请求的列表。</param>
    /// <param name="shutdownToken">shutdown 取消令牌。</param>
    public HandshakeRunner(
        FakeWorkerOptions opt,
        WorkerLog log,
        TransportChannel transport,
        List<WireEnvelope> pending,
        CancellationToken shutdownToken)
    {
        _opt = opt;
        _log = log;
        _transport = transport;
        _pending = pending;
        _shutdownToken = shutdownToken;
    }

    /// <summary>执行完整握手；返回 <see cref="WorkerExitCodes.Ok"/> 表示成功，其余为启动失败退出码。</summary>
    /// <returns>握手结果退出码。</returns>
    public async Task<int> RunAsync()
    {
        if (_opt.Fault == FakeFaults.BadJson)
        {
            // Deliberately malformed first line: verifies the supervisor's bad-data/handshake handling.
            await _transport.WriteRawLineAsync("{\"protocolVersion\":").ConfigureAwait(false);
            _log.Info("fault", "bad-json: wrote one malformed line and exit 2");
            return WorkerExitCodes.StartupFailure;
        }

        var helloEnvelope = await SendHelloAsync().ConfigureAwait(false);
        using var handshakeCts = CancellationTokenSource.CreateLinkedTokenSource(_shutdownToken);
        handshakeCts.CancelAfter(TimeSpan.FromSeconds(WelcomeTimeoutSeconds));

        while (true)
        {
            var line = await ReadLineAsync(handshakeCts).ConfigureAwait(false);
            if (line is null) return WorkerExitCodes.StartupFailure;
            if (line.Length == 0)
            {
                _log.Error("handshake", "empty line received before welcome; exiting 2");
                return WorkerExitCodes.StartupFailure;
            }

            var message = ParseEnvelope(line);
            if (message is null) return WorkerExitCodes.StartupFailure;
            if (message.Kind == "request")
            {
                // Be tolerant of pipelining: keep it and handle it after the handshake completes.
                _pending.Add(message);
                _log.Info("handshake", "queued request received before welcome", ("method", message.Method ?? ""));
                continue;
            }
            if (message.Kind == "response" && string.Equals(message.ReplyTo, helloEnvelope.MessageId, StringComparison.Ordinal))
            {
                return CompleteWelcome(message);
            }
            _log.Info("handshake", "ignored message received before welcome", ("kind", message.Kind ?? ""));
        }
    }

    /// <summary>构造并发送 hello 请求 envelope，记录 messageId 与 pid。</summary>
    /// <returns>已发送的 hello envelope（用于匹配 welcome.replyTo）。</returns>
    private async Task<WireEnvelope> SendHelloAsync()
    {
        var hello = WireMessageFactory.BuildHello(_opt);
        var envelope = WireMessageFactory.BuildHelloEnvelope(_opt, hello);
        await _transport.SendEnvelopeAsync(envelope).ConfigureAwait(false);
        _log.Info("handshake", "hello sent", ("messageId", envelope.MessageId), ("pid", Environment.ProcessId));
        return envelope;
    }

    /// <summary>等待并读取一行 welcome；超时、管道结束或 EOF 时记录对应错误并返回 null。</summary>
    /// <param name="cts">带 10s 超时的握手取消源。</param>
    /// <returns>读取到的行；失败时为 null。</returns>
    private async Task<string?> ReadLineAsync(CancellationTokenSource cts)
    {
        try
        {
            var line = await _transport.Reader.ReadLineAsync(cts.Token).ConfigureAwait(false);
            if (line is null)
            {
                _log.Error("handshake", "supervisor closed the pipe before welcome; exiting 2");
            }
            return line;
        }
        catch (OperationCanceledException)
        {
            _log.Error("handshake", "timed out or cancelled while waiting for welcome; exiting 2");
            return null;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            _log.Error("handshake", "pipe ended before welcome; exiting 2", ("error", ex.GetType().Name));
            return null;
        }
    }

    /// <summary>解析握手期间的一行 JSON；坏 JSON 或空 envelope 时记录错误并返回 null。</summary>
    /// <param name="line">原始行。</param>
    /// <returns>envelope；解析失败时为 null。</returns>
    private WireEnvelope? ParseEnvelope(string line)
    {
        WireEnvelope? message;
        try
        {
            message = TpJson.Deserialize<WireEnvelope>(line);
        }
        catch (JsonException)
        {
            _log.Error("handshake", "malformed JSON received before welcome; exiting 2");
            return null;
        }
        if (message is null)
        {
            _log.Error("handshake", "null envelope received before welcome; exiting 2");
        }
        return message;
    }

    /// <summary>处理 welcome 响应：核对 ok、可选的 workerId/sessionId，成功时记录 handshake complete。</summary>
    /// <param name="message">replyTo 指向 hello 的 response envelope。</param>
    /// <returns>握手结果退出码。</returns>
    private int CompleteWelcome(WireEnvelope message)
    {
        if (message.Ok != true)
        {
            _log.Error("handshake", "welcome was not ok; exiting 2", ("code", message.Error?.Code ?? ""), ("stage", message.Error?.Stage ?? ""));
            return WorkerExitCodes.StartupFailure;
        }

        var welcome = PayloadCodec.TryDecodeWelcome(message.Payload);
        if (welcome is not null && !IsWelcomeIdentityValid(welcome)) return WorkerExitCodes.StartupFailure;

        _log.Info("handshake", "welcome received; handshake complete", ("supervisorVersion", welcome?.SupervisorVersion ?? ""));
        return WorkerExitCodes.Ok;
    }

    /// <summary>核对 welcome 中非空的 workerId/sessionId；不符时记录错误并返回 false。</summary>
    /// <param name="welcome">已解码的 welcome payload。</param>
    /// <returns>身份匹配（或字段为空无需核对）时为 true。</returns>
    private bool IsWelcomeIdentityValid(WelcomePayload welcome)
    {
        if (!string.IsNullOrEmpty(welcome.WorkerId) && !string.Equals(welcome.WorkerId, _opt.WorkerId, StringComparison.Ordinal))
        {
            _log.Error("handshake", "welcome workerId does not match this worker; exiting 2");
            return false;
        }
        if (!string.IsNullOrEmpty(welcome.SessionId) && !string.Equals(welcome.SessionId, _opt.SessionId, StringComparison.Ordinal))
        {
            _log.Error("handshake", "welcome sessionId does not match THEMEPACK_WORKER_SESSION; exiting 2");
            return false;
        }
        return true;
    }
}

using System.IO.Pipes;
using System.Text.Json;
using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>
/// S0 fake worker 会话：通过 Supervisor 拥有的命名管道收发 JSON Lines。
/// 它是测试替身而非真实 provider，不触碰壁纸、IME、注册表或主机配置，唯一外部状态是
/// <c>&lt;externalDir&gt;\&lt;surface&gt;.json</c>。本类只做编排：读循环、路由、串行化状态变更与出站发送；
/// 业务动作在 <c>Handlers/</c>，状态机在 <c>State/</c>，传输在 <c>TransportChannel</c>。
/// </summary>
internal sealed class FakeWorkerSession
{
    /// <summary>入站协议行的最大字符数；超过视为坏行并以退出码 4 结束。</summary>
    private const int MaxIncomingLineChars = 4 * 1024 * 1024;

    /// <summary>worker 进程配置（fault/surface 等）。</summary>
    private readonly FakeWorkerOptions _opt;

    /// <summary>日志器。</summary>
    private readonly WorkerLog _log;

    /// <summary>命名管道传输通道（写锁、sequence、stop ack、关闭清理）。</summary>
    private readonly TransportChannel _transport;

    /// <summary>共享的内存状态机（prepared/active/暂停原因/状态字面）。</summary>
    private readonly WorkerState _state = new();

    /// <summary>重复 messageId 的终态回复缓存（最近 128 个）。</summary>
    private readonly ReplyCache _replyCache = new();

    /// <summary>状态变更请求的接收顺序串行队列。</summary>
    private readonly MutationQueue _mutations = new();

    /// <summary>错误对象工厂（固定 stage/surface/retryable）。</summary>
    private readonly WorkerErrorFactory _errors;

    /// <summary>prepare 业务动作处理器。</summary>
    private readonly PrepareHandler _prepare;

    /// <summary>commit 业务动作处理器。</summary>
    private readonly CommitHandler _commit;

    /// <summary>rollback 业务动作处理器。</summary>
    private readonly RollbackHandler _rollback;

    /// <summary>applyDelta 业务动作处理器。</summary>
    private readonly ApplyDeltaHandler _applyDelta;

    /// <summary>pause/resume 业务动作处理器。</summary>
    private readonly PauseResumeHandler _pauseResume;

    /// <summary>shutdown 取消源；stop、写失败或关闭时取消，用于结束 hang 与读循环。</summary>
    private readonly CancellationTokenSource _shutdownCts = new();

    /// <summary>状态变更互斥门：所有 6 个状态变更方法在此串行执行（hang 时保持占用）。</summary>
    private readonly SemaphoreSlim _stateGate = new(1, 1);

    /// <summary>握手期间提前收到的请求；握手成功后按到达顺序派发。</summary>
    private readonly List<WireEnvelope> _pending = new();

    /// <summary>是否已请求 stop（或已进入 stop 处理）；读循环据此以退出码 0 结束。</summary>
    private volatile bool _stopRequested;

    /// <summary>stop 是否已被首个请求认领（0 未认领、1 已认领），保证只回一个 ack。</summary>
    private int _stopInitiated;

    /// <summary>创建会话并组装传输、状态与业务动作处理器。</summary>
    /// <param name="options">worker 配置。</param>
    /// <param name="pipe">已连接的命名管道客户端。</param>
    /// <param name="store">外部状态存储。</param>
    /// <param name="log">日志器。</param>
    public FakeWorkerSession(FakeWorkerOptions options, NamedPipeClientStream pipe, ExternalStateStore store, WorkerLog log)
    {
        _opt = options;
        _log = log;
        _transport = new TransportChannel(options, pipe, log, _shutdownCts);
        _errors = new WorkerErrorFactory(options.Surface);
        var shutdownToken = _shutdownCts.Token;
        _prepare = new PrepareHandler(options, store, log, _state, _errors, shutdownToken);
        _commit = new CommitHandler(options, store, log, _state, _errors, shutdownToken);
        _rollback = new RollbackHandler(options, store, log, _state, _errors, shutdownToken);
        _applyDelta = new ApplyDeltaHandler(options, store, log, _state, _errors, shutdownToken);
        _pauseResume = new PauseResumeHandler(options, store, log, _state, _errors, shutdownToken);
    }

    /// <summary>运行会话：打开传输 → 握手 → 派发握手期间排队的请求 → 进入读循环；结束时清理传输并记录退出状态。</summary>
    /// <returns>进程退出码（0 正常 stop、1 管道关闭、2 启动失败、4 坏行、13 crash-before-commit）。</returns>
    public async Task<int> RunAsync()
    {
        _transport.Open();
        try
        {
            var handshake = new HandshakeRunner(_opt, _log, _transport, _pending, _shutdownCts.Token);
            var handshakeCode = await handshake.RunAsync().ConfigureAwait(false);
            if (handshakeCode != WorkerExitCodes.Ok) return handshakeCode;

            foreach (var queued in _pending.ToArray()) Dispatch(queued);
            _pending.Clear();

            return await ReadLoopAsync().ConfigureAwait(false);
        }
        finally
        {
            await _transport.CloseAsync().ConfigureAwait(false);
            _log.Info("exit", "fake worker stopping", ("state", _state.Label), ("stopRequested", _stopRequested));
        }
    }

    /// <summary>读循环：逐行读取 Supervisor 消息；空行/坏 JSON/超大行返回坏行退出码，EOF/IO 结束返回 1 或 0。</summary>
    /// <returns>退出码：收到 stop 为 0，否则管道关闭为 1，坏行为 4。</returns>
    private async Task<int> ReadLoopAsync()
    {
        while (!_stopRequested)
        {
            var (line, ended) = await ReadInboundLineAsync().ConfigureAwait(false);
            if (ended) break;
            if (_stopRequested) break;

            var exitCode = ProcessInboundLine(line!);
            if (exitCode is not null) return exitCode.Value;
        }
        return _stopRequested ? WorkerExitCodes.Ok : WorkerExitCodes.PipeClosed;
    }

    /// <summary>读取一行入站消息；EOF、取消或 IO 异常时记录对应警告并返回 ended=true。</summary>
    /// <returns>(行内容, 是否结束)；结束时行内容为 null。</returns>
    private async Task<(string? Line, bool Ended)> ReadInboundLineAsync()
    {
        try
        {
            var line = await _transport.Reader.ReadLineAsync(_shutdownCts.Token).ConfigureAwait(false);
            if (line is null)
            {
                if (!_stopRequested) _log.Warn("protocol", "supervisor closed the pipe without stop");
                return (null, true);
            }
            return (line, false);
        }
        catch (OperationCanceledException)
        {
            return (null, true);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            if (!_stopRequested) _log.Warn("protocol", "pipe read ended", ("error", ex.GetType().Name));
            return (null, true);
        }
    }

    /// <summary>校验并处理一行入站文本；需要终止进程时返回退出码，正常继续时返回 null。</summary>
    /// <param name="line">已读取的一行文本。</param>
    /// <returns>退出码或 null（继续读循环）。</returns>
    private int? ProcessInboundLine(string line)
    {
        if (line.Length == 0)
        {
            _log.Error("protocol", "empty line received from supervisor; closing");
            return WorkerExitCodes.BadLine;
        }
        if (line.Length > MaxIncomingLineChars)
        {
            _log.Error("protocol", "incoming line exceeds safety limit; closing");
            return WorkerExitCodes.BadLine;
        }
        if (!TryParseEnvelope(line, out var request)) return WorkerExitCodes.BadLine;
        if (request is null)
        {
            _log.Error("protocol", "null envelope received from supervisor; closing");
            return WorkerExitCodes.BadLine;
        }
        RouteInboundEnvelope(request);
        return null;
    }

    /// <summary>把一行 JSON 解析为 envelope；坏 JSON 时记录错误（含异常类型）并返回 false。</summary>
    /// <param name="line">原始行。</param>
    /// <param name="request">解析出的 envelope；失败时为 null。</param>
    /// <returns>解析成功时为 true。</returns>
    private bool TryParseEnvelope(string line, out WireEnvelope? request)
    {
        try
        {
            request = TpJson.Deserialize<WireEnvelope>(line);
            return true;
        }
        catch (JsonException ex)
        {
            _log.Error("protocol", "malformed JSON line received from supervisor; closing", ("error", ex.GetType().Name));
            request = null;
            return false;
        }
    }

    /// <summary>按 envelope.kind 分流：request 交给 Dispatch，response/event 忽略并记 info，未知 kind 记 warning。</summary>
    /// <param name="request">已解析的入站 envelope。</param>
    private void RouteInboundEnvelope(WireEnvelope request)
    {
        if (request.Kind == "request")
        {
            Dispatch(request);
        }
        else if (request.Kind is "response" or "event")
        {
            _log.Info("protocol", "ignored inbound non-request envelope", ("kind", request.Kind));
        }
        else
        {
            _log.Warn("protocol", "unknown envelope kind ignored", ("kind", request.Kind ?? ""));
        }
    }

    /// <summary>
    /// 派发请求：6 个状态变更方法按接收顺序追加到串行链（持 stateGate）；其余方法（health/describe/stop/未知）
    /// 不进入队列，直接在线程池执行，因此 hang 期间仍可响应。
    /// </summary>
    /// <param name="request">请求 envelope。</param>
    private void Dispatch(WireEnvelope request)
    {
        if (_stopRequested) return;
        var method = request.Method ?? "";
        if (IsStateChangingMethod(method))
        {
            _mutations.Enqueue(() => RunHandlerAsync(request));
            return;
        }
        _ = Task.Run(() => RunHandlerAsync(request));
    }

    /// <summary>判断方法是否属于需要按接收顺序串行化的 6 个状态变更方法。</summary>
    /// <param name="method">请求方法名。</param>
    /// <returns>属于状态变更方法时为 true。</returns>
    private static bool IsStateChangingMethod(string method)
        => method is "prepare" or "commit" or "rollback" or "applyDelta" or "pause" or "resume";

    /// <summary>请求处理任务的最后防线：捕获所有异常、记日志并尽力回 E_INTERNAL，绝不让进程崩溃。</summary>
    /// <param name="request">请求 envelope。</param>
    private async Task RunHandlerAsync(WireEnvelope request)
    {
        try
        {
            await HandleRequestAsync(request).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Last-resort guard: an exception on a handler task must never crash the process.
            _log.Error("handler", "unhandled exception on request handler task", ("method", request.Method ?? ""), ("error", ex.GetType().Name));
            try
            {
                var reply = WorkerReply.Failure(_errors.Internal());
                await SendReplyAsync(request, reply).ConfigureAwait(false);
            }
            catch
            {
                // Ignore: nothing else can be done for this request.
            }
        }
    }

    /// <summary>按方法名路由请求：只读方法/stop/状态变更/未知方法；不在此处捕获异常。</summary>
    /// <param name="request">请求 envelope。</param>
    /// <param name="method">请求方法名（缺失时为空串）。</param>
    private async Task RouteRequestAsync(WireEnvelope request, string method)
    {
        switch (method)
        {
            case "describe":
                await SendReplyAsync(request, BuildDescribeReply()).ConfigureAwait(false);
                return;
            case "health":
                await SendReplyAsync(request, BuildHealthReply()).ConfigureAwait(false);
                return;
            case "stop":
                await HandleStopAsync(request).ConfigureAwait(false);
                return;
            case "prepare":
            case "commit":
            case "rollback":
            case "applyDelta":
            case "pause":
            case "resume":
                await HandleStateChangingAsync(request, method).ConfigureAwait(false);
                return;
            default:
                await SendReplyAsync(request, WorkerReply.Failure(_errors.UnsupportedMethod(method))).ConfigureAwait(false);
                return;
        }
    }

    /// <summary>处理请求并兜底异常：异常时记日志并回 E_INTERNAL（与 RunHandlerAsync 的第二层兜底配合）。</summary>
    /// <param name="request">请求 envelope。</param>
    private async Task HandleRequestAsync(WireEnvelope request)
    {
        var method = request.Method ?? "";
        try
        {
            await RouteRequestAsync(request, method).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.Error("handler", "unhandled exception while handling request", ("method", method), ("error", ex.GetType().Name));
            await SendReplyAsync(request, WorkerReply.Failure(_errors.Internal())).ConfigureAwait(false);
        }
    }

    /// <summary>构造 describe 的固定成功回复（不受 fault 影响）。</summary>
    /// <returns>describe 回复。</returns>
    private WorkerReply BuildDescribeReply()
        => WorkerReply.Success(WireMessageFactory.BuildDescribePayload(_opt));

    /// <summary>构造 health 成功回复：generation/routeId 取当前生效代，响应 generation 恒用当前代（可为 null）。</summary>
    /// <returns>health 回复。</returns>
    private WorkerReply BuildHealthReply()
    {
        var current = _state.Current;
        return WorkerReply.Success(WireMessageFactory.BuildHealthResult(current), current?.Generation, generationSet: true);
    }

    /// <summary>
    /// 处理 stop：第一个 stop 回 ack 后关闭管道并退出 0；重复 stop 只置位/取消、不再回第二个 ack；
    /// stop 绕过状态队列，因此 hang 期间也能立即响应。
    /// </summary>
    /// <param name="request">stop 请求 envelope。</param>
    private async Task HandleStopAsync(WireEnvelope request)
    {
        if (Interlocked.Exchange(ref _stopInitiated, 1) != 0)
        {
            // Idempotent stop: a stop is already being acknowledged; never send a second ack.
            _stopRequested = true;
            _transport.CancelShutdown();
            return;
        }

        _stopRequested = true;
        _log.Info("stop", "stop requested; sending stopping ack and closing", ("messageId", request.MessageId), ("correlationId", request.CorrelationId));
        await _transport.AcknowledgeStopAsync(request).ConfigureAwait(false);
    }

    /// <summary>
    /// 串行执行状态变更：持 stateGate → 重复 messageId 命中则只重放缓存回复 → 执行业务动作 →
    /// 依次发送 preEvents/回复/postEvents → 记录终态回复与处理日志。挂起（null outcome）时不回复。
    /// </summary>
    /// <param name="request">请求 envelope。</param>
    /// <param name="method">状态变更方法名。</param>
    private async Task HandleStateChangingAsync(WireEnvelope request, string method)
    {
        await _stateGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_shutdownCts.IsCancellationRequested) return;
            if (await TryReplayCachedAsync(request, method).ConfigureAwait(false)) return;

            var outcome = await ExecuteOperationAsync(request, method).ConfigureAwait(false);
            // A null outcome means the operation is suspended (hang fault) or the worker is shutting down:
            // no terminal response is ever sent for the suspended request.
            if (outcome is null) return;

            await SendOutcomeAsync(request, outcome).ConfigureAwait(false);
            RememberOutcome(request, method, outcome);
        }
        finally
        {
            _stateGate.Release();
        }
    }

    /// <summary>若 messageId 命中终态缓存，则记日志并重发缓存回复（新 messageId/sequence、不重执行业务、不重发事件）。</summary>
    /// <param name="request">重复请求 envelope。</param>
    /// <param name="method">请求方法名（仅用于日志）。</param>
    /// <returns>命中并已重放时为 true。</returns>
    private async Task<bool> TryReplayCachedAsync(WireEnvelope request, string method)
    {
        if (string.IsNullOrEmpty(request.MessageId) || !_replyCache.TryGet(request.MessageId, out var cached)) return false;
        _log.Info("duplicate", "duplicate messageId; replaying cached terminal reply without re-executing", ("method", method), ("messageId", request.MessageId));
        await SendReplyAsync(request, cached).ConfigureAwait(false);
        return true;
    }

    /// <summary>按方法名调用对应处理器；处理器抛异常时记日志并返回 E_INTERNAL 结果（不向上抛出）。</summary>
    /// <param name="request">请求 envelope。</param>
    /// <param name="method">状态变更方法名。</param>
    /// <returns>操作结果；挂起故障时为 null。</returns>
    private async Task<OperationOutcome?> ExecuteOperationAsync(WireEnvelope request, string method)
    {
        try
        {
            return method switch
            {
                "prepare" => await _prepare.ExecuteAsync(request).ConfigureAwait(false),
                "commit" => await _commit.ExecuteAsync(request).ConfigureAwait(false),
                "rollback" => _rollback.ExecuteAsync(request),
                "applyDelta" => _applyDelta.ExecuteAsync(request),
                "pause" => _pauseResume.ExecuteAsync(request, isPause: true),
                "resume" => _pauseResume.ExecuteAsync(request, isPause: false),
                _ => null,
            };
        }
        catch (Exception ex)
        {
            _log.Error("handler", "operation threw; returning E_INTERNAL", ("method", method), ("error", ex.GetType().Name));
            return new OperationOutcome(WorkerReply.Failure(_errors.Internal()));
        }
    }

    /// <summary>按契约顺序发送操作结果：preEvents → 终态回复 → postEvents。</summary>
    /// <param name="request">触发本次操作的请求 envelope。</param>
    /// <param name="outcome">操作结果。</param>
    private async Task SendOutcomeAsync(WireEnvelope request, OperationOutcome outcome)
    {
        foreach (var preEvent in outcome.PreEvents)
        {
            await SendEventAsync(request, preEvent).ConfigureAwait(false);
        }
        await SendReplyAsync(request, outcome.Reply).ConfigureAwait(false);
        foreach (var postEvent in outcome.PostEvents)
        {
            await SendEventAsync(request, postEvent).ConfigureAwait(false);
        }
    }

    /// <summary>缓存本次终态回复（用于重复 messageId 重放）并记录 request handled 日志。</summary>
    /// <param name="request">请求 envelope。</param>
    /// <param name="method">请求方法名。</param>
    /// <param name="outcome">已发送的操作结果。</param>
    private void RememberOutcome(WireEnvelope request, string method, OperationOutcome outcome)
    {
        _replyCache.Remember(request.MessageId, outcome.Reply);
        _log.Info("request", "request handled", ("method", method), ("messageId", request.MessageId), ("correlationId", request.CorrelationId), ("ok", outcome.Reply.Ok), ("code", outcome.Reply.Error?.Code ?? ""));
    }

    /// <summary>发送响应 envelope 并记录 response sent 日志（生成新 messageId，回填 replyTo/correlationId）。</summary>
    /// <param name="request">对应的请求 envelope。</param>
    /// <param name="reply">终态回复。</param>
    private async Task SendReplyAsync(WireEnvelope request, WorkerReply reply)
    {
        var envelope = WireMessageFactory.BuildResponse(request, reply);
        await _transport.SendEnvelopeAsync(envelope).ConfigureAwait(false);
        _log.Info("send", "response sent", ("method", request.Method ?? ""), ("replyTo", request.MessageId), ("ok", reply.Ok), ("code", reply.Error?.Code ?? ""));
    }

    /// <summary>发送事件 envelope 并记录 event sent 日志。</summary>
    /// <param name="request">触发事件的请求 envelope。</param>
    /// <param name="outbound">事件描述。</param>
    private async Task SendEventAsync(WireEnvelope request, OutboundEvent outbound)
    {
        var envelope = WireMessageFactory.BuildEvent(request, outbound);
        await _transport.SendEnvelopeAsync(envelope).ConfigureAwait(false);
        _log.Info("send", "event sent", ("event", outbound.Event), ("correlationId", request.CorrelationId), ("generation", outbound.Generation ?? ""));
    }
}

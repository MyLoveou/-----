using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>WorkerProcess 的消息收发阶段：串行写入信封、发送响应、请求-响应匹配以及 describe/health 调用。</summary>
public sealed partial class WorkerProcess
{
    /// <summary>串行写出一条 JSONL 信封并刷新管道，写入过程由写锁保护。</summary>
    /// <param name="env">待发送的协议信封。</param>
    /// <param name="ct">取消令牌。</param>
    private async Task SendEnvelopeAsync(WireEnvelope env, CancellationToken ct = default)
    {
        var line = TpJson.Serialize(env) + "\n";
        await _writeLock.WaitAsync(ct);
        try
        {
            if (_writer == null) throw new ThemePackException(ErrorCodes.IpcMalformed, "worker writer not connected", "validate", Surface);
            await _writer.WriteAsync(line.AsMemory(), ct);
            await _writer.FlushAsync(ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>向 Worker 发送一条响应信封，可携带成功负载或错误对象。</summary>
    /// <param name="replyTo">被响应的消息 ID。</param>
    /// <param name="payload">成功时的响应负载。</param>
    /// <param name="ok">是否成功。</param>
    /// <param name="error">失败时的错误对象。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    private async Task SendResponseAsync(string replyTo, object? payload, bool ok = true, ErrorObject? error = null, CancellationToken cancellationToken = default)
    {
        var env = WorkerEnvelopeFactory.CreateResponse(replyTo, payload, ok, error, WorkerId, Interlocked.Increment(ref _outSeq));
        await SendEnvelopeAsync(env, cancellationToken);
    }

    /// <summary>尽力发送一条错误响应；发送失败时吞掉异常，避免覆盖原始错误。</summary>
    /// <param name="replyTo">被响应的消息 ID。</param>
    /// <param name="error">要回送的错误对象。</param>
    private async Task TrySendErrorAsync(string replyTo, ErrorObject error)
    {
        try { await SendResponseAsync(replyTo, null, false, error); } catch { }
    }

    /// <summary>向 Worker 发送请求并等待匹配的响应信封；超时、Worker 崩溃或响应失败时抛出 ThemePackException。</summary>
    /// <param name="method">协议方法名。</param>
    /// <param name="payload">请求负载。</param>
    /// <param name="correlationId">事务或系统关联 ID。</param>
    /// <param name="generation">可选的配置代际。</param>
    /// <param name="timeout">等待响应的超时时间。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>Worker 返回的成功响应信封。</returns>
    private async Task<WireEnvelope> RequestAsync(string method, object? payload, string correlationId, string? generation, TimeSpan timeout, CancellationToken ct)
    {
        if (_process == null || _process.HasExited || _reader == null || _writer == null)
            throw new ThemePackException(ErrorCodes.WorkerCrashed, "worker not running", "runtime", Surface);
        var messageId = Ids.NewMessageId();
        var tcs = new TaskCompletionSource<WireEnvelope>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[messageId] = tcs;
        try
        {
            var env = WorkerEnvelopeFactory.CreateRequest(messageId, method, payload, correlationId, generation,
                (int)timeout.TotalMilliseconds, WorkerId, Interlocked.Increment(ref _outSeq));
            await SendEnvelopeAsync(env, ct);
            return await AwaitResponseAsync(tcs, method, timeout, ct);
        }
        finally
        {
            _pending.TryRemove(messageId, out _);
        }
    }

    /// <summary>等待指定请求的响应：超时转为 IpcTimeout，响应标记失败时还原 Worker 错误对象。</summary>
    /// <param name="tcs">接收响应信封的完成源。</param>
    /// <param name="method">协议方法名，用于生成错误消息。</param>
    /// <param name="timeout">等待响应的超时时间。</param>
    /// <param name="ct">调用方的取消令牌。</param>
    /// <returns>Worker 返回的成功响应信封。</returns>
    private async Task<WireEnvelope> AwaitResponseAsync(TaskCompletionSource<WireEnvelope> tcs, string method, TimeSpan timeout, CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(timeout);
        WireEnvelope resp;
        try
        {
            resp = await tcs.Task.WaitAsync(linked.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ThemePackException(ErrorCodes.IpcTimeout, $"worker {method} timeout after {timeout.TotalMilliseconds:0}ms", "apply", Surface);
        }
        if (resp.Ok != true)
            throw new ThemePackException(resp.Error ?? ErrorObject.Of(ErrorCodes.Internal, $"worker {method} failed", "apply", Surface));
        return resp;
    }

    /// <summary>请求 Worker 描述自身能力，返回原始 JSON 负载。</summary>
    /// <param name="correlationId">事务或系统关联 ID。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>describe 响应的原始 JSON 文本；无负载时返回 <c>{}</c>。</returns>
    public async Task<string> DescribeAsync(string correlationId, CancellationToken ct = default)
    {
        var resp = await RequestAsync("describe", null, correlationId, null, _options.RequestTimeout, ct);
        return resp.Payload?.GetRawText() ?? "{}";
    }

    /// <summary>请求 Worker 健康检查并刷新最近健康状态与心跳时间。</summary>
    /// <param name="correlationId">事务或系统关联 ID。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>解析出的健康事件；解析失败时返回 null。</returns>
    public async Task<WorkerHealthEvent?> HealthAsync(string correlationId, CancellationToken ct = default)
    {
        var resp = await RequestAsync("health", new { includeMetrics = false }, correlationId, null, _options.HealthTimeout, ct);
        var h = TpJson.FromElement<WorkerHealthEvent>(resp.Payload);
        if (h != null)
        {
            LastHealthStatus = h.Status;
            LastHealthAt = h.LastHeartbeatAt;
        }
        return h;
    }
}

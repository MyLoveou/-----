using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>Worker 协议信封工厂：集中构造 supervisor 发往 Worker 的 request 与 response 信封，保证字段约定一致。</summary>
internal static class WorkerEnvelopeFactory
{
    /// <summary>构造一条 supervisor 发起的请求信封。</summary>
    /// <param name="messageId">本次请求的消息 ID，用于匹配响应。</param>
    /// <param name="method">协议方法名，例如 prepare、commit、health。</param>
    /// <param name="payload">请求负载；为 null 时不写入负载。</param>
    /// <param name="correlationId">事务或系统关联 ID。</param>
    /// <param name="generation">可选的配置代际。</param>
    /// <param name="deadlineMs">请求的截止毫秒数。</param>
    /// <param name="workerId">目标 Worker 标识。</param>
    /// <param name="sequence">出站消息序号。</param>
    /// <returns>可直接序列化发送的请求信封。</returns>
    internal static WireEnvelope CreateRequest(string messageId, string method, object? payload, string correlationId,
        string? generation, int deadlineMs, string workerId, long sequence)
    {
        return new WireEnvelope
        {
            Kind = "request",
            MessageId = messageId,
            CorrelationId = correlationId,
            Sequence = sequence,
            From = "supervisor",
            To = workerId,
            WorkerId = workerId,
            Generation = generation,
            Method = method,
            Payload = payload == null ? null : TpJson.ToElement(payload),
            DeadlineMs = deadlineMs,
            SentAt = Time.NowIso(),
        };
    }

    /// <summary>构造一条 supervisor 发给 Worker 的响应信封。</summary>
    /// <param name="replyTo">被响应的消息 ID，通常是 Worker 的 hello 消息。</param>
    /// <param name="payload">成功时的响应负载。</param>
    /// <param name="ok">是否成功；失败时忽略负载并写入错误对象。</param>
    /// <param name="error">失败时的错误对象。</param>
    /// <param name="workerId">目标 Worker 标识。</param>
    /// <param name="sequence">出站消息序号。</param>
    /// <returns>可直接序列化发送的响应信封。</returns>
    internal static WireEnvelope CreateResponse(string replyTo, object? payload, bool ok, ErrorObject? error, string workerId, long sequence)
    {
        return new WireEnvelope
        {
            Kind = "response",
            MessageId = Ids.NewMessageId(),
            ReplyTo = replyTo,
            CorrelationId = "sys-worker-" + workerId,
            Sequence = sequence,
            From = "supervisor",
            To = workerId,
            WorkerId = workerId,
            Ok = ok,
            Payload = ok ? TpJson.ToElement(payload) : null,
            Error = error,
            SentAt = Time.NowIso(),
        };
    }
}

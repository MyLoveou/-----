using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>集中构造出站协议 envelope、事件与成功 payload，保证各处理器输出形状一致。</summary>
internal static class WireMessageFactory
{
    /// <summary>构造 hello 请求 payload：能力与配置格式固定，不含 token/nonce/session。</summary>
    /// <param name="opt">当前 worker 配置。</param>
    /// <returns>hello payload。</returns>
    public static WorkerHello BuildHello(FakeWorkerOptions opt) => new()
    {
        WorkerId = opt.WorkerId,
        BootId = opt.BootId,
        Role = opt.Role,
        Surface = opt.Surface,
        ProviderId = opt.ProviderId,
        ProviderVersion = opt.ProviderVersion,
        ProtocolVersions = new List<string> { Wire.ProtocolVersion },
        Capabilities = new List<WorkerCapability>
        {
            new() { Id = "fake." + opt.Surface, Version = "1.0.0" },
        },
        ConfigFormats = new List<WorkerConfigFormat>
        {
            new() { Kind = "fake-config", Versions = new List<string> { "1" } },
        },
        Pid = Environment.ProcessId,
        StartedAt = Time.NowIso(),
    };

    /// <summary>把 hello payload 包装成请求 envelope（correlationId 固定为 sys-worker-hello）。</summary>
    /// <param name="opt">当前 worker 配置。</param>
    /// <param name="hello">已构造的 hello payload。</param>
    /// <returns>待发送的 hello 请求 envelope。</returns>
    public static WireEnvelope BuildHelloEnvelope(FakeWorkerOptions opt, WorkerHello hello) => new()
    {
        Kind = "request",
        MessageId = Ids.NewMessageId(),
        CorrelationId = "sys-worker-hello",
        Method = "hello",
        WorkerId = opt.WorkerId,
        Payload = TpJson.ToElement(hello),
    };

    /// <summary>构造响应 envelope：回填 replyTo/correlationId，并按 reply.GenerationSet 决定 generation。</summary>
    /// <param name="request">对应的请求 envelope。</param>
    /// <param name="reply">终态回复。</param>
    /// <returns>待发送的响应 envelope。</returns>
    public static WireEnvelope BuildResponse(WireEnvelope request, WorkerReply reply) => new()
    {
        Kind = "response",
        MessageId = Ids.NewMessageId(),
        ReplyTo = request.MessageId,
        CorrelationId = request.CorrelationId,
        Generation = reply.GenerationSet ? reply.Generation : request.Generation,
        Ok = reply.Ok,
        Payload = reply.Payload,
        Error = reply.Error,
    };

    /// <summary>构造事件 envelope：继承请求的 correlationId，事件 payload 序列化为 JSON 元素。</summary>
    /// <param name="request">触发事件的请求 envelope。</param>
    /// <param name="outbound">事件描述。</param>
    /// <returns>待发送的事件 envelope。</returns>
    public static WireEnvelope BuildEvent(WireEnvelope request, OutboundEvent outbound) => new()
    {
        Kind = "event",
        MessageId = Ids.NewMessageId(),
        CorrelationId = request.CorrelationId,
        Generation = outbound.Generation,
        Event = outbound.Event,
        Payload = TpJson.ToElement(outbound.Payload),
    };

    /// <summary>构造 stop ack 响应：ok=true、payload={stopping:true}，沿用请求 generation。</summary>
    /// <param name="request">stop 请求 envelope。</param>
    /// <returns>待发送的 stop ack envelope。</returns>
    public static WireEnvelope BuildStopAck(WireEnvelope request) => new()
    {
        Kind = "response",
        MessageId = Ids.NewMessageId(),
        ReplyTo = request.MessageId,
        CorrelationId = request.CorrelationId,
        Generation = request.Generation,
        Ok = true,
        Payload = TpJson.ToElement(new StopResult { Stopping = true }),
    };

    /// <summary>构造 state 事件 payload。</summary>
    /// <param name="state">迁移后的状态字面。</param>
    /// <param name="previousState">迁移前状态字面。</param>
    /// <param name="generation">事件对应的 generation；可为 null。</param>
    /// <param name="routeId">事件对应的 routeId；可为 null。</param>
    /// <param name="reason">触发原因（prepare-requested/commit/rollback/pause/resume）。</param>
    /// <returns>state 事件 payload。</returns>
    public static WorkerStateEvent BuildStateEvent(string state, string? previousState, string? generation, string? routeId, string reason) => new()
    {
        State = state,
        PreviousState = previousState,
        Generation = generation,
        RouteId = routeId,
        Reason = reason,
    };

    /// <summary>构造 firstFrame 事件 payload（monitor-1，frameTimeMs 1.0）。</summary>
    /// <param name="snapshot">已 commit 生效的代快照。</param>
    /// <returns>firstFrame 事件 payload。</returns>
    public static WorkerFirstFrameEvent BuildFirstFrame(GenerationSnapshot snapshot) => new()
    {
        Generation = snapshot.Generation,
        RouteId = snapshot.RouteId,
        MonitorId = "monitor-1",
        PresentedAt = Time.NowIso(),
        FrameTimeMs = 1.0,
    };

    /// <summary>构造 describe 成功 payload（固定字段值，仅 provider 身份来自配置）。</summary>
    /// <param name="opt">当前 worker 配置。</param>
    /// <returns>describe payload。</returns>
    public static DescribePayload BuildDescribePayload(FakeWorkerOptions opt) => new()
    {
        ProviderId = opt.ProviderId,
        ProviderVersion = opt.ProviderVersion,
        Node = "fake",
        Capabilities = new List<WorkerCapability>
        {
            new() { Id = "fake." + opt.Surface, Version = "1.0.0" },
        },
        Modes = new List<string> { "live", "preview" },
        ReloadMode = "new-worker",
        ApplyModes = new List<string> { "in-place", "rebuild" },
        LayoutEdit = false,
        Outputs = new List<string> { "fake" },
        A11y = false,
    };

    /// <summary>构造 health 成功 payload：无当前代时省略 generation/routeId，lastHeartbeatAt 取当前时刻。</summary>
    /// <param name="current">当前生效代快照；可为 null。</param>
    /// <returns>health payload。</returns>
    public static HealthResult BuildHealthResult(GenerationSnapshot? current) => new()
    {
        Status = "healthy",
        Generation = current?.Generation,
        RouteId = current?.RouteId,
        LastHeartbeatAt = Time.NowIso(),
        MissedHeartbeats = 0,
    };

    /// <summary>构造 prepare 成功 payload。</summary>
    /// <param name="snapshot">prepare 生成的代快照。</param>
    /// <returns>prepare payload。</returns>
    public static PrepareResult BuildPrepareResult(GenerationSnapshot snapshot) => new()
    {
        Prepared = true,
        Generation = snapshot.Generation,
        RouteId = snapshot.RouteId,
        ConfigDigest = snapshot.ConfigDigest,
        LoadedAssets = new List<string>(),
    };

    /// <summary>构造 commit 成功 payload。</summary>
    /// <param name="snapshot">已 commit 的代快照。</param>
    /// <returns>commit payload。</returns>
    public static CommitResult BuildCommitResult(GenerationSnapshot snapshot) => new()
    {
        Committed = true,
        Generation = snapshot.Generation,
        RouteId = snapshot.RouteId,
        ConfigDigest = snapshot.ConfigDigest,
        Visible = true,
    };

    /// <summary>构造 pause 成功 payload：effectiveReasons 非空即 paused=true。</summary>
    /// <param name="effectiveReasons">覆盖后的有效原因（已排序）。</param>
    /// <returns>pause payload。</returns>
    public static PauseResult BuildPauseResult(List<string> effectiveReasons) => new()
    {
        Paused = effectiveReasons.Count > 0,
        EffectiveReasons = effectiveReasons,
    };

    /// <summary>构造 resume 成功 payload：effectiveReasons 为空即 resumed=true。</summary>
    /// <param name="effectiveReasons">覆盖后的有效原因（已排序）。</param>
    /// <returns>resume payload。</returns>
    public static ResumeResult BuildResumeResult(List<string> effectiveReasons) => new()
    {
        Resumed = effectiveReasons.Count == 0,
        EffectiveReasons = effectiveReasons,
    };
}

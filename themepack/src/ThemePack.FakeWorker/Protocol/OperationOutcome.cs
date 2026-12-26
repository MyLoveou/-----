namespace ThemePack.FakeWorker;

/// <summary>一次串行操作的结果：响应之前与之后分别要发送的事件，以及终态回复。</summary>
internal sealed class OperationOutcome
{
    /// <summary>创建操作结果。</summary>
    /// <param name="reply">终态回复。</param>
    /// <param name="preEvents">响应之前发送的事件（如 prepare 的 state Ready）；可为 null。</param>
    /// <param name="postEvents">响应之后发送的事件（如 commit 的 state Active 与 firstFrame）；可为 null。</param>
    public OperationOutcome(WorkerReply reply, IEnumerable<OutboundEvent>? preEvents = null, IEnumerable<OutboundEvent>? postEvents = null)
    {
        Reply = reply;
        if (preEvents is not null) PreEvents.AddRange(preEvents);
        if (postEvents is not null) PostEvents.AddRange(postEvents);
    }

    /// <summary>终态回复（写入 response envelope）。</summary>
    public WorkerReply Reply { get; }

    /// <summary>响应之前发送的事件列表。</summary>
    public List<OutboundEvent> PreEvents { get; } = new();

    /// <summary>响应之后发送的事件列表。</summary>
    public List<OutboundEvent> PostEvents { get; } = new();
}

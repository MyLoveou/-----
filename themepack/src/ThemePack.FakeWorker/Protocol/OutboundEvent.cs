namespace ThemePack.FakeWorker;

/// <summary>待发送的事件：事件名、payload 对象与 envelope generation。</summary>
internal sealed class OutboundEvent
{
    /// <summary>创建出站事件描述。</summary>
    /// <param name="eventName">事件名（如 state/firstFrame）。</param>
    /// <param name="payload">事件 payload 对象，发送时序列化为 JSON 元素。</param>
    /// <param name="generation">事件 envelope 的 generation；可为 null。</param>
    public OutboundEvent(string eventName, object payload, string? generation)
    {
        Event = eventName;
        Payload = payload;
        Generation = generation;
    }

    /// <summary>事件名（写入 envelope.event）。</summary>
    public string Event { get; }

    /// <summary>事件 payload 对象，发送时序列化为 JSON 元素。</summary>
    public object Payload { get; }

    /// <summary>事件 envelope 的 generation；可为 null。</summary>
    public string? Generation { get; }
}

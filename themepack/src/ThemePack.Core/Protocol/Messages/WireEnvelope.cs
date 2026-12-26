using System.Text.Json;

namespace ThemePack.Core;

/// <summary>worker 与控制通道统一的消息信封，承载请求、响应与事件的路由、关联和负载信息。</summary>
public sealed class WireEnvelope
{
    /// <summary>协议版本，默认取 Wire.ProtocolVersion。</summary>
    public string ProtocolVersion { get; set; } = Wire.ProtocolVersion;

    /// <summary>信封类型：request、response 或 event。</summary>
    public string Kind { get; set; } = "request";

    /// <summary>消息唯一标识，用于响应回填与重复检测。</summary>
    public string MessageId { get; set; } = Ids.NewMessageId();

    /// <summary>响应所针对的请求消息标识；非响应消息为空。</summary>
    public string? ReplyTo { get; set; }

    /// <summary>关联标识（如事务 txId、操作 opId 或系统通道名），用于串联同一业务链路的消息。</summary>
    public string CorrelationId { get; set; } = "sys-s0";

    /// <summary>发送方在当前连接上的单调递增序号。</summary>
    public long Sequence { get; set; }

    /// <summary>发送方标识（"supervisor" 或 workerId）。</summary>
    public string From { get; set; } = "";

    /// <summary>接收方标识（"supervisor" 或 workerId）；可空。</summary>
    public string? To { get; set; }

    /// <summary>消息所属的 worker 标识；可空。</summary>
    public string? WorkerId { get; set; }

    /// <summary>消息所属的 generation；可空。</summary>
    public string? Generation { get; set; }

    /// <summary>请求的超时预算（毫秒）；可空。</summary>
    public int? DeadlineMs { get; set; }

    /// <summary>消息发送时间（ISO-8601 UTC）；可空。</summary>
    public string? SentAt { get; set; }

    /// <summary>请求方法名（如 hello、prepare、commit）；仅请求使用。</summary>
    public string? Method { get; set; }

    /// <summary>事件名（如 state、firstFrame、health）；仅事件使用。</summary>
    public string? Event { get; set; }

    /// <summary>消息负载的原始 JSON 元素；可空。</summary>
    public JsonElement? Payload { get; set; }

    /// <summary>响应是否成功；仅响应使用。</summary>
    public bool? Ok { get; set; }

    /// <summary>失败响应所携带的结构化错误对象；成功或非响应消息为空。</summary>
    public ErrorObject? Error { get; set; }
}

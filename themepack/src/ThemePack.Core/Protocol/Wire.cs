using System.Text.Json;

namespace ThemePack.Core;

/// <summary>v0 原型阶段的 worker 与控制消息协议入口；S0 只实现 spike 所需的子集，最终协议帧以设计契约（03 文档）为准。</summary>
public static class Wire
{
    /// <summary>当前 worker 协议版本。</summary>
    public const string ProtocolVersion = "1.0";

    /// <summary>将对象序列化为协议负载的 JSON 元素。</summary>
    /// <param name="value">要序列化的负载对象。</param>
    /// <returns>按 TpJson 约定序列化得到的 JsonElement。</returns>
    public static JsonElement Payload(object value) => TpJson.ToElement(value);

    /// <summary>将协议负载的 JSON 元素反序列化为指定类型。</summary>
    /// <typeparam name="T">目标负载类型。</typeparam>
    /// <param name="payload">待反序列化的 JSON 负载；可为空。</param>
    /// <returns>反序列化结果；负载为空时返回默认值。</returns>
    public static T? Decode<T>(JsonElement? payload) => TpJson.FromElement<T>(payload);
}

using System.Text.Json;
using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>对入站 payload 做容错解码：格式不符时返回 null，由调用方映射为 invalid-payload 错误。</summary>
internal static class PayloadCodec
{
    /// <summary>把 JSON 元素解码为指定 payload 类型；缺失、类型不符或字段非法时返回 null。</summary>
    /// <typeparam name="T">目标 payload 类型。</typeparam>
    /// <param name="payload">请求 envelope 中的 payload 元素，可能为 null。</param>
    /// <returns>解码结果；无法解码时为 null。</returns>
    public static T? Decode<T>(JsonElement? payload) where T : class
    {
        if (payload is null) return null;
        try
        {
            return Wire.Decode<T>(payload);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>尝试解码 welcome payload；welcome 无需被完整理解，解码失败时返回 null。</summary>
    /// <param name="payload">welcome 响应中的 payload 元素。</param>
    /// <returns>解码出的 welcome；不可解码时为 null。</returns>
    public static WelcomePayload? TryDecodeWelcome(JsonElement? payload)
    {
        if (payload is null) return null;
        try
        {
            return TpJson.FromElement<WelcomePayload>(payload);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException)
        {
            // "welcome" does not have to be decoded for the S0 spike.
            return null;
        }
    }
}

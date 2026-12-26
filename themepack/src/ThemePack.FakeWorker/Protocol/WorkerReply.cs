using System.Text.Json;
using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>一次请求的终态回复；事件不属于缓存回复的一部分。</summary>
internal sealed class WorkerReply
{
    /// <summary>响应是否成功（写入 response.ok）。</summary>
    public bool Ok { get; init; }

    /// <summary>成功响应的 payload；失败响应为 null（JSON 中省略）。</summary>
    public JsonElement? Payload { get; init; }

    /// <summary>失败响应的 error 对象；成功响应为 null（JSON 中省略）。</summary>
    public ErrorObject? Error { get; init; }

    /// <summary>响应 envelope 的 generation；仅当 <see cref="GenerationSet"/> 为 true 时覆盖请求 generation。</summary>
    public string? Generation { get; init; }

    /// <summary>是否用 <see cref="Generation"/> 覆盖响应 envelope 的 generation（false 时沿用请求 generation）。</summary>
    public bool GenerationSet { get; init; }

    /// <summary>构造成功响应：把 payload 序列化为 JSON 元素并指定响应 generation。</summary>
    /// <param name="payload">成功 payload 对象。</param>
    /// <param name="generation">响应 generation；默认 null。</param>
    /// <param name="generationSet">是否用 generation 覆盖请求值；默认 true。</param>
    /// <returns>可直接发送的成功回复。</returns>
    public static WorkerReply Success(object payload, string? generation = null, bool generationSet = true) => new()
    {
        Ok = true,
        Payload = TpJson.ToElement(payload),
        Generation = generation,
        GenerationSet = generationSet,
    };

    /// <summary>构造成功响应：直接使用已有 JSON 元素作为 payload（用于显式 null 字段的手工 payload）。</summary>
    /// <param name="payload">已构造的 payload 元素。</param>
    /// <param name="generation">响应 generation。</param>
    /// <param name="generationSet">是否用 generation 覆盖请求值。</param>
    /// <returns>可直接发送的成功回复。</returns>
    public static WorkerReply SuccessElement(JsonElement payload, string? generation, bool generationSet) => new()
    {
        Ok = true,
        Payload = payload,
        Generation = generation,
        GenerationSet = generationSet,
    };

    /// <summary>构造失败响应：只携带 error，不含 payload。</summary>
    /// <param name="error">失败错误对象。</param>
    /// <returns>可直接发送的失败回复。</returns>
    public static WorkerReply Failure(ErrorObject error) => new()
    {
        Ok = false,
        Error = error,
    };
}

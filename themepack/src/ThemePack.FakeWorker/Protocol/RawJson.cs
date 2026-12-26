using System.Text.Json;

namespace ThemePack.FakeWorker;

/// <summary>显式 JSON null 属于契约时使用的手工 payload 构造。</summary>
internal static class RawJson
{
    /// <summary>构造 rollback 成功响应：<c>{restored:true, generation:&lt;string|null&gt;, visible:bool}</c>。</summary>
    /// <param name="generation">恢复后的 generation；null 时显式输出 JSON null。</param>
    /// <param name="visible">恢复后外部外观是否可见。</param>
    /// <returns>可直接作为响应 payload 的 JSON 元素。</returns>
    public static JsonElement RollbackResult(string? generation, bool visible)
    {
        var json = "{\"restored\":true,\"generation\":" + (generation is null ? "null" : JsonSerializer.Serialize(generation)) +
                   ",\"visible\":" + (visible ? "true" : "false") + "}";
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}

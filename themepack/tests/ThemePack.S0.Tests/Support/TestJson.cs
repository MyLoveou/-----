using System.Text.Json;

namespace ThemePack.S0.Tests;

/// <summary>测试中读取 JSON 文件、构造 Profile 数值取值与读取 status 字段的公共工具。</summary>
public static class TestJson
{
    /// <summary>解析 JSON 文件并返回根元素；适合读取已落盘的 transaction、op 与外部状态文件。</summary>
    public static JsonElement ReadElement(string path) => Parse(File.ReadAllText(path));

    /// <summary>解析 JSON 文本并返回根元素。</summary>
    public static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement;

    /// <summary>把数值序列化为 JsonElement，用于构造 Profile 覆盖值。</summary>
    public static JsonElement Number(double value) => JsonSerializer.SerializeToElement(value);

    /// <summary>判断 status.get 响应中的 active 是否缺失或为 null。</summary>
    public static bool HasNoActive(JsonElement status)
        => !status.TryGetProperty("active", out var active) || active.ValueKind == JsonValueKind.Null;

    /// <summary>判断 status.get 响应中的 previous 是否缺失或为 null。</summary>
    public static bool HasNoPrevious(JsonElement status)
        => !status.TryGetProperty("previous", out var previous) || previous.ValueKind == JsonValueKind.Null;

    /// <summary>读取 status.get 响应中 Active 的 generation 字符串。</summary>
    public static string? ActiveGeneration(JsonElement status)
        => status.GetProperty("active").GetProperty("generation").GetString();

    /// <summary>读取 status.get 响应中 Previous 的 generation 字符串。</summary>
    public static string? PreviousGeneration(JsonElement status)
        => status.GetProperty("previous").GetProperty("active").GetProperty("generation").GetString();
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ThemePack.Core;

/// <summary>ThemePack 的 JSON 约定（camelCase、忽略 null、读取忽略大小写）以及摘要与编码工具。</summary>
public static class TpJson
{
    /// <summary>默认 JSON 序列化选项：camelCase 命名、读取大小写不敏感、忽略 null、不缩进。</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    /// <summary>状态文件落盘使用的 JSON 序列化选项：沿用默认约定并启用缩进。</summary>
    public static readonly JsonSerializerOptions FileOptions = new(Options) { WriteIndented = true };

    /// <summary>将对象序列化为 JSON 字符串。</summary>
    /// <typeparam name="T">要序列化的对象类型。</typeparam>
    /// <param name="value">要序列化的对象。</param>
    /// <param name="indented">是否使用缩进格式，默认 false。</param>
    /// <returns>序列化得到的 JSON 字符串。</returns>
    public static string Serialize<T>(T value, bool indented = false)
        => JsonSerializer.Serialize(value, indented ? FileOptions : Options);

    /// <summary>将 JSON 字符串反序列化为指定类型；结果为 null 时视为非法输入并抛出异常。</summary>
    /// <typeparam name="T">目标类型。</typeparam>
    /// <param name="json">待反序列化的 JSON 字符串。</param>
    /// <returns>反序列化得到的非空对象。</returns>
    public static T Deserialize<T>(string json)
        => JsonSerializer.Deserialize<T>(json, Options) ?? throw new InvalidOperationException("null json");

    /// <summary>将对象序列化为 JsonElement，便于写入事件、事务与协议负载。</summary>
    /// <typeparam name="T">要序列化的对象类型。</typeparam>
    /// <param name="value">要序列化的对象。</param>
    /// <returns>按默认 JSON 约定表示的 JsonElement。</returns>
    public static JsonElement ToElement<T>(T value)
        => JsonSerializer.SerializeToElement(value, Options);

    /// <summary>从可选 JsonElement 反序列化为指定类型；元素为空时返回默认值。</summary>
    /// <typeparam name="T">目标类型。</typeparam>
    /// <param name="element">待反序列化的 JSON 元素；可为空。</param>
    /// <returns>反序列化结果；元素为空时为 T 的默认值。</returns>
    public static T? FromElement<T>(JsonElement? element)
        => element is null ? default : JsonSerializer.Deserialize<T>(element.Value, Options);

    /// <summary>计算字节数组的 SHA-256 摘要，并返回小写十六进制字符串。</summary>
    /// <param name="bytes">参与摘要计算的字节。</param>
    /// <returns>64 位小写十六进制摘要字符串（不带前缀）。</returns>
    public static string Sha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>计算 UTF-8 文本的 SHA-256 摘要，并返回小写十六进制字符串。</summary>
    /// <param name="text">参与摘要计算的文本。</param>
    /// <returns>64 位小写十六进制摘要字符串（不带前缀）。</returns>
    public static string Sha256Hex(string text) => Sha256Hex(Encoding.UTF8.GetBytes(text));

    /// <summary>计算字节数组的 SHA-256 摘要，并返回带 "sha256:" 前缀的字符串。</summary>
    /// <param name="bytes">参与摘要计算的字节。</param>
    /// <returns>形如 "sha256:&lt;64hex&gt;" 的摘要字符串。</returns>
    public static string Sha256Prefixed(byte[] bytes) => "sha256:" + Sha256Hex(bytes);

    /// <summary>计算 UTF-8 文本的 SHA-256 摘要，并返回带 "sha256:" 前缀的字符串。</summary>
    /// <param name="text">参与摘要计算的文本。</param>
    /// <returns>形如 "sha256:&lt;64hex&gt;" 的摘要字符串。</returns>
    public static string Sha256Prefixed(string text) => "sha256:" + Sha256Hex(text);

    /// <summary>将字节数组编码为无填充的 Base64URL 字符串。</summary>
    /// <param name="bytes">要编码的字节。</param>
    /// <returns>不含 "=" 填充、以 "-" 与 "_" 替代 "+" 与 "/" 的 Base64 编码结果。</returns>
    public static string ToBase64Url(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

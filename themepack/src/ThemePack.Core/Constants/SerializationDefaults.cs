using System.Text.Json;
using System.Text.Json.Serialization;

namespace ThemePack.Core;

/// <summary>全仓库共享的 JSON 序列化默认配置；序列化行为变化只需改这里，不在 TpJson 或其他工具中散落重复创建。</summary>
public static class SerializationDefaults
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
}

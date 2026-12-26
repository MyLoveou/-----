using System.Text.Json;

namespace ThemePack.FakeWorker;

/// <summary>
/// Supervisor 产出的 resolved config 的严格读取器（prepare 使用）：文件必须存在且为 JSON object。
/// 主题身份按文档化的顶层字段读取并兼容少量嵌套回退；不解释 options/pointer，也从不写配置。
/// </summary>
internal static class ConfigReader
{
    /// <summary>读取并校验配置文件；成功时返回主题身份快照，失败时返回稳定的小写 reason。</summary>
    /// <param name="configPath">Supervisor 提供的配置文件路径。</param>
    /// <param name="config">成功时的主题身份快照；失败时为 null。</param>
    /// <param name="reason">失败原因（missing-config-path/config-not-found/...）。</param>
    /// <returns>文件存在、可读且根节点为 JSON object 时为 true。</returns>
    public static bool TryRead(string? configPath, out ConfigSnapshot? config, out string reason)
    {
        config = null;
        if (string.IsNullOrWhiteSpace(configPath))
        {
            reason = "missing-config-path";
            return false;
        }
        if (!TryReadText(configPath, out var text, out reason)) return false;
        if (!TryParseObject(text, out var document, out reason)) return false;

        using (document)
        {
            var root = document!.RootElement;
            config = new ConfigSnapshot(ReadThemeId(root), ReadThemeVersion(root));
            return true;
        }
    }

    /// <summary>读取配置文件文本；文件缺失或不可读时返回对应 reason。</summary>
    private static bool TryReadText(string path, out string text, out string reason)
    {
        text = "";
        reason = "";
        try
        {
            if (!File.Exists(path))
            {
                reason = "config-not-found";
                return false;
            }
            text = File.ReadAllText(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            reason = "config-not-readable";
            return false;
        }
    }

    /// <summary>按严格 JSON 规则解析文本并确认根节点是 object；失败时释放文档并给出 reason。</summary>
    private static bool TryParseObject(string text, out JsonDocument? document, out string reason)
    {
        document = null;
        reason = "";
        try
        {
            document = JsonDocument.Parse(text, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 64,
            });
        }
        catch (JsonException)
        {
            reason = "config-invalid-json";
            return false;
        }
        if (document.RootElement.ValueKind == JsonValueKind.Object) return true;

        document.Dispose();
        document = null;
        reason = "config-not-object";
        return false;
    }

    /// <summary>读取主题 ID：顶层 themeId，其次 theme.id/theme.themeId，最后 meta.themeId。</summary>
    private static string ReadThemeId(JsonElement root)
    {
        var value = ReadString(root, "themeId");
        if (value.Length > 0) return value;
        value = ReadNestedString(root, "theme", "id");
        if (value.Length > 0) return value;
        value = ReadNestedString(root, "theme", "themeId");
        if (value.Length > 0) return value;
        return ReadNestedString(root, "meta", "themeId");
    }

    /// <summary>读取主题版本：顶层 themeVersion，其次 theme.version/theme.themeVersion，最后 meta.themeVersion。</summary>
    private static string ReadThemeVersion(JsonElement root)
    {
        var value = ReadString(root, "themeVersion");
        if (value.Length > 0) return value;
        value = ReadNestedString(root, "theme", "version");
        if (value.Length > 0) return value;
        value = ReadNestedString(root, "theme", "themeVersion");
        if (value.Length > 0) return value;
        return ReadNestedString(root, "meta", "themeVersion");
    }

    /// <summary>从 object 的指定属性读取字符串；属性缺失或不是字符串时返回空串。</summary>
    private static string ReadString(JsonElement obj, string name)
    {
        if (obj.ValueKind != JsonValueKind.Object) return "";
        return obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
    }

    /// <summary>从嵌套 object 读取字符串：父属性必须是 object，否则返回空串。</summary>
    private static string ReadNestedString(JsonElement root, string parentName, string childName)
    {
        if (root.ValueKind != JsonValueKind.Object) return "";
        if (!root.TryGetProperty(parentName, out var parent) || parent.ValueKind != JsonValueKind.Object) return "";
        return ReadString(parent, childName);
    }
}

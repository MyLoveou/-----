namespace ThemePack.Core;

/// <summary>结构化错误对象，随响应、事件与事务记录返回，携带错误码、发生阶段与可重试建议。</summary>
public sealed class ErrorObject
{
    /// <summary>错误码，默认 E_INTERNAL。</summary>
    public string Code { get; set; } = ErrorCodes.Internal;

    /// <summary>面向开发者的错误说明（用户文案由控制面或 UI 本地化）。</summary>
    public string Message { get; set; } = "";

    /// <summary>发生错误的阶段（如 apply、prepare、runtime、first-frame）。</summary>
    public string? Stage { get; set; }

    /// <summary>受影响的表面标识；与表面无关时为空。</summary>
    public string? Surface { get; set; }

    /// <summary>是否为可重试错误；仅作建议，不代表可以无限重试。</summary>
    public bool Retryable { get; set; }

    /// <summary>附加上下文信息，不得包含凭据或绝对用户路径。</summary>
    public Dictionary<string, object?>? Details { get; set; }

    /// <summary>用于日志关联的追踪标识；可空。</summary>
    public string? TraceId { get; set; }

    /// <summary>创建并填充结构化错误对象的工厂方法。</summary>
    /// <param name="code">错误码。</param>
    /// <param name="message">面向开发者的错误说明。</param>
    /// <param name="stage">发生错误的阶段；可空。</param>
    /// <param name="surface">受影响的表面标识；可空。</param>
    /// <param name="retryable">是否为可重试错误，默认 false。</param>
    /// <param name="details">附加上下文信息；可空。</param>
    /// <returns>填充了指定字段的新错误对象。</returns>
    public static ErrorObject Of(string code, string message, string? stage = null, string? surface = null,
        bool retryable = false, Dictionary<string, object?>? details = null)
        => new() { Code = code, Message = message, Stage = stage, Surface = surface, Retryable = retryable, Details = details };
}

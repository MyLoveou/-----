namespace ThemePack.Core;

/// <summary>携带结构化错误对象的业务异常，供控制面与 worker 统一抛出并序列化错误。</summary>
public sealed class ThemePackException : Exception
{
    /// <summary>与该异常关联的结构化错误对象。</summary>
    public ErrorObject Error { get; }

    /// <summary>使用已有的结构化错误对象创建异常，异常消息取自该错误对象的 Message。</summary>
    /// <param name="error">要携带的结构化错误对象。</param>
    public ThemePackException(ErrorObject error) : base(error.Message) => Error = error;

    /// <summary>按错误码与错误字段创建异常，并据此构造结构化错误对象。</summary>
    /// <param name="code">错误码。</param>
    /// <param name="message">面向开发者的错误说明，同时作为异常消息。</param>
    /// <param name="stage">发生错误的阶段；可空。</param>
    /// <param name="surface">受影响的表面标识；可空。</param>
    /// <param name="retryable">是否为可重试错误，默认 false。</param>
    /// <param name="details">附加上下文信息；可空。</param>
    /// <param name="inner">导致该异常的内部异常；可空。</param>
    public ThemePackException(string code, string message, string? stage = null, string? surface = null,
        bool retryable = false, Dictionary<string, object?>? details = null, Exception? inner = null)
        : base(message, inner) => Error = ErrorObject.Of(code, message, stage, surface, retryable, details);
}

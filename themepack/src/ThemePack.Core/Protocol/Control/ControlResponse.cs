using System.Text.Json;

namespace ThemePack.Core;

/// <summary>控制通道响应消息，返回对应请求的结果或结构化错误。</summary>
public sealed class ControlResponse
{
    /// <summary>所响应请求的标识。</summary>
    public string ReplyTo { get; set; } = "";

    /// <summary>请求是否成功。</summary>
    public bool Ok { get; set; }

    /// <summary>成功时的结果 JSON；失败时为空。</summary>
    public JsonElement? Result { get; set; }

    /// <summary>失败时的结构化错误对象；成功时为空。</summary>
    public ErrorObject? Error { get; set; }
}

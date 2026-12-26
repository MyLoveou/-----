using System.Text.Json;

namespace ThemePack.Core;

/// <summary>控制通道请求消息，封装控制方法名与 JSON 参数。</summary>
public sealed class ControlRequest
{
    /// <summary>请求唯一标识，用于匹配对应的响应。</summary>
    public string Id { get; set; } = Ids.NewMessageId();

    /// <summary>控制方法名（如 status.get、apply.start）。</summary>
    public string Method { get; set; } = "";

    /// <summary>方法参数 JSON；无参数时为空。</summary>
    public JsonElement? Params { get; set; }
}

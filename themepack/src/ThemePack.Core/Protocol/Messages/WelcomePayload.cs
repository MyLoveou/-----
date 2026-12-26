namespace ThemePack.Core;

/// <summary>Supervisor 对 hello 的成功响应（welcome），告知会话、协议版本与会话级限制参数。</summary>
public sealed class WelcomePayload
{
    /// <summary>Supervisor 分配的会话编号。</summary>
    public string SessionId { get; set; } = "1";

    /// <summary>接受本次握手的 worker 标识。</summary>
    public string WorkerId { get; set; } = "";

    /// <summary>协商后使用的协议版本。</summary>
    public string ProtocolVersion { get; set; } = "1.0";

    /// <summary>Supervisor 的版本号。</summary>
    public string SupervisorVersion { get; set; } = "0.1.0-s0";

    /// <summary>worker 心跳间隔（毫秒）。</summary>
    public int HeartbeatIntervalMs { get; set; } = 1000;

    /// <summary>请求的默认超时时间（毫秒）。</summary>
    public int RequestTimeoutMs { get; set; } = 5000;

    /// <summary>单帧最大字节数。</summary>
    public int MaxFrameBytes { get; set; } = 1_048_576;

    /// <summary>其他会话级限制参数（如 maxConfigBytes）；默认限制配置不超过 2 MiB。</summary>
    public Dictionary<string, object?> Limits { get; set; } = new() { ["maxConfigBytes"] = 2_097_152 };
}

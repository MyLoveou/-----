namespace ThemePack.FakeWorker;

/// <summary>fake worker 运行时限制与超时常量；集中定义，便于对照协议契约与测试。</summary>
internal static class FakeWorkerLimits
{
    /// <summary>启动时连接 Supervisor 命名管道的超时秒数。</summary>
    public const int ConnectTimeoutSeconds = 5;

    /// <summary>单条入站 JSONL 行的最大字符数（4 MiB），超过按坏行处理。</summary>
    public const int MaxIncomingLineChars = 4 * 1024 * 1024;

    /// <summary>prepare/commit 等挂起故障保持不回复的秒数（之后释放状态队列）。</summary>
    public const int HangSeconds = 60;

    /// <summary>等待 Supervisor welcome 消息的超时秒数。</summary>
    public const int WelcomeTimeoutSeconds = 10;

    /// <summary>重复 messageId 终态回复缓存的最大条数。</summary>
    public const int ReplyCacheCapacity = 128;
}

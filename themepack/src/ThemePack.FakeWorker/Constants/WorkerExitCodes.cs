namespace ThemePack.FakeWorker;

/// <summary>S0 fake worker 使用的退出码约定。</summary>
internal static class WorkerExitCodes
{
    /// <summary>收到 stop 并回 ack 后正常退出。</summary>
    public const int Ok = 0;

    /// <summary>未收到 stop 时管道 EOF 或读写 IO 终止。</summary>
    public const int PipeClosed = 1;

    /// <summary>启动失败：缺 env、非法 role/surface、连接或握手失败、启动故障等。</summary>
    public const int StartupFailure = 2;

    /// <summary>握手后从 Supervisor 读到空行、坏 JSON 或超大行。</summary>
    public const int BadLine = 4;

    /// <summary>crash-before-commit 故障：未写外部状态、未回复即进程退出。</summary>
    public const int CrashBeforeCommit = 13;
}

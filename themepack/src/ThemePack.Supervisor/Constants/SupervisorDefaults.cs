namespace ThemePack.Supervisor;

/// <summary>Supervisor 运行选项与独立宿主的默认超时常量；修改默认行为只改这里。</summary>
internal static class SupervisorDefaults
{
    /// <summary>SupervisorOptions 默认握手超时（5 秒）。</summary>
    public static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(5);
    /// <summary>SupervisorOptions 默认 prepare 超时（5 秒）。</summary>
    public static readonly TimeSpan PrepareTimeout = TimeSpan.FromSeconds(5);
    /// <summary>SupervisorOptions 默认 commit 超时（3 秒）。</summary>
    public static readonly TimeSpan CommitTimeout = TimeSpan.FromSeconds(3);
    /// <summary>SupervisorOptions 默认首帧超时（2 秒）。</summary>
    public static readonly TimeSpan FirstFrameTimeout = TimeSpan.FromSeconds(2);
    /// <summary>SupervisorOptions 默认 health 超时（2 秒）。</summary>
    public static readonly TimeSpan HealthTimeout = TimeSpan.FromSeconds(2);
    /// <summary>SupervisorOptions 默认单请求响应超时（5 秒）。</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);
    /// <summary>SupervisorOptions 默认 stop 超时（2 秒）。</summary>
    public static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

    /// <summary>独立 Supervisor host 默认握手超时（4 秒）。</summary>
    public static readonly TimeSpan HostHandshakeTimeout = TimeSpan.FromSeconds(4);
    /// <summary>独立 Supervisor host 默认 prepare 超时（2 秒）。</summary>
    public static readonly TimeSpan HostPrepareTimeout = TimeSpan.FromSeconds(2);
    /// <summary>独立 Supervisor host 默认 commit 超时（1.5 秒）。</summary>
    public static readonly TimeSpan HostCommitTimeout = TimeSpan.FromMilliseconds(1500);
    /// <summary>独立 Supervisor host 默认首帧超时（1 秒）。</summary>
    public static readonly TimeSpan HostFirstFrameTimeout = TimeSpan.FromSeconds(1);
    /// <summary>独立 Supervisor host 默认 stop 超时（800 毫秒）。</summary>
    public static readonly TimeSpan HostStopTimeout = TimeSpan.FromMilliseconds(800);
}

namespace ThemePack.Supervisor;

/// <summary>原生 Job Object 能力探测：S0 阶段仅报告当前平台是否支持 Win32 作业对象。</summary>
public static class NativeJob
{
    // S0 说明：Worker 进程清理目前使用 Process.Kill(entireProcessTree:true)。
    // 真正的 Job Object（KILL_ON_JOB_CLOSE / AssignProcessToJobObject）属于 M0-S0 加固 / M1 工作，见 README。

    /// <summary>当前平台是否支持 Win32 Job Object（仅 Windows 返回 true）。</summary>
    public static bool Available => OperatingSystem.IsWindows();
}

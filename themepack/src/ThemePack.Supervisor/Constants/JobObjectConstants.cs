namespace ThemePack.Supervisor;

/// <summary>Job Object 相关的 Win32 原生常量；集中定义，避免魔法数字散落在 P/Invoke 调用处。</summary>
internal static class JobObjectConstants
{
    /// <summary>Job 最后一个句柄关闭时终止其中所有进程（JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE）。</summary>
    public const uint KillOnJobClose = 0x2000;

    /// <summary>SetInformationJobObject 的 JobObjectExtendedLimitInformation 信息类编号。</summary>
    public const int ExtendedLimitInformationClass = 9;
}

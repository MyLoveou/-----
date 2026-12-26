using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ThemePack.Supervisor;

/// <summary>
/// 最小化 Windows Job Object 封装（KILL_ON_JOB_CLOSE）。S0 加固：每个伪 Worker 绑定独立作业对象；
/// Supervisor（或进程内测试宿主）退出时操作系统关闭作业句柄并终止整棵 Worker 进程树。
/// 有意保持精简，作业记账/PSS 属于 S4 工作。
/// </summary>
public sealed class JobObject : IDisposable
{
    /// <summary>作业对象内核句柄；已释放时为 <see cref="IntPtr.Zero"/>。</summary>
    private IntPtr _handle;

    /// <summary>是否已释放：true 表示句柄已关闭，后续操作直接失败或忽略。</summary>
    private bool _disposed;

    /// <summary>作业对象限制标志：作业句柄关闭时终止所有关联进程。</summary>
    private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

    /// <summary>SetInformationJobObject 使用的扩展限制信息类别编号。</summary>
    private const int JobObjectExtendedLimitInfoClass = 9;

    /// <summary>用已创建的作业句柄构造封装对象。</summary>
    /// <param name="handle">作业对象内核句柄。</param>
    private JobObject(IntPtr handle) => _handle = handle;

    /// <summary>创建匿名作业对象并设置 KILL_ON_JOB_CLOSE 限制；失败时关闭句柄并抛出 Win32Exception。</summary>
    /// <returns>已配置好的作业对象封装。</returns>
    public static JobObject Create()
    {
        var h = CreateJobObject(IntPtr.Zero, null);
        if (h == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            ConfigureKillOnClose(h);
        }
        catch
        {
            CloseHandle(h);
            throw;
        }
        return new JobObject(h);
    }

    /// <summary>把作业对象限制信息写入内核，启用「句柄关闭即终止关联进程」。</summary>
    /// <param name="job">作业对象句柄。</param>
    private static void ConfigureKillOnClose(IntPtr job)
    {
        var size = Marshal.SizeOf<JobObjectExtendedLimitInformation>();
        var ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(new JobObjectExtendedLimitInformation(), ptr, false);
            var info = Marshal.PtrToStructure<JobObjectExtendedLimitInformation>(ptr);
            info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
            Marshal.StructureToPtr(info, ptr, false);
            if (!SetInformationJobObject(job, JobObjectExtendedLimitInfoClass, ptr, (uint)size))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    /// <summary>尝试把进程加入作业对象；失败时通过 <paramref name="win32Error"/> 返回 Win32 错误码。</summary>
    /// <param name="process">要加入作业的进程。</param>
    /// <param name="win32Error">失败时的 Win32 错误码；成功或对象已释放时为 0 或 6。</param>
    /// <returns>加入成功时返回 true，否则返回 false。</returns>
    public bool TryAssign(Process process, out int win32Error)
    {
        win32Error = 0;
        if (_disposed || _handle == IntPtr.Zero) { win32Error = 6; return false; }
        if (AssignProcessToJobObject(_handle, process.Handle)) return true;
        win32Error = Marshal.GetLastWin32Error();
        return false;
    }

    /// <summary>把进程加入作业对象；失败时抛出携带 Win32 错误码的 Win32Exception。</summary>
    /// <param name="process">要加入作业的进程。</param>
    public void Assign(Process process)
    {
        if (!TryAssign(process, out var err)) throw new Win32Exception(err);
    }

    /// <summary>终止作业对象中的全部关联进程。</summary>
    /// <param name="exitCode">写入被终止进程的退出码，默认 1。</param>
    /// <returns>调用成功时返回 true；对象已释放或终止失败时返回 false。</returns>
    public bool Kill(uint exitCode = 1)
    {
        if (_disposed || _handle == IntPtr.Zero) return false;
        return TerminateJobObject(_handle, exitCode);
    }

    /// <summary>关闭作业对象句柄；关闭后操作系统终止仍在该作业中的进程。</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var h = _handle;
        _handle = IntPtr.Zero;
        if (h != IntPtr.Zero) CloseHandle(h);
    }

    /// <summary>Win32 JOBOBJECT_BASIC_LIMIT_INFORMATION 结构：作业的基础限制与记账字段。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicLimitInformation
    {
        /// <summary>每个进程的用户态执行时间上限（100 纳秒单位）。</summary>
        public long PerProcessUserTimeLimit;

        /// <summary>整个作业的用户态执行时间上限（100 纳秒单位）。</summary>
        public long PerJobUserTimeLimit;

        /// <summary>作业限制标志位，例如 KILL_ON_JOB_CLOSE。</summary>
        public uint LimitFlags;

        /// <summary>进程最小工作集大小（字节）。</summary>
        public UIntPtr MinimumWorkingSetSize;

        /// <summary>进程最大工作集大小（字节）。</summary>
        public UIntPtr MaximumWorkingSetSize;

        /// <summary>作业内允许同时活跃的进程数上限。</summary>
        public uint ActiveProcessLimit;

        /// <summary>作业内进程允许绑定的 CPU 亲和性掩码。</summary>
        public UIntPtr Affinity;

        /// <summary>作业内进程的优先级类别。</summary>
        public uint PriorityClass;

        /// <summary>作业内进程的调度类别。</summary>
        public uint SchedulingClass;
    }

    /// <summary>Win32 IO_COUNTERS 结构：作业的读写及其他 IO 计数。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        /// <summary>读操作次数。</summary>
        public ulong ReadOperationCount;

        /// <summary>写操作次数。</summary>
        public ulong WriteOperationCount;

        /// <summary>其他 IO 操作次数。</summary>
        public ulong OtherOperationCount;

        /// <summary>读取传输的字节数。</summary>
        public ulong ReadTransferCount;

        /// <summary>写入传输的字节数。</summary>
        public ulong WriteTransferCount;

        /// <summary>其他 IO 传输的字节数。</summary>
        public ulong OtherTransferCount;
    }

    /// <summary>Win32 JOBOBJECT_EXTENDED_LIMIT_INFORMATION 结构：基础限制、IO 计数与内存限制的组合。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectExtendedLimitInformation
    {
        /// <summary>作业的基础限制信息。</summary>
        public JobObjectBasicLimitInformation BasicLimitInformation;

        /// <summary>作业的 IO 计数信息。</summary>
        public IoCounters IoInfo;

        /// <summary>每个进程允许提交的虚拟内存上限（字节）。</summary>
        public UIntPtr ProcessMemoryLimit;

        /// <summary>整个作业允许提交的虚拟内存上限（字节）。</summary>
        public UIntPtr JobMemoryLimit;

        /// <summary>作业内单进程曾达到的峰值内存（字节）。</summary>
        public UIntPtr PeakProcessMemoryUsed;

        /// <summary>整个作业曾达到的峰值内存（字节）。</summary>
        public UIntPtr PeakJobMemoryUsed;
    }

    /// <summary>调用 Win32 CreateJobObject 创建匿名作业对象并返回句柄。</summary>
    /// <param name="lpJobAttributes">安全属性指针；传 <see cref="IntPtr.Zero"/> 使用默认值。</param>
    /// <param name="lpName">作业名称；传 null 表示匿名作业。</param>
    /// <returns>新作业对象句柄；失败时返回 <see cref="IntPtr.Zero"/>。</returns>
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string? lpName);

    /// <summary>调用 Win32 SetInformationJobObject 设置作业对象信息。</summary>
    /// <param name="hJob">作业对象句柄。</param>
    /// <param name="infoClass">信息类别编号。</param>
    /// <param name="lpJobObjectInfo">指向信息结构的指针。</param>
    /// <param name="cbJobObjectInfoLength">信息结构字节长度。</param>
    /// <returns>设置成功时返回 true。</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr hJob, int infoClass, IntPtr lpJobObjectInfo, uint cbJobObjectInfoLength);

    /// <summary>调用 Win32 AssignProcessToJobObject 把进程加入作业对象。</summary>
    /// <param name="hJob">作业对象句柄。</param>
    /// <param name="hProcess">目标进程句柄。</param>
    /// <returns>加入成功时返回 true。</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

    /// <summary>调用 Win32 TerminateJobObject 终止作业对象中的所有进程。</summary>
    /// <param name="hJob">作业对象句柄。</param>
    /// <param name="uExitCode">写入被终止进程的退出码。</param>
    /// <returns>调用成功时返回 true。</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateJobObject(IntPtr hJob, uint uExitCode);

    /// <summary>调用 Win32 CloseHandle 关闭内核对象句柄。</summary>
    /// <param name="hObject">要关闭的句柄。</param>
    /// <returns>关闭成功时返回 true。</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);
}

using System.Diagnostics;

namespace ThemePack.Supervisor;

/// <summary>进程树工具：按进程号终止整棵进程树并等待其退出。</summary>
public static class ProcessTree
{
    /// <summary>终止指定进程及其全部子进程，最多等待 3 秒；进程已退出时静默忽略。</summary>
    /// <param name="pid">要终止的进程号。</param>
    public static void KillTree(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            p.Kill(entireProcessTree: true);
            p.WaitForExit(3000);
        }
        catch
        {
            // 进程已经退出。
        }
    }
}

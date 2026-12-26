using System.Diagnostics;

namespace ThemePack.S0.Tests;

/// <summary>测试中启动、终止、等待子进程的公共工具，统一清理语义并避免在断言里重复 try/catch。</summary>
public static class TestProcesses
{
    /// <summary>等待进程退出并返回是否在超时内退出；超时返回当前退出状态，不抛异常。</summary>
    public static async Task<bool> TryWaitForExitAsync(Process process, int timeoutMs)
    {
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromMilliseconds(timeoutMs));
            return true;
        }
        catch (TimeoutException)
        {
            return process.HasExited;
        }
    }

    /// <summary>等待进程退出；超时向上抛出 TimeoutException，用于依赖硬超时的恢复场景。</summary>
    public static async Task WaitForExitAsync(Process process, int timeoutMs)
        => await process.WaitForExitAsync().WaitAsync(TimeSpan.FromMilliseconds(timeoutMs));

    /// <summary>按 PID 打开进程并强杀；进程已不存在时抛出异常，保持测试对意外死亡的敏感度。</summary>
    public static void KillById(int pid)
    {
        using var process = Process.GetProcessById(pid);
        process.Kill();
    }

    /// <summary>进程仍在运行时强杀整棵进程树；任何异常都被忽略，供 finally 清理使用。</summary>
    public static void KillTree(Process? process)
    {
        try
        {
            if (process != null && !process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch { }
    }

    /// <summary>尽力释放进程句柄，忽略已释放等异常。</summary>
    public static void DisposeQuietly(Process? process)
    {
        try { process?.Dispose(); } catch { }
    }

    /// <summary>判断指定 PID 的进程是否仍存活；进程不存在或无法访问时返回 false。</summary>
    public static bool IsAlive(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch
        {
            return false;
        }
    }
}

using System.Diagnostics;

namespace ThemePack.S0.Tests;

/// <summary>已启动的独立 Supervisor 宿主进程及其控制通道信息；释放时尽力强杀未退出进程。</summary>
public sealed class SupervisorHostInfo : IDisposable
{
    /// <summary>已启动的宿主进程。</summary>
    public Process Process { get; }

    /// <summary>宿主就绪行中声明的控制管道名。</summary>
    public string ControlPipe { get; }

    /// <summary>从数据根 state/control.token 读取的控制令牌。</summary>
    public string ControlToken { get; }

    /// <summary>宿主就绪行中声明的数据根路径。</summary>
    public string DataRoot { get; }

    /// <summary>持续读取标准错误输出的任务，用于失败诊断。</summary>
    public Task<string> StandardError { get; }

    /// <summary>保存宿主进程、控制管道、令牌、数据根与标准错误读取任务。</summary>
    public SupervisorHostInfo(Process process, string controlPipe, string controlToken, string dataRoot, Task<string> standardError)
    {
        Process = process;
        ControlPipe = controlPipe;
        ControlToken = controlToken;
        DataRoot = dataRoot;
        StandardError = standardError;
    }

    /// <summary>尽力读取标准错误输出（最多等待 2 秒）；超时或读取失败返回空字符串。</summary>
    public async Task<string> ReadStandardErrorAsync()
    {
        try
        {
            return await StandardError.WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch
        {
            return "";
        }
    }

    /// <summary>强杀仍在运行的宿主进程树并释放进程句柄；清理异常被忽略。</summary>
    public void Dispose()
    {
        TestProcesses.KillTree(Process);
        TestProcesses.DisposeQuietly(Process);
    }
}

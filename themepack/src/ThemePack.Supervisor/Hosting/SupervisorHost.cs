using ThemePack.Core;

namespace ThemePack.Supervisor.Hosting;

/// <summary>独立 Supervisor 宿主流程：启动运行时、输出就绪信息、等待退出请求并停止运行时。</summary>
internal static class SupervisorHost
{
    /// <summary>运行独立宿主直到收到退出请求或 Ctrl+C，随后优雅停止运行时。</summary>
    /// <param name="options">Supervisor 运行选项。</param>
    /// <returns>进程退出码，正常退出固定为 0。</returns>
    internal static async Task<int> RunAsync(SupervisorOptions options)
    {
        await using var runtime = new SupervisorRuntime(options);
        await runtime.StartAsync();
        WriteReady(runtime);
        await WaitForShutdownAsync(runtime);
        await runtime.StopAsync();
        return 0;
    }

    /// <summary>向标准输出打印一行 JSON 就绪信息并立即刷新，包含 pid、数据根目录与控制管道/token 文件路径。</summary>
    /// <param name="runtime">已启动的 Supervisor 运行时。</param>
    private static void WriteReady(SupervisorRuntime runtime)
    {
        Console.WriteLine(TpJson.Serialize(new
        {
            ready = true,
            pid = Environment.ProcessId,
            dataRoot = runtime.DataRoot,
            controlPipe = runtime.ControlPipeName,
            controlPipeFile = Path.Combine(runtime.DataRoot, "state", "control.pipe"),
            controlTokenFile = Path.Combine(runtime.DataRoot, "state", "control.token"),
            note = "S0 prototype host; token is only in the control-token file (current-user ACL intended), never logged",
        }));
        Console.Out.Flush();
    }

    /// <summary>注册 Ctrl+C 处理并等待运行时退出请求或取消信号中的任意一个。</summary>
    /// <param name="runtime">已启动的 Supervisor 运行时。</param>
    private static async Task WaitForShutdownAsync(SupervisorRuntime runtime)
    {
        var cancel = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.TrySetResult(); };
        await Task.WhenAny(runtime.ExitRequested, cancel.Task);
    }
}

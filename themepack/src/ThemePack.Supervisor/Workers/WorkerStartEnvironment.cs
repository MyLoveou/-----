using System.Diagnostics;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>伪 Worker 启动环境构造器：集中解析可执行文件路径、私有 dotnet 根目录与 Worker 协议约定的环境变量。</summary>
internal static class WorkerStartEnvironment
{
    /// <summary>根据运行选项与启动计划构造伪 Worker 的进程启动信息。</summary>
    /// <param name="options">Supervisor 运行选项，提供 FakeWorkerPath、会话与数据根目录。</param>
    /// <param name="plan">Worker 启动计划，提供表面、提供者、日志路径与故障注入名。</param>
    /// <param name="pipeName">本次握手的命名管道名称。</param>
    /// <param name="workerId">本次启动的 Worker 标识。</param>
    /// <param name="bootId">本次启动的 Boot 标识。</param>
    /// <returns>已完成环境变量装配的进程启动信息。</returns>
    internal static ProcessStartInfo Build(SupervisorOptions options, WorkerPlan plan, string pipeName, string workerId, string bootId)
    {
        var workerExe = options.FakeWorkerPath ?? PathLocator.FindFakeWorker();
        var psi = CreateStartInfo(workerExe);
        ApplyDotnetRoot(psi);
        ApplyWorkerEnvironment(psi, options, plan, pipeName, workerId, bootId);
        return psi;
    }

    /// <summary>创建不经过 Shell、无窗口的基础启动信息。</summary>
    /// <param name="workerExe">伪 Worker 可执行文件路径。</param>
    /// <returns>已设置工作目录与窗口选项的启动信息。</returns>
    private static ProcessStartInfo CreateStartInfo(string workerExe)
    {
        return new ProcessStartInfo
        {
            FileName = workerExe,
            WorkingDirectory = Path.GetDirectoryName(workerExe)!,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
    }

    /// <summary>为子进程设置 DOTNET_ROOT：优先继承当前环境变量，否则向上查找私有 dotnet 目录。</summary>
    /// <param name="psi">待补充环境变量的启动信息。</param>
    private static void ApplyDotnetRoot(ProcessStartInfo psi)
    {
        var dotnetRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT");
        if (string.IsNullOrEmpty(dotnetRoot)) dotnetRoot = PathLocator.FindDotnetRoot();
        if (!string.IsNullOrEmpty(dotnetRoot)) psi.Environment["DOTNET_ROOT"] = dotnetRoot;
    }

    /// <summary>写入 Worker 协议约定的全部环境变量，包括管道名、身份、表面、会话、外部状态目录与日志路径。</summary>
    /// <param name="psi">待补充环境变量的启动信息。</param>
    /// <param name="options">Supervisor 运行选项。</param>
    /// <param name="plan">Worker 启动计划。</param>
    /// <param name="pipeName">命名管道名称。</param>
    /// <param name="workerId">Worker 标识。</param>
    /// <param name="bootId">Boot 标识。</param>
    private static void ApplyWorkerEnvironment(ProcessStartInfo psi, SupervisorOptions options, WorkerPlan plan,
        string pipeName, string workerId, string bootId)
    {
        psi.Environment[FakeWorkerEnv.Pipe] = pipeName;
        psi.Environment[FakeWorkerEnv.WorkerId] = workerId;
        psi.Environment[FakeWorkerEnv.BootId] = bootId;
        psi.Environment[FakeWorkerEnv.Surface] = plan.Surface;
        psi.Environment[FakeWorkerEnv.ProviderId] = plan.ProviderId;
        psi.Environment[FakeWorkerEnv.ProviderVersion] = plan.ProviderVersion;
        psi.Environment[FakeWorkerEnv.Role] = "live";
        psi.Environment[FakeWorkerEnv.SessionId] = options.SessionId;
        psi.Environment[FakeWorkerEnv.ExternalDir] = Path.Combine(options.DataRoot, "external");
        psi.Environment[FakeWorkerEnv.LogPath] = plan.LogPath;
        if (!string.IsNullOrEmpty(plan.Fault)) psi.Environment[FakeWorkerEnv.Fault] = plan.Fault;
    }
}

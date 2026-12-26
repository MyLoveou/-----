using System.Diagnostics;
using System.Text.Json;
using ThemePack.Core;
using ThemePack.Supervisor;

namespace ThemePack.S0.Tests;

/// <summary>启动独立 Supervisor 宿主的公共工具：构建启动参数、等待就绪行并读取控制管道与令牌。</summary>
public static class SupervisorHost
{
    /// <summary>在指定数据根启动独立宿主（可选故障映射），等待就绪行后返回进程与控制通道信息。</summary>
    public static async Task<SupervisorHostInfo> StartAsync(string root, string? faults = null, int readyTimeoutMs = 15000)
    {
        var process = Process.Start(CreateStartInfo(root, faults)) ?? throw new InvalidOperationException("failed to start supervisor host");
        var standardError = process.StandardError.ReadToEndAsync();
        try
        {
            var line = await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromMilliseconds(readyTimeoutMs));
            if (line == null)
            {
                TestProcesses.KillTree(process);
                throw new InvalidOperationException("supervisor host produced no ready line: " + await ReadStandardErrorAsync(standardError));
            }
            return CreateInfo(process, root, line, standardError);
        }
        catch
        {
            TestProcesses.KillTree(process);
            TestProcesses.DisposeQuietly(process);
            throw;
        }
    }

    /// <summary>构造宿主进程启动信息：传入数据根与可选故障参数，并继承或自动定位 DOTNET_ROOT。</summary>
    private static ProcessStartInfo CreateStartInfo(string root, string? faults)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = SupervisorLocator.FindExecutable(),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("--data-root");
        startInfo.ArgumentList.Add(root);
        if (faults != null)
        {
            startInfo.ArgumentList.Add("--faults");
            startInfo.ArgumentList.Add(faults);
        }
        var dotnetRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? PathLocator.FindDotnetRoot();
        if (!string.IsNullOrEmpty(dotnetRoot)) startInfo.Environment["DOTNET_ROOT"] = dotnetRoot;
        return startInfo;
    }

    /// <summary>解析宿主就绪行中的 controlPipe/dataRoot，并读取数据根下的控制令牌。</summary>
    private static SupervisorHostInfo CreateInfo(Process process, string root, string readyLine, Task<string> standardError)
    {
        using var ready = JsonDocument.Parse(readyLine);
        var pipe = ready.RootElement.GetProperty("controlPipe").GetString()!;
        var dataRoot = ready.RootElement.GetProperty("dataRoot").GetString()!;
        var token = File.ReadAllText(Path.Combine(root, "state", "control.token")).Trim();
        return new SupervisorHostInfo(process, pipe, token, dataRoot, standardError);
    }

    /// <summary>在有限时间内读取已结束宿主的标准错误输出，用于错误消息；读取失败返回空字符串。</summary>
    private static async Task<string> ReadStandardErrorAsync(Task<string> standardError)
    {
        try
        {
            return await standardError.WaitAsync(TimeSpan.FromSeconds(3));
        }
        catch
        {
            return "";
        }
    }
}

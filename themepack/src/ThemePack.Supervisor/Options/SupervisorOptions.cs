using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>Supervisor 运行选项：数据根目录、伪 Worker 路径、会话标识以及各阶段超时与故障注入配置。</summary>
public sealed class SupervisorOptions
{
    /// <summary>数据根目录；默认在系统临时目录下创建一个一次性的 S0 数据目录。</summary>
    public string DataRoot { get; set; } = Path.Combine(Path.GetTempPath(), "themepack-s0-" + Ids.NewNonce()[..8]);

    /// <summary>伪 Worker 可执行文件路径；为 null 时由 <c>PathLocator.FindFakeWorker()</c> 自动定位。</summary>
    public string? FakeWorkerPath { get; set; }

    /// <summary>会话标识，随 welcome 负载与 Worker 环境变量下发给伪 Worker。</summary>
    public string SessionId { get; set; } = "1";

    /// <summary>Supervisor 版本号，写入 welcome 负载。</summary>
    public string SupervisorVersion { get; set; } = "0.1.0-s0";

    /// <summary>Worker 管道连接与 hello 握手共用的超时时间。</summary>
    public TimeSpan HandshakeTimeout { get; set; } = SupervisorDefaults.HandshakeTimeout;

    /// <summary>发送 prepare 请求并等待响应的超时时间。</summary>
    public TimeSpan PrepareTimeout { get; set; } = SupervisorDefaults.PrepareTimeout;

    /// <summary>发送 commit 或 rollback 请求并等待响应的超时时间。</summary>
    public TimeSpan CommitTimeout { get; set; } = SupervisorDefaults.CommitTimeout;

    /// <summary>等待 Worker 上报 firstFrame 事件的超时时间。</summary>
    public TimeSpan FirstFrameTimeout { get; set; } = SupervisorDefaults.FirstFrameTimeout;

    /// <summary>发送 health 请求并等待响应的超时时间。</summary>
    public TimeSpan HealthTimeout { get; set; } = SupervisorDefaults.HealthTimeout;

    /// <summary>describe、pause、resume 等常规请求的默认超时时间。</summary>
    public TimeSpan RequestTimeout { get; set; } = SupervisorDefaults.RequestTimeout;

    /// <summary>向 Worker 请求停止并等待其退出的超时时间；超时后强制结束进程树。</summary>
    public TimeSpan StopTimeout { get; set; } = SupervisorDefaults.StopTimeout;

    /// <summary>写者 Gate 的等待超时；S0 约定为 null，表示遇到并发写者立即以 E_APPLY_BUSY 拒绝。</summary>
    public TimeSpan? GateWaitTimeout { get; set; } = null;

    /// <summary>是否在 <c>SupervisorRuntime</c> 启动时同时启动命名管道控制服务。</summary>
    public bool StartControlServer { get; set; } = true;

    /// <summary>控制管道名称；为 null 时由运行时生成新的管道名。</summary>
    public string? ControlPipeName { get; set; }

    /// <summary>S0 专用故障注入表：键为「surface@generation」或「surface@别名」，值为 <c>FakeFaults.*</c> 常量。</summary>
    public Dictionary<string, string> Faults { get; set; } = new();

    /// <summary>按目标表面与配置代际解析要注入的故障名，依次匹配精确代际、主题别名与通配符。</summary>
    /// <param name="surface">目标外观表面，例如 wallpaper 或 widgets。</param>
    /// <param name="generation">本次应用的配置代际。</param>
    /// <returns>命中的故障名；未命中时返回 null。</returns>
    public string? FaultFor(string surface, string generation)
    {
        if (Faults.TryGetValue($"{surface}@{generation}", out var f)) return f;
        var theme = S0Themes.FindByGeneration(generation);
        if (theme != null && Faults.TryGetValue($"{surface}@{theme.Alias}", out f)) return f;
        if (Faults.TryGetValue($"{surface}@*", out f)) return f;
        return null;
    }
}

namespace ThemePack.Core;

/// <summary>S0 fake worker 的环境变量约定；这些均为测试专用的注入点，真实 provider 不使用。</summary>
public static class FakeWorkerEnv
{
    /// <summary>worker 命名管道名环境变量。</summary>
    public const string Pipe = "THEMEPACK_WORKER_PIPE";

    /// <summary>worker 标识注入环境变量。</summary>
    public const string WorkerId = "THEMEPACK_WORKER_ID";

    /// <summary>本次 worker 启动标识注入环境变量。</summary>
    public const string BootId = "THEMEPACK_WORKER_BOOT_ID";

    /// <summary>worker 承载的表面标识注入环境变量。</summary>
    public const string Surface = "THEMEPACK_WORKER_SURFACE";

    /// <summary>provider 标识注入环境变量。</summary>
    public const string ProviderId = "THEMEPACK_WORKER_PROVIDER_ID";

    /// <summary>provider 版本注入环境变量。</summary>
    public const string ProviderVersion = "THEMEPACK_WORKER_PROVIDER_VERSION";

    /// <summary>worker 角色（live 或 preview）注入环境变量。</summary>
    public const string Role = "THEMEPACK_WORKER_ROLE";

    /// <summary>会话编号注入环境变量。</summary>
    public const string SessionId = "THEMEPACK_WORKER_SESSION";

    /// <summary>fake worker 的模拟外部状态目录环境变量。</summary>
    public const string ExternalDir = "THEMEPACK_FAKE_EXTERNAL_DIR";

    /// <summary>故障注入开关环境变量，取值见 FakeFaults 常量。</summary>
    public const string Fault = "THEMEPACK_FAKE_FAIL";

    /// <summary>fake worker 日志文件路径环境变量。</summary>
    public const string LogPath = "THEMEPACK_FAKE_LOG";
}

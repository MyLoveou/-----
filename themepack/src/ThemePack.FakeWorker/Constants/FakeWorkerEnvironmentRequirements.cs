using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>fake worker 环境变量校验所需常量：surface 安全模式与必填变量清单。</summary>
internal static class FakeWorkerEnvironmentRequirements
{
    /// <summary>安全 surface 标识正则模式：仅允许字母、数字、下划线和连字符，长度 1..64。</summary>
    public const string SafeSurfacePattern = "^[A-Za-z0-9_-]{1,64}$";

    /// <summary>必填环境变量清单（字段名, 环境变量名），用于一次性报告所有缺失项。</summary>
    public static readonly (string Key, string EnvVar)[] RequiredVariables =
    {
        ("pipe", FakeWorkerEnv.Pipe),
        ("workerId", FakeWorkerEnv.WorkerId),
        ("bootId", FakeWorkerEnv.BootId),
        ("surface", FakeWorkerEnv.Surface),
        ("providerId", FakeWorkerEnv.ProviderId),
        ("providerVersion", FakeWorkerEnv.ProviderVersion),
        ("role", FakeWorkerEnv.Role),
        ("session", FakeWorkerEnv.SessionId),
        ("externalDir", FakeWorkerEnv.ExternalDir),
    };
}

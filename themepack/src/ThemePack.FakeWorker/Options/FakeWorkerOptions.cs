using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>
/// S0 fake worker 的进程配置。全部通过环境变量注入（见 <see cref="FakeWorkerEnv"/>），
/// 没有命令行参数，也不会把 token/凭据读入或写出此类型。
/// </summary>
internal sealed class FakeWorkerOptions
{
    /// <summary>Supervisor 预建的命名管道名（不含 <c>\\.\pipe\</c> 前缀）；只用于连接，不写入日志或消息。</summary>
    public required string Pipe { get; init; }

    /// <summary>本 worker 的 workerId，写入 hello 与所有出站消息的 workerId/from。</summary>
    public required string WorkerId { get; init; }

    /// <summary>本次进程启动的 bootId，写入 hello.payload.bootId。</summary>
    public required string BootId { get; init; }

    /// <summary>已校验的 surface 标识，用于 capability <c>fake.&lt;surface&gt;</c> 与外部状态文件名。</summary>
    public required string Surface { get; init; }

    /// <summary>Provider 标识，写入 hello.payload.providerId 与 describe.providerId。</summary>
    public required string ProviderId { get; init; }

    /// <summary>Provider 版本，写入 hello.payload.providerVersion 与 describe.providerVersion。</summary>
    public required string ProviderVersion { get; init; }

    /// <summary>运行角色；S0 启动校验只接受 <c>live</c>。</summary>
    public required string Role { get; init; }

    /// <summary>会话标识，用于核对 welcome.sessionId（S0 固定为 <c>1</c>）。</summary>
    public required string SessionId { get; init; }

    /// <summary>外部状态目录的绝对路径；仅允许在其中写 <c>&lt;surface&gt;.json</c> 及同目录临时文件。</summary>
    public required string ExternalDir { get; init; }

    /// <summary>外部状态文件的绝对路径（<c>&lt;ExternalDir&gt;\&lt;surface&gt;.json</c>）。</summary>
    public required string ExternalFile { get; init; }

    /// <summary>注入的故障名（精确匹配 <see cref="FakeFaults"/> 常量）；未配置时为 null。</summary>
    public string? Fault { get; init; }

    /// <summary>JSONL 日志文件的绝对路径；未配置或路径非法时为 null（不写文件日志）。</summary>
    public string? LogPath { get; init; }

    /// <summary>绝不能出现在日志中的值（管道名 + 名称含敏感关键词的环境变量值）。</summary>
    public required string[] Secrets { get; init; }

    /// <summary>从进程环境变量加载并校验配置；失败时只返回安全的变量名/规则信息。</summary>
    /// <param name="options">加载成功时的配置；失败时为 null。</param>
    /// <param name="error">失败原因（仅含变量名、规则或类型名，不含值）。</param>
    /// <returns>配置完整且合法时为 true。</returns>
    public static bool TryLoad(out FakeWorkerOptions? options, out string error)
        => FakeWorkerOptionsLoader.TryLoad(out options, out error);
}

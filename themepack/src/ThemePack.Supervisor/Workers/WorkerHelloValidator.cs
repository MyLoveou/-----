using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>Worker hello 校验器：解析 hello 负载并核对 Worker 身份、启动标识、表面、进程号与协议版本。</summary>
internal static class WorkerHelloValidator
{
    /// <summary>尝试把 hello 信封负载解析为 <see cref="WorkerHello"/>；负载缺失或格式错误时返回 null。</summary>
    /// <param name="hello">Worker 发来的 hello 信封。</param>
    /// <returns>解析成功时返回 hello 负载，否则返回 null。</returns>
    internal static WorkerHello? Parse(WireEnvelope hello)
    {
        try
        {
            return TpJson.FromElement<WorkerHello>(hello.Payload);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>判断 hello 负载是否与本次启动的 Worker 身份及协议版本完全匹配。</summary>
    /// <param name="hello">已解析的 hello 负载；可为 null。</param>
    /// <param name="workerId">期望的 Worker 标识。</param>
    /// <param name="bootId">期望的 Boot 标识。</param>
    /// <param name="surface">期望的外观表面。</param>
    /// <param name="pid">期望的进程号。</param>
    /// <returns>全部匹配时返回 true，否则返回 false。</returns>
    internal static bool Matches(WorkerHello? hello, string workerId, string bootId, string surface, int pid)
    {
        return hello != null
            && hello.WorkerId == workerId
            && hello.BootId == bootId
            && hello.Surface == surface
            && hello.Pid == pid
            && hello.ProtocolVersions.Contains("1.0");
    }
}

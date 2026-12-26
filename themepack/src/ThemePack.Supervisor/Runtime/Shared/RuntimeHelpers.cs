using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>监督器运行时各业务动作共享的闸门、错误、安全模式与路径工具。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>构造带错误码、阶段、可选表面与可重试标记的主题包异常。</summary>
    /// <param name="code">错误码。</param>
    /// <param name="message">错误消息。</param>
    /// <param name="stage">错误发生阶段。</param>
    /// <param name="surface">相关表面（可选）。</param>
    /// <param name="retryable">是否可重试。</param>
    /// <param name="details">附加细节（可选）。</param>
    private static ThemePackException Fail(string code, string message, string stage = "apply", string? surface = null,
        bool retryable = false, Dictionary<string, object?>? details = null)
        => new(code, message, stage, surface, retryable, details);

    /// <summary>尝试立即进入写操作互斥闸门；已有写操作运行时抛出可重试的忙碌错误。</summary>
    private void EnterGate()
    {
        if (!_gate.Wait(0))
            throw Fail(ErrorCodes.ApplyBusy, "another write operation is already in progress", "apply", retryable: true);
    }

    /// <summary>释放写操作互斥闸门。</summary>
    private void ExitGate() => _gate.Release();

    /// <summary>在写操作互斥闸门内执行给定业务动作，并保证退出时释放闸门。</summary>
    /// <param name="action">需要独占执行的异步业务动作。</param>
    private async Task<object> RunInGateAsync(Func<Task<object>> action)
    {
        EnterGate();
        try { return await action(); }
        finally { ExitGate(); }
    }

    /// <summary>从 sha256 前缀的世代标识中取出十六进制摘要；无前缀时原样返回。</summary>
    /// <param name="generation">主题世代标识。</param>
    private static string GenerationHex(string generation)
        => generation.StartsWith("sha256:", StringComparison.Ordinal) ? generation["sha256:".Length..] : generation;

    /// <summary>根据主题世代标识计算其假包目录的绝对路径。</summary>
    /// <param name="generation">主题世代标识。</param>
    private string PackDirectory(string generation)
    {
        var hex = GenerationHex(generation);
        return Path.Combine(_store.PacksDir, "sha256", hex[..2], hex);
    }

    /// <summary>根据已解析配置摘要计算解析配置文件的绝对路径。</summary>
    /// <param name="digest">配置摘要（sha256: 前缀）。</param>
    private string ResolvedConfigPath(string digest)
    {
        var hex = digest["sha256:".Length..];
        return Path.Combine(_store.ResolvedDir, "sha256", hex[..2], hex + ".json");
    }

    /// <summary>把当前活动状态标记为安全模式并写回状态存储；没有活动状态时不做任何事。</summary>
    private void MarkActiveSafeMode()
    {
        if (_active == null) return;
        _active.SafeMode = true;
        _store.SaveActive(_active);
    }
}

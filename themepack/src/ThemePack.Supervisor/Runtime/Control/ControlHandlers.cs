using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>监督器运行时的控制协议请求分发。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>按控制请求的方法名分发到对应的业务动作，并返回可序列化的结果对象。</summary>
    /// <param name="req">已通过鉴权的控制请求。</param>
    private async Task<object?> HandleControlRequestAsync(ControlRequest req)
    {
        switch (req.Method)
        {
            case "status.get":
                return BuildStatus();
            case "debug.ping":
                return new { pong = true, at = Time.NowIso() };
            case "apply.start":
                return await ApplyAsync(ParseParams<ApplyParams>(req).ThemeId, CancellationToken.None);
            case "rollback.start":
                return await RollbackAsync(CancellationToken.None);
            case "theme.disable":
                return await DisableAsync(CancellationToken.None);
            case "theme.restore-baseline":
                return await RestoreBaselineAsync(ParseParams<RestoreBaselineParams>(req), CancellationToken.None);
            case "theme.uninstall":
                return await UninstallAsync(ParseParams<UninstallParams>(req), CancellationToken.None);
            case "profile.apply":
                return await ProfileApplyAsync(ParseParams<ProfileApplyParams>(req), CancellationToken.None);
            case "app.exit":
                _exitRequested.TrySetResult();
                return new { exiting = true };
            default:
                throw new ThemePackException(ErrorCodes.IpcMethodUnsupported, $"unknown control method: {req.Method}", "apply");
        }
    }

    /// <summary>从控制请求参数中反序列化指定类型的参数对象，参数缺失时返回默认实例。</summary>
    /// <typeparam name="T">目标参数类型。</typeparam>
    /// <param name="req">控制请求。</param>
    private static T ParseParams<T>(ControlRequest req) where T : new()
        => TpJson.FromElement<T>(req.Params) ?? new T();
}

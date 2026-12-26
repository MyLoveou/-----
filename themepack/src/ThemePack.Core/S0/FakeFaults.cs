namespace ThemePack.Core;

/// <summary>S0 fake worker 支持的故障注入取值，通过 THEMEPACK_FAKE_FAIL 环境变量或测试配置指定。</summary>
public static class FakeFaults
{
    /// <summary>worker 启动后立即崩溃。</summary>
    public const string CrashOnStart = "crash-on-start";

    /// <summary>握手阶段输出非法 JSON 首行，模拟协议损坏。</summary>
    public const string BadJson = "bad-json";

    /// <summary>prepare 请求返回失败响应。</summary>
    public const string Prepare = "prepare";

    /// <summary>prepare 请求挂起不响应，模拟超时。</summary>
    public const string PrepareHang = "prepare-hang";

    /// <summary>commit 请求返回失败响应。</summary>
    public const string Commit = "commit";

    /// <summary>commit 请求挂起不响应，模拟提交超时。</summary>
    public const string CommitHang = "commit-hang";

    /// <summary>在 commit 生效之前崩溃，用于验证提交点恢复。</summary>
    public const string CrashBeforeCommit = "crash-before-commit";

    /// <summary>commit 后不发送首帧，模拟首帧超时。</summary>
    public const string FirstFrameHang = "first-frame";

    /// <summary>applyDelta 增量请求返回失败。</summary>
    public const string ApplyDelta = "apply-delta";

    /// <summary>applyDelta 的 rebuild 变体返回失败。</summary>
    public const string Rebuild = "rebuild";

    /// <summary>请求返回过期 generation 错误。</summary>
    public const string StaleGeneration = "stale-generation";

    /// <summary>rollback 请求返回失败。</summary>
    public const string Rollback = "rollback";
}

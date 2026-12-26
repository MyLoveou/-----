namespace ThemePack.Core;

/// <summary>rollback 请求负载，要求 worker 回退到指定的恢复目标或隐藏当前内容。</summary>
public sealed class RollbackPayload
{
    /// <summary>被回滚的 generation。</summary>
    public string Generation { get; set; } = "";

    /// <summary>回退目标；为空表示退回无主题或隐藏当前内容。</summary>
    public RollbackRestore? Restore { get; set; }

    /// <summary>执行回滚的原因说明。</summary>
    public string Reason { get; set; } = "";
}

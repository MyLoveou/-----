namespace ThemePack.Core;

/// <summary>LiveMutation 操作状态常量，描述运行期操作从校验到终态的状态机取值。</summary>
public static class OpStates
{
    /// <summary>校验阶段：检查请求参数、期望修订号与目标表面。</summary>
    public const string Validating = "Validating";

    /// <summary>应用阶段：正在将改动下发给受影响的表面。</summary>
    public const string Applying = "Applying";

    /// <summary>验证阶段：正在读回并确认改动已生效。</summary>
    public const string Verifying = "Verifying";

    /// <summary>回滚阶段：正在用操作前快照补偿已产生的改动。</summary>
    public const string RollingBack = "RollingBack";

    /// <summary>已回滚终态：改动已撤销，状态恢复到操作前。</summary>
    public const string RolledBack = "RolledBack";

    /// <summary>成功终态：操作已生效并提交。</summary>
    public const string Committed = "Committed";

    /// <summary>中止终态：校验失败或改动未生效，未提交任何更改。</summary>
    public const string Aborted = "Aborted";

    /// <summary>失败终态：补偿失败，需要后续恢复或人工介入。</summary>
    public const string Failed = "Failed";
}

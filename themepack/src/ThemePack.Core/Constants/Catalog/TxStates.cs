namespace ThemePack.Core;

/// <summary>ApplyTransaction 事务状态常量，描述事务从校验到终态的状态机取值。</summary>
public static class TxStates
{
    /// <summary>校验阶段：检查目标、Profile、基线等前置条件。</summary>
    public const string Validating = "Validating";

    /// <summary>准备阶段：物化新 generation 的配置并拉起候选 worker。</summary>
    public const string Preparing = "Preparing";

    /// <summary>提交阶段：切换 worker 并写入新的 Profile、Previous 与 Active。</summary>
    public const string Committing = "Committing";

    /// <summary>健康检查阶段：提交后验证首帧、心跳与读回结果。</summary>
    public const string HealthChecking = "HealthChecking";

    /// <summary>回滚阶段：正在用 pre 恢复点补偿已产生的副作用。</summary>
    public const string RollingBack = "RollingBack";

    /// <summary>成功终态：事务已提交并完成。</summary>
    public const string Committed = "Committed";

    /// <summary>中止终态：校验或准备阶段失败、取消，尚未产生需补偿的副作用。</summary>
    public const string Aborted = "Aborted";

    /// <summary>已回滚终态：补偿成功，状态已恢复到事务开始前。</summary>
    public const string RolledBack = "RolledBack";

    /// <summary>失败终态：补偿或恢复失败，需要进入安全模式或人工介入。</summary>
    public const string Failed = "Failed";

    /// <summary>全部终态集合：进入其中任一状态后事务不再迁移。</summary>
    public static readonly string[] Terminal = [Committed, Aborted, RolledBack, Failed];
}

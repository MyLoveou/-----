namespace ThemePack.Core;

/// <summary>事务的机器可读结果摘要，按事务类型只填充相关字段；成功提交或进入终态时写入。</summary>
public sealed class TransactionResult
{
    /// <summary>提交后 Active 的 generation；无 Active（恢复基线或卸载）时为空。</summary>
    public string? Generation { get; set; }

    /// <summary>提交后 Active 的 state epoch；无 Active 时为空。</summary>
    public int? StateEpoch { get; set; }

    /// <summary>提交后的 Profile 修订号；Profile 未变化时为空。</summary>
    public int? ProfileRevision { get; set; }

    /// <summary>recover 事务最终实际采用的恢复路径（fallback 或 rollback）。</summary>
    public string? RecoverPath { get; set; }

    /// <summary>本次提交中处于降级状态的表面列表，与 Active 的降级记录对应。</summary>
    public List<string>? DegradedSurfaces { get; set; }

    /// <summary>基线恢复是否完整完成；仅当恢复缺口列表为空时为 true。</summary>
    public bool? RestoreComplete { get; set; }

    /// <summary>基线恢复过程中遗留的缺口列表，与事务日志中的恢复缺口镜像一致。</summary>
    public List<BaselineGap>? RestoreGaps { get; set; }

    /// <summary>事务结束后是否处于安全模式。</summary>
    public bool? SafeMode { get; set; }

    /// <summary>卸载后是否保留了该主题的 Profile。</summary>
    public bool? ProfileRetained { get; set; }

    /// <summary>保留 Profile 的原因（如 removeProfile-false、other-generation-installed）。</summary>
    public string? ProfileRetentionReason { get; set; }

    /// <summary>卸载时已墓碑或移除的 generation；失败时不得声称已移除。</summary>
    public string? RemovedGeneration { get; set; }

    /// <summary>卸载的全部步骤是否成功完成且主题包已清理。</summary>
    public bool? UninstallComplete { get; set; }
}

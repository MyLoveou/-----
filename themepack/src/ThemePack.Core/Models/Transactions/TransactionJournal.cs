namespace ThemePack.Core;

/// <summary>事务日志（journal），随事务阶段推进持续更新，记录状态、目标、结果与错误，用于幂等提交与启动恢复。</summary>
public sealed class TransactionJournal
{
    /// <summary>事务 journal 与 pre 文件的格式版本，当前为 1。</summary>
    public int TxFormatVersion { get; set; } = 1;

    /// <summary>事务唯一标识（tx- 前缀的 ULID），同时作为 correlationId。</summary>
    public string TxId { get; set; } = "";

    /// <summary>事务类型，取值为 TxKinds 常量之一。</summary>
    public string Kind { get; set; } = "";

    /// <summary>事务当前状态，取值为 TxStates 常量之一。</summary>
    public string State { get; set; } = TxStates.Validating;

    /// <summary>事务所属用户会话的十进制编号。</summary>
    public string SessionId { get; set; } = "1";

    /// <summary>事务创建时的 UTC 时间（ISO-8601）。</summary>
    public string CreatedAt { get; set; } = Time.NowIso();

    /// <summary>事务最近一次写入的 UTC 时间（ISO-8601）。</summary>
    public string UpdatedAt { get; set; } = Time.NowIso();

    /// <summary>事务进入终态的 UTC 时间（ISO-8601）；尚未完成时为空。</summary>
    public string? CompletedAt { get; set; }

    /// <summary>事务创建时解析并冻结的目标信息。</summary>
    public TransactionTarget Target { get; set; } = new();

    /// <summary>事务 pre 文件相对数据根的 POSIX 路径（transactions 目录下，以 txId 命名）。</summary>
    public string PreRef { get; set; } = "";

    /// <summary>事务成功或终态的结果摘要；尚未产生结果时为空。</summary>
    public TransactionResult? Result { get; set; }

    /// <summary>事务失败时的结构化错误对象；成功提交时为空。</summary>
    public ErrorObject? Error { get; set; }

    /// <summary>基线恢复过程中遗留的缺口，仅恢复类事务使用。</summary>
    public List<BaselineGap> RestoreGaps { get; set; } = new();

    /// <summary>事务步骤台账；卸载时记录各步骤状态以支持幂等续跑，其他类型可作诊断记录。</summary>
    public List<string> Steps { get; set; } = new();

    /// <summary>事务过程中的告警诊断信息，不改变事务状态。</summary>
    public List<string> Warnings { get; set; } = new();

    /// <summary>该事务是否由启动恢复流程收敛到终态。</summary>
    public bool Recovered { get; set; }

    /// <summary>启动恢复流程收敛该事务的 UTC 时间（ISO-8601）；未被恢复时为空。</summary>
    public string? RecoveredAt { get; set; }
}

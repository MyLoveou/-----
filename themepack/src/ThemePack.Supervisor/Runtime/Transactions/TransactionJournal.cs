using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>事务日志与前置快照的通用操作：创建、状态推进、失败标记与外部快照捕获。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>创建处于校验状态的事务日志，记录事务类型、目标与时间戳。</summary>
    /// <param name="txId">事务 ID。</param>
    /// <param name="kind">事务类型。</param>
    /// <param name="target">事务目标描述。</param>
    private static TransactionJournal NewJournal(string txId, string kind, TransactionTarget target) => new()
    {
        TxId = txId,
        Kind = kind,
        State = TxStates.Validating,
        SessionId = "1",
        CreatedAt = Time.NowIso(),
        UpdatedAt = Time.NowIso(),
        Target = target,
        PreRef = "",
    };

    /// <summary>推进事务日志状态并落盘；进入终态时同时记录完成时间。</summary>
    /// <param name="journal">待推进的事务日志。</param>
    /// <param name="state">目标事务状态。</param>
    private void UpdateJournal(TransactionJournal journal, string state)
    {
        journal.State = state;
        journal.UpdatedAt = Time.NowIso();
        if (TxStates.Terminal.Contains(state)) journal.CompletedAt = Time.NowIso();
        _store.WriteJournal(journal);
    }

    /// <summary>捕获事务前置外部状态快照，快照目录以事务 ID 加 /pre 命名。</summary>
    /// <param name="txId">事务 ID。</param>
    private List<ExternalSnapshot> CapturePreExternal(string txId)
        => _store.CaptureExternalSnapshots(txId + "/pre");

    /// <summary>把事务日志标记为失败终态并落盘，保留调用方提供的错误对象。</summary>
    /// <param name="journal">待标记的事务日志。</param>
    /// <param name="error">失败错误对象。</param>
    private void FailJournal(TransactionJournal journal, ErrorObject error)
    {
        journal.Error = error;
        journal.State = TxStates.Failed;
        journal.UpdatedAt = Time.NowIso();
        journal.CompletedAt = Time.NowIso();
        _store.WriteJournal(journal);
    }
}

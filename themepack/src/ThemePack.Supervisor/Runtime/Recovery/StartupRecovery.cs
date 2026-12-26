using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>启动恢复：在加载状态前把未完成事务与 profile.apply 操作按各自前置快照恢复。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>已提交、已回滚、已中止或已失败的实时变更状态，视为终态无需恢复。</summary>
    private static readonly string[] TerminalOpStates = [OpStates.Committed, OpStates.RolledBack, OpStates.Aborted, OpStates.Failed];

    /// <summary>扫描事务与实时变更目录，恢复所有非终态记录并记录恢复统计日志。</summary>
    private Task RecoverUnfinishedAsync()
    {
        var recoveredTx = RecoverUnfinishedTransactions();
        var recoveredOps = RecoverUnfinishedOps();
        if (recoveredTx + recoveredOps > 0)
            _store.Log.Write("recovery.completed", new { transactions = recoveredTx, ops = recoveredOps });
        return Task.CompletedTask;
    }

    /// <summary>按文件名顺序扫描事务目录，恢复所有非终态事务并返回恢复数量。</summary>
    private int RecoverUnfinishedTransactions()
    {
        var recovered = 0;
        if (!Directory.Exists(_store.TransactionsDir)) return recovered;
        foreach (var file in Directory.GetFiles(_store.TransactionsDir, "tx-*.json")
                     .Where(f => !f.EndsWith(".pre.json", StringComparison.Ordinal))
                     .OrderBy(f => f, StringComparer.Ordinal))
        {
            var txId = Path.GetFileNameWithoutExtension(file);
            var journal = _store.LoadJournal(txId);
            if (journal == null || TxStates.Terminal.Contains(journal.State)) continue;
            RecoverTransaction(journal);
            recovered++;
        }
        return recovered;
    }

    /// <summary>按文件名顺序扫描操作目录，恢复所有非终态实时变更并返回恢复数量。</summary>
    private int RecoverUnfinishedOps()
    {
        var recovered = 0;
        if (!Directory.Exists(_store.OpsDir)) return recovered;
        foreach (var file in Directory.GetFiles(_store.OpsDir, "op-*.json")
                     .Where(f => !f.EndsWith(".pre.json", StringComparison.Ordinal))
                     .OrderBy(f => f, StringComparer.Ordinal))
        {
            var opId = Path.GetFileNameWithoutExtension(file);
            var op = _store.LoadOp(opId);
            if (op == null || TerminalOpStates.Contains(op.State)) continue;
            RecoverOp(op);
            recovered++;
        }
        return recovered;
    }

    /// <summary>按前置快照恢复活动、上一版本与档案状态：存在则按快照写回，不存在则删除对应状态文件。</summary>
    /// <param name="pre">已加载的事务前置快照。</param>
    private void RestoreStateFromPre(TransactionPre pre)
    {
        if (pre.Active != null) _store.SaveActive(pre.Active); else _store.DeleteActive();
        if (pre.Previous != null) _store.SavePrevious(pre.Previous); else _store.DeletePrevious();
        // 目标主题的旧档案（新档案可能在提交窗口内刚于 Active 之前写入）。
        if (pre.TargetThemeId != null)
        {
            if (pre.TargetProfileBefore != null) _store.SaveProfile(pre.TargetProfileBefore);
            else _store.DeleteProfile(pre.TargetThemeId);
        }
        // 当时活动主题的旧档案（例如 uninstall/restore/apply 之前）。
        if (pre.Profile != null) _store.SaveProfile(pre.Profile);
    }

    /// <summary>恢复单个非终态事务：按前置快照恢复外部与内部状态；缺少前置快照或恢复异常时写失败终态。</summary>
    /// <param name="journal">待恢复的事务日志。</param>
    private void RecoverTransaction(TransactionJournal journal)
    {
        var now = Time.NowIso();
        var pre = _store.LoadPre(journal.TxId);
        if (pre == null)
        {
            FailUnrecoverableTransaction(journal, now);
            return;
        }
        try
        {
            _store.RestoreExternalSnapshots(pre.ExternalSnapshots);
            RestoreStateFromPre(pre);
            CompleteRecoveredTransaction(journal, pre, now);
        }
        catch (Exception ex)
        {
            FailRecoveredTransaction(journal, now, ex);
        }
    }

    /// <summary>把缺少前置快照的事务标记为失败终态并记录恢复失败日志。</summary>
    /// <param name="journal">待标记的事务日志。</param>
    /// <param name="now">统一恢复时间戳。</param>
    private void FailUnrecoverableTransaction(TransactionJournal journal, string now)
    {
        journal.State = TxStates.Failed;
        journal.Error = ErrorObject.Of(ErrorCodes.StateRecoveredOnStart, "non-terminal transaction has no pre snapshot; state was not partially restored", "apply");
        MarkRecovered(journal, now);
        _store.WriteJournal(journal);
        _store.Log.Write("tx.recovery.failed", new { reason = "missing-pre" }, journal.TxId);
    }

    /// <summary>写入已恢复事务的终态、恢复信息、结果与恢复日志；中止阶段记为 Aborted，其余记为 RolledBack。</summary>
    /// <param name="journal">待恢复的事务日志。</param>
    /// <param name="pre">事务前置快照。</param>
    /// <param name="now">统一恢复时间戳。</param>
    private void CompleteRecoveredTransaction(TransactionJournal journal, TransactionPre pre, string now)
    {
        journal.State = journal.State is TxStates.Validating or TxStates.Preparing ? TxStates.Aborted : TxStates.RolledBack;
        journal.Error = ErrorObject.Of(ErrorCodes.StateRecoveredOnStart, $"interrupted {journal.Kind} transaction recovered from pre snapshot on supervisor startup", "apply");
        MarkRecovered(journal, now);
        journal.Result ??= new TransactionResult
        {
            Generation = pre.Active?.Generation,
            StateEpoch = pre.Active?.StateEpoch,
            ProfileRevision = pre.Active?.ProfileRevision,
            SafeMode = pre.Active?.SafeMode,
        };
        _store.WriteJournal(journal);
        _store.Log.Write("tx.recovered", new
        {
            kind = journal.Kind,
            restoredState = journal.State,
            activeGeneration = pre.Active?.Generation,
            previousGeneration = pre.Previous?.Active.Generation,
            externalSnapshots = pre.ExternalSnapshots.Count,
        }, journal.TxId);
    }

    /// <summary>把恢复失败的事务标记为失败终态并记录日志，随后抛出启动恢复异常。</summary>
    /// <param name="journal">恢复失败的事务日志。</param>
    /// <param name="now">统一恢复时间戳。</param>
    /// <param name="ex">恢复过程中捕获的异常。</param>
    private void FailRecoveredTransaction(TransactionJournal journal, string now, Exception ex)
    {
        journal.State = TxStates.Failed;
        journal.Error = ErrorObject.Of(ErrorCodes.StateRecoveredOnStart, "recovery failed: " + ex.Message, "apply");
        MarkRecovered(journal, now);
        _store.WriteJournal(journal);
        _store.Log.Write("tx.recovery.failed", new { error = ex.Message }, journal.TxId);
        throw new ThemePackException(ErrorCodes.StateRecoveredOnStart, "transaction recovery failed for " + journal.TxId + ": " + ex.Message, "apply");
    }

    /// <summary>填充恢复标记与各恢复时间戳字段。</summary>
    /// <param name="journal">事务日志。</param>
    /// <param name="now">统一恢复时间戳。</param>
    private static void MarkRecovered(TransactionJournal journal, string now)
    {
        journal.Recovered = true;
        journal.RecoveredAt = now;
        journal.UpdatedAt = now;
        journal.CompletedAt = now;
    }

    /// <summary>恢复单个非终态实时变更：按操作前置快照写回旧档案与旧活动状态，并把操作记为已回滚或已中止。</summary>
    /// <param name="op">待恢复的实时变更操作记录。</param>
    private void RecoverOp(LiveMutation op)
    {
        var now = Time.NowIso();
        var pre = _store.LoadOpPre(op.OpId);
        if (pre == null)
        {
            op.State = OpStates.Failed;
            op.Error = ErrorObject.Of(ErrorCodes.StateRecoveredOnStart, "non-terminal live mutation has no pre snapshot", "apply");
            op.Recovered = true; op.RecoveredAt = now; op.UpdatedAt = now; op.CompletedAt = now;
            _store.WriteOp(op);
            _store.Log.Write("op.recovery.failed", new { reason = "missing-pre" }, op.OpId);
            return;
        }
        // 实时变更只有在所有 worker 增量成功后才改 Profile/Active；这里恢复旧快照。
        if (pre.Profile != null) _store.SaveProfile(pre.Profile);
        if (pre.Active != null) _store.SaveActive(ActiveState.FromSnapshot(pre.Active, pre.Active.LastHealthyAt));
        op.State = op.State is OpStates.Validating ? OpStates.Aborted : OpStates.RolledBack;
        op.Error = ErrorObject.Of(ErrorCodes.StateRecoveredOnStart, "interrupted live mutation recovered from pre snapshot on supervisor startup", "apply");
        op.Recovered = true; op.RecoveredAt = now; op.UpdatedAt = now; op.CompletedAt = now;
        _store.WriteOp(op);
        _store.Log.Write("op.recovered", new { kind = op.Kind, restoredState = op.State, profileRevision = pre.Profile?.Revision, targets = op.Targets }, op.OpId);
    }
}

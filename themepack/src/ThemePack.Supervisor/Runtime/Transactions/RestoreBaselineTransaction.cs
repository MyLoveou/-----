using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>restore-baseline 事务：校验基线冲突与缺口，停止工作进程并把外部状态恢复为首次接管前基线。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>恢复首次接管前的基线外部状态，并按参数校验覆盖冲突与不完整基线确认。</summary>
    /// <param name="p">恢复基线参数，包含是否允许覆盖外部状态与是否允许部分恢复。</param>
    /// <param name="ct">事务执行期间的取消令牌。</param>
    public Task<object> RestoreBaselineAsync(RestoreBaselineParams p, CancellationToken ct = default)
        => RunInGateAsync(() => RestoreBaselineCoreAsync(p));

    /// <summary>在写闸门内执行 restore-baseline 事务：校验基线、写入前置快照、恢复外部状态并在失败时回滚。</summary>
    /// <param name="p">恢复基线参数。</param>
    private async Task<object> RestoreBaselineCoreAsync(RestoreBaselineParams p)
    {
        var baseline = ResolveRestorableBaseline(p);
        var txId = Ids.NewTxId();
        var journal = NewJournal(txId, TxKinds.RestoreBaseline, new TransactionTarget
        {
            Generation = null, ThemeId = _active?.ThemeId, ThemeVersion = _active?.ThemeVersion, ProfileId = _active?.ProfileId,
            AllowPartial = p.AllowPartial, AllowOverwriteExternal = p.AllowOverwriteExternal,
        });
        _store.WriteJournal(journal);
        _store.Log.Write("tx.started", new { kind = journal.Kind, allowPartial = p.AllowPartial, allowOverwrite = p.AllowOverwriteExternal }, txId);
        var preExternals = CapturePreExternal(txId);
        journal.PreRef = _store.PreRef(txId);
        _store.WritePre(BuildPre(txId, TxKinds.RestoreBaseline, preExternals));
        UpdateJournal(journal, TxStates.Preparing);
        UpdateJournal(journal, TxStates.Committing);
        try
        {
            return await ExecuteRestoreBaselineAsync(baseline, txId, journal);
        }
        catch (Exception ex)
        {
            throw RestoreBaselineRollback(ex, txId, journal);
        }
    }

    /// <summary>加载或返回已缓存的基线，并校验外部状态冲突与基线缺口确认条件。</summary>
    /// <param name="p">恢复基线参数。</param>
    private Baseline ResolveRestorableBaseline(RestoreBaselineParams p)
    {
        var baseline = _baseline ?? _store.LoadBaseline();
        if (baseline == null) throw Fail(ErrorCodes.StateBaselineMissing, "baseline is missing; cannot restore pre-install state", "validate");
        _baseline = baseline;
        var currentDigest = _store.CurrentExternalDigest();
        if (!p.AllowOverwriteExternal && !string.Equals(currentDigest, baseline.ExternalDigest, StringComparison.Ordinal))
            throw Fail(ErrorCodes.ApplyBaselineConflict, "current external state differs from baseline; explicit confirmation required", "validate");
        if ((!baseline.CaptureComplete || baseline.Gaps.Count > 0) && !p.AllowPartial)
            throw Fail(ErrorCodes.ApplyBaselineIncomplete, "baseline has gaps; explicit partial confirmation required", "validate");
        return baseline;
    }

    /// <summary>执行基线恢复：停止工作进程、恢复外部快照、删除活动与上一版本状态并提交事务日志结果。</summary>
    /// <param name="baseline">已校验的基线。</param>
    /// <param name="txId">事务 ID。</param>
    /// <param name="journal">restore-baseline 事务日志。</param>
    private async Task<object> ExecuteRestoreBaselineAsync(Baseline baseline, string txId, TransactionJournal journal)
    {
        await StopAllLiveWorkersAsync();
        _store.RestoreExternalSnapshots(baseline.ExternalSnapshots);
        _store.DeleteActive();
        _store.DeletePrevious();
        _active = null;
        _previous = null;
        journal.RestoreGaps = new(baseline.Gaps);
        journal.Result = new TransactionResult { Generation = null, StateEpoch = null, ProfileRevision = null, RestoreComplete = baseline.Gaps.Count == 0, RestoreGaps = new(baseline.Gaps), SafeMode = false };
        UpdateJournal(journal, TxStates.Committed);
        _store.Log.Write("state.restored-baseline", new { baselineId = baseline.BaselineId, captureComplete = baseline.CaptureComplete, gaps = baseline.Gaps.Count, externalDigest = _store.CurrentExternalDigest() }, txId);
        return new { txId, restoredBaseline = true, restoreComplete = baseline.Gaps.Count == 0, gaps = baseline.Gaps, baselineRetained = true, active = (object?)null, previous = (object?)null };
    }

    /// <summary>restore-baseline 失败时按前置快照恢复外部状态，把事务日志标记为已回滚并返回待抛出的异常。</summary>
    /// <param name="ex">捕获到的异常。</param>
    /// <param name="txId">事务 ID。</param>
    /// <param name="journal">restore-baseline 事务日志。</param>
    private ThemePackException RestoreBaselineRollback(Exception ex, string txId, TransactionJournal journal)
    {
        var tpe = ex as ThemePackException ?? new ThemePackException(ErrorCodes.ApplyValidationFailed, ex.Message, "apply");
        var pre = _store.LoadPre(txId);
        try
        {
            if (pre != null) _store.RestoreExternalSnapshots(pre.ExternalSnapshots);
        }
        catch (Exception rex)
        {
            _store.Log.Write("tx.rollback.failed", new { error = rex.Message }, txId);
            tpe = new ThemePackException(ErrorCodes.ApplyRollbackFailed, "restore-baseline rollback failed: " + rex.Message, "apply");
        }
        journal.Error = tpe.Error;
        journal.State = TxStates.RolledBack;
        journal.UpdatedAt = Time.NowIso();
        journal.CompletedAt = Time.NowIso();
        _store.WriteJournal(journal);
        return tpe;
    }
}

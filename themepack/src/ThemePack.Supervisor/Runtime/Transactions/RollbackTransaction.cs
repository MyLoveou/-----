using System.Text.Json;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>rollback 事务：把上一版本快照重新应用为活动状态，并把当前状态保留为新的上一版本。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>回滚到上一版本主题，串行执行 rollback 事务并返回提交结果。</summary>
    /// <param name="ct">事务执行期间的取消令牌。</param>
    public Task<object> RollbackAsync(CancellationToken ct = default)
        => RunInGateAsync(() => RollbackCoreAsync(ct));

    /// <summary>在写闸门内执行 rollback 事务：校验目标、写入前置快照、启动候选工作进程并提交，失败时恢复前置状态。</summary>
    /// <param name="ct">事务执行期间的取消令牌。</param>
    private async Task<object> RollbackCoreAsync(CancellationToken ct)
    {
        var oldActive = _active;
        var oldPrevious = _previous;
        var targetTheme = ResolveRollbackTarget(oldActive, oldPrevious);
        var txId = Ids.NewTxId();
        var journal = NewJournal(txId, TxKinds.Rollback, new TransactionTarget { Generation = targetTheme.Generation, ThemeId = targetTheme.ThemeId, ThemeVersion = targetTheme.ThemeVersion, ProfileId = oldPrevious!.ProfileSnapshot.ProfileId, RestoreFrom = "previous" });
        _store.WriteJournal(journal);
        _store.Log.Write("tx.started", new { kind = journal.Kind, from = oldActive!.Generation, target = targetTheme.Generation }, txId);

        _baseline = _store.CaptureBaselineIfMissing(_userSidHash);
        var preExternals = CapturePreExternal(txId);
        var pre = BuildPre(txId, TxKinds.Rollback, preExternals);
        pre.TargetThemeId = targetTheme.ThemeId;
        pre.TargetProfileBefore = _store.LoadProfile(targetTheme.ThemeId, oldPrevious.ProfileSnapshot.ProfileId);
        journal.PreRef = _store.PreRef(txId);
        _store.WritePre(pre);
        UpdateJournal(journal, TxStates.Preparing);

        var targetProfile = BuildRollbackTargetProfile(targetTheme, oldPrevious.ProfileSnapshot);
        var (bindings, plans) = BuildBindingsAndPlans(targetTheme, targetProfile, txId);
        var newWorkers = new List<WorkerProcess>();
        try
        {
            newWorkers = await StartWorkersAsync(plans, txId, ct);
            await PrepareWorkersAsync(newWorkers, txId, ct);
            UpdateJournal(journal, TxStates.Committing);
            await CommitAndCheckWorkersAsync(newWorkers, txId, ct);
            UpdateJournal(journal, TxStates.HealthChecking);
            return await CommitRollbackAsync(targetTheme, txId, journal, pre, oldActive!, oldPrevious, targetProfile, bindings, newWorkers);
        }
        catch (Exception ex)
        {
            var tpe = ex as ThemePackException ?? new ThemePackException(ErrorCodes.ApplyRollbackFailed, ex.Message, "apply");
            await HandleRollbackFailureAsync(newWorkers, pre, txId, tpe, journal);
            throw tpe;
        }
    }

    /// <summary>校验 rollback 的前置条件并解析上一版本世代对应的主题定义。</summary>
    /// <param name="oldActive">当前活动状态。</param>
    /// <param name="oldPrevious">上一版本快照。</param>
    private static S0Theme ResolveRollbackTarget(ActiveState? oldActive, PreviousState? oldPrevious)
    {
        if (oldActive == null) throw Fail(ErrorCodes.ApplyValidationFailed, "no active theme to roll back", "validate");
        if (oldPrevious == null) throw Fail(ErrorCodes.ApplyValidationFailed, "no previous theme; use restore-baseline for baseline fallback", "validate");
        var targetGeneration = oldPrevious.Active.Generation;
        return S0Themes.FindByGeneration(targetGeneration)
            ?? throw Fail(ErrorCodes.ApplyValidationFailed, $"previous generation is not in S0 catalog: {targetGeneration}", "validate");
    }

    /// <summary>根据上一版本档案快照构建新档案修订：修订号取已有档案与快照修订的较大者再加一。</summary>
    /// <param name="targetTheme">回滚目标主题。</param>
    /// <param name="snapshot">上一版本的档案快照。</param>
    private Profile BuildRollbackTargetProfile(S0Theme targetTheme, ProfileSnapshot snapshot)
    {
        var existingTargetProfile = _store.LoadProfile(targetTheme.ThemeId, snapshot.ProfileId);
        return new Profile
        {
            ThemeId = targetTheme.ThemeId,
            ProfileId = snapshot.ProfileId,
            Revision = Math.Max(existingTargetProfile?.Revision ?? 0, snapshot.Revision) + 1,
            PresetId = snapshot.PresetId,
            Overrides = new Dictionary<string, JsonElement>(snapshot.Overrides),
            DisabledSurfaces = new List<string>(snapshot.DisabledSurfaces),
            UpdatedAt = Time.NowIso(),
        };
    }

    /// <summary>提交 rollback：写入档案新修订与新的上一版本快照、更新活动状态、替换工作进程并停止旧进程。</summary>
    /// <param name="targetTheme">回滚目标主题。</param>
    /// <param name="txId">事务 ID。</param>
    /// <param name="journal">rollback 事务日志。</param>
    /// <param name="pre">rollback 前置快照。</param>
    /// <param name="oldActive">回滚前的活动状态。</param>
    /// <param name="oldPrevious">被重新启用的上一版本快照。</param>
    /// <param name="targetProfile">回滚后的目标档案。</param>
    /// <param name="bindings">回滚后的解析绑定。</param>
    /// <param name="newWorkers">已提交并校验通过的新工作进程。</param>
    private async Task<object> CommitRollbackAsync(S0Theme targetTheme, string txId, TransactionJournal journal, TransactionPre pre,
        ActiveState oldActive, PreviousState oldPrevious, Profile targetProfile, List<ResolvedBinding> bindings, List<WorkerProcess> newWorkers)
    {
        _store.SaveProfile(targetProfile);
        _store.Log.Write("profile.written", new { themeId = targetProfile.ThemeId, revision = targetProfile.Revision, rollback = true }, txId);
        var newPrevious = FreezePrevious(oldActive, CurrentProfile(oldActive), pre.ExternalSnapshots, txId, targetTheme.Alias);
        _store.SavePrevious(newPrevious);

        var newActive = BuildRollbackActive(oldActive, oldPrevious, targetProfile, bindings, txId);
        _store.SaveActive(newActive);
        journal.Result = new TransactionResult { Generation = newActive.Generation, StateEpoch = newActive.StateEpoch, ProfileRevision = newActive.ProfileRevision, RecoverPath = null };
        UpdateJournal(journal, TxStates.Committed);
        _active = newActive;
        _previous = newPrevious;
        ReplaceWorkers(newWorkers);
        _store.Log.Write("state.committed", new { generation = newActive.Generation, stateEpoch = newActive.StateEpoch, profileRevision = newActive.ProfileRevision, previousGeneration = newPrevious.Active.Generation, rollback = true }, txId);
        var oldWorkers = TakePreviousWorkersSnapshotAndClearForStop();
        if (oldWorkers.Count > 0) await StopWorkersAsync(oldWorkers);
        return new { txId, committed = true, active = newActive, previous = newPrevious, workerCount = newWorkers.Count };
    }

    /// <summary>根据上一版本活动快照与新的档案修订构建回滚后的活动状态，保留降级列表并提升世代号。</summary>
    /// <param name="oldActive">回滚前的活动状态。</param>
    /// <param name="oldPrevious">被重新启用的上一版本快照。</param>
    /// <param name="targetProfile">回滚后的目标档案。</param>
    /// <param name="bindings">回滚后的解析绑定。</param>
    /// <param name="txId">事务 ID。</param>
    private ActiveState BuildRollbackActive(ActiveState oldActive, PreviousState oldPrevious, Profile targetProfile, List<ResolvedBinding> bindings, string txId)
    {
        var now = Time.NowIso();
        var newActive = ActiveState.FromSnapshot(oldPrevious.Active, now);
        newActive.ProfileRevision = targetProfile.Revision;
        newActive.PresetId = targetProfile.PresetId;
        newActive.ResolvedProfileDigest = ResolvedProfileDigest(targetProfile);
        newActive.Bindings = bindings;
        newActive.Degradations = new(oldPrevious.Active.Degradations);
        newActive.DisabledSurfaces = new(targetProfile.DisabledSurfaces);
        newActive.StateEpoch = oldActive.StateEpoch + 1;
        newActive.Enabled = true;
        newActive.SafeMode = false;
        newActive.TransactionId = txId;
        newActive.AppliedAt = now;
        newActive.LastHealthyAt = now;
        newActive.SessionId = _options.SessionId;
        newActive.UserSidHash = _userSidHash;
        return newActive;
    }

    /// <summary>处理 rollback 尝试中的异常：尽力恢复外部快照与前置状态，失败时记录日志并把旧活动状态标记为安全模式。</summary>
    /// <param name="newWorkers">本次尝试已启动的候选工作进程。</param>
    /// <param name="pre">rollback 前置快照。</param>
    /// <param name="txId">事务 ID。</param>
    /// <param name="tpe">导致失败的异常。</param>
    /// <param name="journal">rollback 事务日志。</param>
    private async Task HandleRollbackFailureAsync(List<WorkerProcess> newWorkers, TransactionPre pre, string txId, ThemePackException tpe, TransactionJournal journal)
    {
        try
        {
            await RestoreAfterFailedApplyAsync(newWorkers, pre, txId, tpe, journal);
        }
        catch (Exception rex)
        {
            _store.Log.Write("tx.rollback.failed", new { error = rex.Message }, txId);
            FailJournal(journal, tpe.Error);
            MarkActiveSafeMode();
        }
    }
}

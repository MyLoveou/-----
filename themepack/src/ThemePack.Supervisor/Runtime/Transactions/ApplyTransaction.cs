using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>apply 事务：校验主题、写入前置快照、启动候选工作进程、提交新状态并在失败时回滚。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>应用指定 S0 假主题（主题 ID 或别名），串行执行完整 apply 事务并返回提交结果。</summary>
    /// <param name="themeId">主题 ID 或别名。</param>
    /// <param name="ct">事务执行期间的取消令牌。</param>
    public Task<object> ApplyAsync(string themeId, CancellationToken ct = default)
        => RunInGateAsync(() => ApplyCoreAsync(themeId, ct));

    /// <summary>在写闸门内执行 apply 事务：准备目标、前置快照、候选工作进程并提交，失败时进入回滚处理。</summary>
    /// <param name="themeId">主题 ID 或别名。</param>
    /// <param name="ct">事务执行期间的取消令牌。</param>
    private async Task<object> ApplyCoreAsync(string themeId, CancellationToken ct)
    {
        var theme = S0Themes.FindByThemeId(themeId) ?? S0Themes.FindByAlias(themeId)
            ?? throw Fail(ErrorCodes.ApplyValidationFailed, $"unknown S0 fake theme: {themeId}", "validate");
        var txId = Ids.NewTxId();
        var journal = NewJournal(txId, TxKinds.Apply, new TransactionTarget { Generation = theme.Generation, ThemeId = theme.ThemeId, ThemeVersion = theme.ThemeVersion, ProfileId = "default" });
        _store.WriteJournal(journal);
        _store.Log.Write("tx.started", new { kind = journal.Kind, themeId = theme.ThemeId, generation = theme.Generation }, txId);

        // 基线必须在任何外部写入或 prepare 副作用之前捕获；假工作进程只在 commit 时写外部状态。
        var baseline = _store.CaptureBaselineIfMissing(_userSidHash);
        _baseline = baseline;

        var preExternals = CapturePreExternal(txId);
        var targetProfile = EnsureTargetProfile(theme, out var profileIsNew);
        if (profileIsNew) targetProfile.Revision = 1;
        var oldProfile = CurrentProfile(_active);
        var pre = BuildApplyPre(txId, theme, preExternals, oldProfile, profileIsNew, journal);
        var (bindings, plans) = BuildBindingsAndPlans(theme, targetProfile, txId);
        var newWorkers = new List<WorkerProcess>();
        try
        {
            newWorkers = await StartWorkersAsync(plans, txId, ct);
            await PrepareWorkersAsync(newWorkers, txId, ct);
            UpdateJournal(journal, TxStates.Committing);
            await CommitAndCheckWorkersAsync(newWorkers, txId, ct);
            UpdateJournal(journal, TxStates.HealthChecking);
            return await CommitApplyAsync(theme, txId, journal, pre, targetProfile, profileIsNew, bindings, newWorkers);
        }
        catch (Exception ex)
        {
            var tpe = await HandleApplyFailureAsync(ex, newWorkers, pre, txId, journal);
            throw tpe;
        }
    }

    /// <summary>写入 apply 前置快照并把事务推进到 Preparing 状态，同时记录前置快照日志。</summary>
    /// <param name="txId">事务 ID。</param>
    /// <param name="theme">目标主题。</param>
    /// <param name="preExternals">事务前捕获的外部状态快照。</param>
    /// <param name="oldProfile">旧活动状态对应的档案。</param>
    /// <param name="profileIsNew">目标主题是否没有既有档案。</param>
    /// <param name="journal">apply 事务日志。</param>
    private TransactionPre BuildApplyPre(string txId, S0Theme theme, List<ExternalSnapshot> preExternals, Profile? oldProfile, bool profileIsNew, TransactionJournal journal)
    {
        var pre = BuildPre(txId, TxKinds.Apply, preExternals);
        pre.Profile = oldProfile;
        pre.TargetThemeId = theme.ThemeId;
        pre.TargetProfileBefore = profileIsNew ? null : _store.LoadProfile(theme.ThemeId, "default");
        journal.PreRef = _store.PreRef(txId);
        _store.WritePre(pre);
        UpdateJournal(journal, TxStates.Preparing);
        _store.Log.Write("tx.pre.written", new { preRef = journal.PreRef, externalSnapshots = preExternals.Select(s => s.SnapshotRef) }, txId);
        return pre;
    }

    /// <summary>apply 提交阶段：落盘 Profile、Previous、Active 与事务日志，替换活动工作进程并停止旧进程。</summary>
    /// <param name="theme">目标主题。</param>
    /// <param name="txId">事务 ID。</param>
    /// <param name="journal">apply 事务日志。</param>
    /// <param name="pre">apply 前置快照。</param>
    /// <param name="targetProfile">提交的目标档案。</param>
    /// <param name="profileIsNew">目标主题是否没有既有档案。</param>
    /// <param name="bindings">新解析绑定。</param>
    /// <param name="newWorkers">已提交并校验通过的新工作进程。</param>
    private async Task<object> CommitApplyAsync(S0Theme theme, string txId, TransactionJournal journal, TransactionPre pre,
        Profile targetProfile, bool profileIsNew, List<ResolvedBinding> bindings, List<WorkerProcess> newWorkers)
    {
        var newPrevious = CommitApplyState(theme, txId, journal, pre, targetProfile, profileIsNew, bindings);
        var newActive = _active!;
        _previous = newPrevious;
        ReplaceWorkers(newWorkers);
        _store.Log.Write("state.committed", new { generation = newActive.Generation, stateEpoch = newActive.StateEpoch, profileRevision = newActive.ProfileRevision, previousGeneration = newPrevious?.Active.Generation, bindings = bindings.Count }, txId);
        await StopReplacedWorkersAsync(txId);
        var baseline = _baseline!;
        return new
        {
            txId, committed = true, active = newActive, previous = newPrevious,
            workerCount = newWorkers.Count, baselineCapturedAt = baseline.CapturedAt,
            baselineExternalDigest = baseline.ExternalDigest,
        };
    }

    /// <summary>落盘 apply 提交点：必要时写入新档案、冻结并保存上一版本、写入新活动状态与事务日志结果。</summary>
    /// <param name="theme">目标主题。</param>
    /// <param name="txId">事务 ID。</param>
    /// <param name="journal">apply 事务日志。</param>
    /// <param name="pre">apply 前置快照。</param>
    /// <param name="targetProfile">提交的目标档案。</param>
    /// <param name="profileIsNew">目标主题是否没有既有档案。</param>
    /// <param name="bindings">新解析绑定。</param>
    private PreviousState? CommitApplyState(S0Theme theme, string txId, TransactionJournal journal, TransactionPre pre,
        Profile targetProfile, bool profileIsNew, List<ResolvedBinding> bindings)
    {
        targetProfile.UpdatedAt = Time.NowIso();
        if (profileIsNew)
        {
            targetProfile.Revision = 1;
            _store.SaveProfile(targetProfile);
            _store.Log.Write("profile.written", new { themeId = targetProfile.ThemeId, revision = targetProfile.Revision }, txId);
        }

        var newPrevious = NextApplyPrevious(theme, pre, txId);
        if (newPrevious != null) _store.SavePrevious(newPrevious);

        var now = Time.NowIso();
        var newActive = BuildAppliedActive(theme, targetProfile, bindings, pre, txId, now);
        _store.SaveActive(newActive);
        journal.Result = new TransactionResult { Generation = newActive.Generation, StateEpoch = newActive.StateEpoch, ProfileRevision = newActive.ProfileRevision, SafeMode = false };
        UpdateJournal(journal, TxStates.Committed);
        _active = newActive;
        return newPrevious;
    }

    /// <summary>计算 apply 提交后的上一版本快照：仅当旧活动主题的世代变化时冻结旧状态，否则沿用现有上一版本。</summary>
    /// <param name="theme">目标主题。</param>
    /// <param name="pre">apply 前置快照。</param>
    /// <param name="txId">事务 ID。</param>
    private PreviousState? NextApplyPrevious(S0Theme theme, TransactionPre pre, string txId)
    {
        var oldActive = pre.Active;
        if (oldActive == null || oldActive.Generation == theme.Generation) return _previous;
        return FreezePrevious(oldActive, pre.Profile, pre.ExternalSnapshots, txId, theme.Alias);
    }

    /// <summary>根据提交参数构建新的活动状态：世代号加一、绑定与摘要更新、启用且非安全模式。</summary>
    /// <param name="theme">目标主题。</param>
    /// <param name="targetProfile">提交的目标档案。</param>
    /// <param name="bindings">新解析绑定。</param>
    /// <param name="pre">apply 前置快照。</param>
    /// <param name="txId">事务 ID。</param>
    /// <param name="now">统一的应用时间戳。</param>
    private ActiveState BuildAppliedActive(S0Theme theme, Profile targetProfile, List<ResolvedBinding> bindings, TransactionPre pre, string txId, string now) => new()
    {
        SessionId = _options.SessionId,
        UserSidHash = _userSidHash,
        StateEpoch = (pre.Active?.StateEpoch ?? 0) + 1,
        ThemeId = theme.ThemeId,
        ThemeVersion = theme.ThemeVersion,
        Generation = theme.Generation,
        ProfileId = targetProfile.ProfileId,
        ProfileRevision = targetProfile.Revision,
        PresetId = targetProfile.PresetId,
        ResolvedProfileDigest = ResolvedProfileDigest(targetProfile),
        Enabled = true,
        SafeMode = false,
        DisabledSurfaces = new(targetProfile.DisabledSurfaces),
        Bindings = bindings,
        Degradations = new(),
        TransactionId = txId,
        AppliedAt = now,
        LastHealthyAt = now,
    };

    /// <summary>记录并停止被新工作进程替换下来的旧工作进程集合。</summary>
    /// <param name="txId">事务 ID。</param>
    private async Task StopReplacedWorkersAsync(string txId)
    {
        var oldWorkers = TakePreviousWorkersSnapshotAndClearForStop();
        if (oldWorkers.Count == 0) return;
        _store.Log.Write("workers.old.stopping", new { count = oldWorkers.Count, txId }, txId);
        await StopWorkersAsync(oldWorkers);
    }

    /// <summary>处理 apply 尝试中的异常：记录失败日志并尽力回滚，回滚失败时落入兜底处理，最后返回待抛出的异常。</summary>
    /// <param name="ex">捕获到的异常。</param>
    /// <param name="newWorkers">本次尝试已启动的候选工作进程。</param>
    /// <param name="pre">apply 前置快照。</param>
    /// <param name="txId">事务 ID。</param>
    /// <param name="journal">apply 事务日志。</param>
    private async Task<ThemePackException> HandleApplyFailureAsync(Exception ex, List<WorkerProcess> newWorkers, TransactionPre pre, string txId, TransactionJournal journal)
    {
        var tpe = ex as ThemePackException ?? new ThemePackException(ErrorCodes.ApplyValidationFailed, ex.Message, "apply");
        _store.Log.Write("tx.failure", new { stage = journal.State, code = tpe.Error.Code, message = tpe.Error.Message, surface = tpe.Error.Surface }, txId);
        try
        {
            await RestoreAfterFailedApplyAsync(newWorkers, pre, txId, tpe, journal);
        }
        catch (Exception rollbackEx)
        {
            RecordApplyRollbackFailure(journal, txId, tpe, rollbackEx);
        }
        return tpe;
    }

    /// <summary>回滚失败时的兜底处理：记录日志、把旧活动状态标记为安全模式并写入失败日志。</summary>
    /// <param name="journal">apply 事务日志。</param>
    /// <param name="txId">事务 ID。</param>
    /// <param name="tpe">导致 apply 失败的异常。</param>
    /// <param name="rollbackEx">回滚过程抛出的异常。</param>
    private void RecordApplyRollbackFailure(TransactionJournal journal, string txId, ThemePackException tpe, Exception rollbackEx)
    {
        _store.Log.Write("tx.rollback.failed", new { error = rollbackEx.Message }, txId);
        // 尽力安全模式：保留旧活动状态（或空），把旧活动状态标记为安全模式；不写入新状态。
        MarkActiveSafeMode();
        FailJournal(journal, tpe.Error);
    }

    /// <summary>在 apply 失败后清理候选工作进程并按阶段恢复外部快照：处于提交阶段则回滚外部状态，否则标记中止。</summary>
    /// <param name="newWorkers">本次尝试已启动的候选工作进程。</param>
    /// <param name="pre">apply 前置快照。</param>
    /// <param name="txId">事务 ID。</param>
    /// <param name="error">导致失败的异常。</param>
    /// <param name="journal">apply 事务日志。</param>
    private async Task RestoreAfterFailedApplyAsync(List<WorkerProcess> newWorkers, TransactionPre pre, string txId, ThemePackException error, TransactionJournal journal)
    {
        var committed = journal.State is TxStates.Committing or TxStates.HealthChecking;
        try
        {
            await StopWorkersAsync(newWorkers);
            if (committed)
            {
                // 尽力撤销候选工作进程可能已产生的外部状态写入。
                _store.RestoreExternalSnapshots(pre.ExternalSnapshots);
                _store.Log.Write("tx.external.restored", new { snapshots = pre.ExternalSnapshots.Select(s => s.SnapshotRef) }, txId);
                journal.State = TxStates.RolledBack;
            }
            else
            {
                journal.State = TxStates.Aborted;
            }
            journal.Error = error.Error;
            journal.UpdatedAt = Time.NowIso();
            journal.CompletedAt = Time.NowIso();
            _store.WriteJournal(journal);
        }
        catch
        {
            // 交由调用方转换为 Failed 与安全模式。
            throw;
        }
        await Task.CompletedTask;
    }
}

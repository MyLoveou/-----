using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>disable 事务：停止活动工作进程并保留主题配置，把活动状态置为禁用。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>禁用当前活动主题：停止所有工作进程并写入禁用状态，返回禁用结果。</summary>
    /// <param name="ct">事务执行期间的取消令牌。</param>
    public Task<object> DisableAsync(CancellationToken ct = default)
        => RunInGateAsync(() => DisableCoreAsync());

    /// <summary>在写闸门内执行 disable 事务：写入前置快照、停止工作进程、提升世代号并提交禁用状态。</summary>
    private async Task<object> DisableCoreAsync()
    {
        if (_active == null) throw Fail(ErrorCodes.ApplyValidationFailed, "no active theme to disable", "apply");
        var txId = Ids.NewTxId();
        var journal = NewJournal(txId, TxKinds.Disable, new TransactionTarget { Generation = _active.Generation, ThemeId = _active.ThemeId, ThemeVersion = _active.ThemeVersion, ProfileId = _active.ProfileId });
        _store.WriteJournal(journal);
        _store.Log.Write("tx.started", new { kind = journal.Kind, generation = _active.Generation }, txId);
        var preExternals = CapturePreExternal(txId);
        journal.PreRef = _store.PreRef(txId);
        _store.WritePre(BuildPre(txId, TxKinds.Disable, preExternals));
        UpdateJournal(journal, TxStates.Preparing);
        UpdateJournal(journal, TxStates.Committing);
        await StopAllLiveWorkersAsync();
        var state = BuildDisabledActive(txId);
        _store.SaveActive(state);
        _active = state;
        journal.Result = new TransactionResult { Generation = state.Generation, StateEpoch = state.StateEpoch, ProfileRevision = state.ProfileRevision };
        UpdateJournal(journal, TxStates.Committed);
        _store.Log.Write("state.disabled", new { generation = state.Generation, enabled = false, stateEpoch = state.StateEpoch, workers = 0 }, txId);
        return new { txId, disabled = true, active = state, workerCount = 0 };
    }

    /// <summary>根据当前活动状态构建禁用后的活动状态：世代号加一、保留配置与绑定、启用标志置为 false。</summary>
    /// <param name="txId">事务 ID。</param>
    private ActiveState BuildDisabledActive(string txId)
    {
        var current = _active!;
        return new ActiveState
        {
            StateFormatVersion = 1, Kind = "active", SessionId = _options.SessionId, UserSidHash = _userSidHash,
            StateEpoch = current.StateEpoch + 1, ThemeId = current.ThemeId, ThemeVersion = current.ThemeVersion,
            Generation = current.Generation, ProfileId = current.ProfileId, ProfileRevision = current.ProfileRevision,
            PresetId = current.PresetId, ResolvedProfileDigest = current.ResolvedProfileDigest, Enabled = false,
            SafeMode = current.SafeMode, DisabledSurfaces = new(current.DisabledSurfaces), Bindings = new(current.Bindings),
            Degradations = new(current.Degradations), TransactionId = txId, AppliedAt = current.AppliedAt,
            LastHealthyAt = current.LastHealthyAt,
        };
    }
}

using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>uninstall 事务：停止工作进程、按需恢复基线、删除主题的活动/上一版本状态、档案与假包目录。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>卸载当前或上一版本主题，可按参数删除档案或恢复基线，返回卸载结果。</summary>
    /// <param name="p">卸载参数，包含是否删除档案与是否恢复基线。</param>
    /// <param name="ct">事务执行期间的取消令牌。</param>
    public Task<object> UninstallAsync(UninstallParams p, CancellationToken ct = default)
        => RunInGateAsync(() => UninstallCoreAsync(p));

    /// <summary>在写闸门内执行 uninstall 事务：写入前置快照、停止工作进程、清理状态与档案并提交。</summary>
    /// <param name="p">卸载参数。</param>
    private async Task<object> UninstallCoreAsync(UninstallParams p)
    {
        var oldActive = _active;
        var oldPrevious = _previous;
        var themeId = oldActive?.ThemeId ?? oldPrevious?.Active.ThemeId
            ?? throw Fail(ErrorCodes.ApplyValidationFailed, "no active or previous theme to uninstall", "validate");
        var theme = S0Themes.FindByThemeId(themeId);
        var generation = oldActive?.ThemeId == themeId ? oldActive?.Generation : oldPrevious?.Active.Generation;
        var txId = Ids.NewTxId();
        var journal = NewJournal(txId, TxKinds.Uninstall, new TransactionTarget { Generation = generation, ThemeId = themeId, ThemeVersion = theme?.ThemeVersion, ProfileId = "default", RemoveProfile = p.RemoveProfile, RestoreMode = p.RestoreBaseline ? "restore-baseline" : "disable" });
        _store.WriteJournal(journal);
        _store.Log.Write("tx.started", new { kind = journal.Kind, themeId, removeProfile = p.RemoveProfile, restoreBaseline = p.RestoreBaseline }, txId);
        var preExternals = CapturePreExternal(txId);
        journal.PreRef = _store.PreRef(txId);
        var pre = BuildPre(txId, TxKinds.Uninstall, preExternals);
        pre.TargetThemeId = themeId;
        pre.TargetProfileBefore = _store.LoadProfile(themeId, "default");
        _store.WritePre(pre);
        UpdateJournal(journal, TxStates.Preparing);

        await StopAllLiveWorkersAsync();
        if (p.RestoreBaseline) RestoreUninstallBaseline(txId);
        var removedActive = RemoveUninstalledActive(themeId);
        var removedPrevious = RemoveUninstalledPrevious(themeId);
        var (retained, reason) = RemoveUninstalledProfile(themeId, p.RemoveProfile);
        DeleteUninstalledPack(generation);
        journal.Result = new TransactionResult
        {
            Generation = null, StateEpoch = null, ProfileRevision = null, RemovedGeneration = generation,
            ProfileRetained = retained, ProfileRetentionReason = reason, UninstallComplete = true,
        };
        UpdateJournal(journal, TxStates.Committed);
        _store.Log.Write("state.uninstalled", new { themeId, generation, removedActive, removedPrevious, profileRetained = retained, profileRetentionReason = reason, baselineRetained = _store.LoadBaseline() != null }, txId);
        return new { txId, uninstalled = true, themeId, generation, removedActive, removedPrevious, profileRetained = retained, profileRetentionReason = reason, baselineRetained = _store.LoadBaseline() != null };
    }

    /// <summary>卸载时按需把外部状态恢复为基线，并记录基线恢复日志。</summary>
    /// <param name="txId">事务 ID。</param>
    private void RestoreUninstallBaseline(string txId)
    {
        var b = _baseline ?? _store.LoadBaseline() ?? throw Fail(ErrorCodes.StateBaselineMissing, "baseline missing", "validate");
        _store.RestoreExternalSnapshots(b.ExternalSnapshots);
        _store.Log.Write("uninstall.baseline.restored", new { baselineId = b.BaselineId }, txId);
    }

    /// <summary>删除属于被卸载主题的活动状态，并返回是否实际删除。</summary>
    /// <param name="themeId">被卸载的主题 ID。</param>
    private bool RemoveUninstalledActive(string themeId)
    {
        if (_active == null || _active.ThemeId != themeId) return false;
        _store.DeleteActive();
        _active = null;
        return true;
    }

    /// <summary>删除属于被卸载主题的上一版本状态，并返回是否实际删除。</summary>
    /// <param name="themeId">被卸载的主题 ID。</param>
    private bool RemoveUninstalledPrevious(string themeId)
    {
        if (_previous == null || _previous.Active.ThemeId != themeId) return false;
        _store.DeletePrevious();
        _previous = null;
        return true;
    }

    /// <summary>按 removeProfile 参数决定是否删除主题档案，返回档案是否保留及保留原因。</summary>
    /// <param name="themeId">被卸载的主题 ID。</param>
    /// <param name="removeProfile">是否请求删除档案。</param>
    private (bool retained, string? reason) RemoveUninstalledProfile(string themeId, bool removeProfile)
    {
        var profilePath = _store.ProfilePath(themeId, "default");
        var profileExists = File.Exists(profilePath);
        bool retained;
        string? reason = null;
        if (!profileExists) { retained = false; }
        else if (!removeProfile) { retained = true; reason = "removeProfile-false"; }
        else
        {
            // S0 每个 themeId 只有一个包；清除该主题的 Active/Previous 后不存在其他世代。
            retained = false;
        }
        if (!retained && profileExists) _store.DeleteProfile(themeId, "default");
        return (retained, reason);
    }

    /// <summary>尽力删除被卸载世代对应的假包目录；世代为空或摘要格式不合法时跳过。</summary>
    /// <param name="generation">被卸载主题的世代标识，可为空。</param>
    private void DeleteUninstalledPack(string? generation)
    {
        if (generation == null) return;
        if (GenerationHex(generation).Length != 64) return;
        var dir = PackDirectory(generation);
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
    }
}

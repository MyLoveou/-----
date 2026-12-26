using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>profile.apply 提交阶段：写入新档案、更新活动状态与绑定摘要并记录提交结果。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>提交 profile.apply：落盘新档案与活动状态、更新目标表面绑定摘要、完成操作记录并返回结果。</summary>
    /// <param name="theme">活动主题。</param>
    /// <param name="oldActive">变更前的活动状态。</param>
    /// <param name="newProfile">已写解析配置的新档案。</param>
    /// <param name="opId">操作 ID。</param>
    /// <param name="op">实时变更操作记录。</param>
    private object CommitProfileApply(S0Theme theme, ActiveState oldActive, Profile newProfile, string opId, LiveMutation op)
    {
        // 效果优先：所有增量成功后才写入 Profile，再写入 Active。
        newProfile.UpdatedAt = Time.NowIso();
        _store.SaveProfile(newProfile);
        var newBindings = BuildUpdatedBindings(oldActive, newProfile, op.Targets, theme);
        var newActive = BuildProfileAppliedActive(oldActive, newProfile, newBindings);
        _store.SaveActive(newActive);
        _active = newActive;
        CompleteCommittedOp(op, newActive);
        _store.Log.Write("op.committed", new { profileRevision = newActive.ProfileRevision, stateEpoch = newActive.StateEpoch, targets = op.Targets }, opId);
        return new { opId, committed = true, profileRevision = newActive.ProfileRevision, active = newActive, profile = newProfile };
    }

    /// <summary>基于旧绑定复制生成新绑定列表，并为本次目标表面重新计算配置摘要。</summary>
    /// <param name="oldActive">变更前的活动状态。</param>
    /// <param name="newProfile">变更后的档案。</param>
    /// <param name="targets">本次变更涉及的表面。</param>
    /// <param name="theme">活动主题。</param>
    private List<ResolvedBinding> BuildUpdatedBindings(ActiveState oldActive, Profile newProfile, List<string> targets, S0Theme theme)
    {
        return oldActive.Bindings.Select(b =>
        {
            var copy = new ResolvedBinding { Surface = b.Surface, RouteId = b.RouteId, ProviderId = b.ProviderId, ProviderVersion = b.ProviderVersion, CapabilityVersions = new(b.CapabilityVersions), ConfigDigest = b.ConfigDigest };
            if (targets.Contains(b.Surface)) copy.ConfigDigest = BindingsDigestFor(theme, b.Surface, newProfile);
            return copy;
        }).ToList();
    }

    /// <summary>根据旧活动状态与新档案构建应用增量后的活动状态：世代号加一、修订号与摘要更新。</summary>
    /// <param name="oldActive">变更前的活动状态。</param>
    /// <param name="newProfile">变更后的档案。</param>
    /// <param name="newBindings">更新摘要后的解析绑定。</param>
    private ActiveState BuildProfileAppliedActive(ActiveState oldActive, Profile newProfile, List<ResolvedBinding> newBindings) => new()
    {
        SessionId = oldActive.SessionId, UserSidHash = oldActive.UserSidHash, StateEpoch = oldActive.StateEpoch + 1,
        ThemeId = oldActive.ThemeId, ThemeVersion = oldActive.ThemeVersion, Generation = oldActive.Generation,
        ProfileId = newProfile.ProfileId, ProfileRevision = newProfile.Revision, PresetId = newProfile.PresetId,
        ResolvedProfileDigest = ResolvedProfileDigest(newProfile), Enabled = oldActive.Enabled, SafeMode = oldActive.SafeMode,
        DisabledSurfaces = new(oldActive.DisabledSurfaces), Bindings = newBindings, Degradations = new(oldActive.Degradations),
        TransactionId = oldActive.TransactionId, AppliedAt = oldActive.AppliedAt, LastHealthyAt = oldActive.LastHealthyAt,
    };

    /// <summary>把操作记录为已提交终态，写入结果（档案修订、状态世代与目标表面配置摘要）并落盘。</summary>
    /// <param name="op">实时变更操作记录。</param>
    /// <param name="newActive">提交后的活动状态。</param>
    private void CompleteCommittedOp(LiveMutation op, ActiveState newActive)
    {
        op.State = OpStates.Committed;
        op.UpdatedAt = Time.NowIso();
        op.CompletedAt = Time.NowIso();
        op.Result = TpJson.ToElement(new
        {
            profileWritten = true, profileRevision = newActive.ProfileRevision, stateEpoch = newActive.StateEpoch,
            configDigests = newActive.Bindings.Where(b => op.Targets.Contains(b.Surface)).ToDictionary(b => b.Surface, b => b.ConfigDigest),
        });
        _store.WriteOp(op);
    }
}

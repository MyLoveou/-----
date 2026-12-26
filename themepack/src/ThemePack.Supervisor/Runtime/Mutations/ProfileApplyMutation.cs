using System.Text.Json;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>profile.apply 实时变更：校验档案修改、写入操作快照并驱动增量应用与提交。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>对活动主题档案执行实时增量修改，串行执行 profile.apply 操作并返回提交结果。</summary>
    /// <param name="p">档案修改参数，包含期望修订号与选项变更列表。</param>
    /// <param name="ct">增量应用期间的取消令牌。</param>
    public Task<object> ProfileApplyAsync(ProfileApplyParams p, CancellationToken ct = default)
        => RunInGateAsync(() => ProfileApplyCoreAsync(p, ct));

    /// <summary>在写闸门内执行 profile.apply：校验修订与选项、建立操作快照、应用增量、提交或回退。</summary>
    /// <param name="p">档案修改参数。</param>
    /// <param name="ct">增量应用期间的取消令牌。</param>
    private async Task<object> ProfileApplyCoreAsync(ProfileApplyParams p, CancellationToken ct)
    {
        var active = _active;
        if (active == null || !active.Enabled) throw Fail(ErrorCodes.ApplyDisabled, "theme is not active/enabled", "apply");
        if (p.Changes.Count == 0) throw Fail(ErrorCodes.ProfileInvalid, "profile.apply requires at least one change", "apply");
        var profile = _store.LoadProfile(active.ThemeId, active.ProfileId)
            ?? throw Fail(ErrorCodes.ProfileInvalid, "profile does not exist", "apply");
        if (profile.Revision != p.ExpectedRevision)
            throw Fail(ErrorCodes.ProfileRevisionConflict, $"expected revision {p.ExpectedRevision}, actual {profile.Revision}", "apply", retryable: true);
        var theme = S0Themes.FindByThemeId(active.ThemeId) ?? throw Fail(ErrorCodes.ApplyValidationFailed, "theme not in S0 catalog", "apply");

        var bySurface = new Dictionary<string, List<(S0OptionSpec spec, OptionChange change)>>();
        var newProfile = BuildProfilePreview(profile, p, bySurface);
        var opId = Ids.NewOpId();
        var targets = bySurface.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
        var op = BeginProfileApplyOp(opId, p, profile, targets);
        var applied = new List<(string surface, string oldDigest, string oldPath)>();
        try
        {
            await ApplyProfileDeltasAsync(theme, active, profile, newProfile, bySurface, targets, opId, applied, ct);
            AdvanceOp(op, OpStates.Verifying);
            return CommitProfileApply(theme, active, newProfile, opId, op);
        }
        catch (Exception ex)
        {
            var tpe = ex as ThemePackException ?? new ThemePackException(ErrorCodes.ProfileDeltaFailed, ex.Message, "apply");
            // 尽力把已应用的 worker 恢复到旧配置；此时 Profile/Active 尚未写入。
            await RevertProfileDeltasAsync(active, opId, applied, ct);
            FailProfileApplyOp(op, tpe, opId);
            throw tpe;
        }
    }

    /// <summary>校验选项变更是否合法并构建新档案预览，同时按表面分组变更并校验相关表面是否可用。</summary>
    /// <param name="profile">当前档案。</param>
    /// <param name="p">档案修改参数。</param>
    /// <param name="bySurface">输出：按表面分组的选项规格与变更列表。</param>
    private Profile BuildProfilePreview(Profile profile, ProfileApplyParams p, Dictionary<string, List<(S0OptionSpec spec, OptionChange change)>> bySurface)
    {
        var active = _active!;
        var newOverrides = new Dictionary<string, JsonElement>(profile.Overrides);
        foreach (var change in p.Changes)
        {
            var spec = S0Options.Find(change.OptionId) ?? throw Fail(ErrorCodes.ProfileOptionUnknown, $"unknown option: {change.OptionId}", "apply");
            S0Options.CoerceValue(change.OptionId, change.Value);
            if (!bySurface.TryGetValue(spec.Surface, out var list)) { list = new(); bySurface[spec.Surface] = list; }
            list.Add((spec, change));
            newOverrides[change.OptionId] = change.Value;
        }
        ValidateProfileApplySurfaces(active, bySurface);
        return new Profile
        {
            ThemeId = profile.ThemeId, ProfileId = profile.ProfileId, Revision = profile.Revision + 1,
            PresetId = profile.PresetId, Overrides = newOverrides,
            DisabledSurfaces = new(profile.DisabledSurfaces), UpdatedAt = Time.NowIso(),
        };
    }

    /// <summary>校验本次变更涉及的表面均未被禁用且仍处于活动绑定中。</summary>
    /// <param name="active">当前活动状态。</param>
    /// <param name="bySurface">按表面分组的变更。</param>
    private static void ValidateProfileApplySurfaces(ActiveState active, Dictionary<string, List<(S0OptionSpec spec, OptionChange change)>> bySurface)
    {
        foreach (var surface in bySurface.Keys)
        {
            if (active.DisabledSurfaces.Contains(surface))
                throw Fail(ErrorCodes.ApplyDisabled, $"surface is disabled: {surface}", "apply", surface);
            if (!active.Bindings.Any(b => b.Surface == surface))
                throw Fail(ErrorCodes.ApplyValidationFailed, $"surface not active: {surface}", "apply", surface);
        }
    }

    /// <summary>写入 profile.apply 的操作前置快照与初始操作记录，并推进到 Applying 状态。</summary>
    /// <param name="opId">操作 ID。</param>
    /// <param name="p">档案修改参数。</param>
    /// <param name="profile">变更前的档案。</param>
    /// <param name="targets">本次变更涉及的表面列表。</param>
    private LiveMutation BeginProfileApplyOp(string opId, ProfileApplyParams p, Profile profile, List<string> targets)
    {
        var oldActive = _active!;
        var pre = new LiveMutationPre
        {
            OpId = opId, Kind = OpKinds.ProfileApply, CapturedAt = Time.NowIso(), Profile = profile,
            Active = oldActive.ToSnapshot(),
            ConfigDigests = oldActive.Bindings.ToDictionary(b => b.Surface, b => b.ConfigDigest),
            Target = TpJson.ToElement(p),
        };
        _store.WriteOpPre(pre);
        var op = new LiveMutation
        {
            OpId = opId, Kind = OpKinds.ProfileApply, State = OpStates.Validating, SessionId = _options.SessionId,
            CorrelationId = opId, Trigger = "client", ExpectedRevision = p.ExpectedRevision,
            Targets = targets, Requested = TpJson.ToElement(p), PreSnapshotRef = _store.OpPreRef(opId),
            CreatedAt = Time.NowIso(), UpdatedAt = Time.NowIso(),
        };
        _store.WriteOp(op);
        _store.Log.Write("op.started", new { kind = op.Kind, targets = op.Targets, expectedRevision = p.ExpectedRevision }, opId);
        AdvanceOp(op, OpStates.Applying);
        return op;
    }

    /// <summary>推进实时变更操作到指定非终态并落盘，同时刷新更新时间。</summary>
    /// <param name="op">实时变更操作记录。</param>
    /// <param name="state">目标非终态。</param>
    private void AdvanceOp(LiveMutation op, string state)
    {
        op.State = state;
        op.UpdatedAt = Time.NowIso();
        _store.WriteOp(op);
    }

    /// <summary>把实时变更操作记录为已回滚终态，写入错误对象与完成时间并记录失败日志。</summary>
    /// <param name="op">实时变更操作记录。</param>
    /// <param name="tpe">导致失败的异常。</param>
    /// <param name="opId">操作 ID。</param>
    private void FailProfileApplyOp(LiveMutation op, ThemePackException tpe, string opId)
    {
        op.State = OpStates.RolledBack;
        op.Error = tpe.Error;
        op.UpdatedAt = Time.NowIso();
        op.CompletedAt = Time.NowIso();
        _store.WriteOp(op);
        _store.Log.Write("op.failed", new { code = tpe.Error.Code, message = tpe.Error.Message }, opId);
    }
}

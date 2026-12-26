using System.Text.Json;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>档案准备、当前档案读取、上一版本冻结与事务前置快照构建。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>加载目标主题已有档案；不存在时构造修订为 1 的默认档案，并通过 isNew 指示是否为新建。</summary>
    /// <param name="theme">目标主题。</param>
    /// <param name="isNew">输出：目标主题此前是否没有档案。</param>
    private Profile EnsureTargetProfile(S0Theme theme, out bool isNew)
    {
        var existing = _store.LoadProfile(theme.ThemeId);
        isNew = existing == null;
        return existing ?? new Profile
        {
            ThemeId = theme.ThemeId,
            ProfileId = "default",
            Revision = 1,
            PresetId = theme.PresetId,
            Overrides = new(),
            DisabledSurfaces = new(),
            UpdatedAt = Time.NowIso(),
        };
    }

    /// <summary>加载活动状态所引用的档案；没有活动状态时返回空。</summary>
    /// <param name="active">活动状态，可为空。</param>
    private Profile? CurrentProfile(ActiveState? active)
        => active == null ? null : _store.LoadProfile(active.ThemeId, active.ProfileId);

    /// <summary>把当前活动状态与档案冻结为上一版本快照，用于后续回滚与启动恢复。</summary>
    /// <param name="oldActive">被替换的旧活动状态。</param>
    /// <param name="oldProfile">旧活动状态对应的档案，可为空。</param>
    /// <param name="externalSnapshots">替换前捕获的外部状态快照。</param>
    /// <param name="replacedByTxId">执行替换的事务 ID。</param>
    /// <param name="themeAlias">主题别名（保留参数，仅用于调用语义对齐）。</param>
    private PreviousState FreezePrevious(ActiveState oldActive, Profile? oldProfile, List<ExternalSnapshot> externalSnapshots, string replacedByTxId, string themeAlias)
    {
        var p = oldProfile ?? new Profile
        {
            ThemeId = oldActive.ThemeId,
            ProfileId = oldActive.ProfileId,
            Revision = oldActive.ProfileRevision,
            PresetId = oldActive.PresetId,
            Overrides = new(),
            DisabledSurfaces = new(oldActive.DisabledSurfaces),
        };
        return new PreviousState
        {
            CapturedAt = Time.NowIso(),
            StateEpoch = oldActive.StateEpoch,
            ReplacedByTransactionId = replacedByTxId,
            Active = oldActive.ToSnapshot(),
            ProfileSnapshot = new ProfileSnapshot
            {
                ProfileId = p.ProfileId,
                Revision = p.Revision,
                PresetId = p.PresetId,
                Overrides = new Dictionary<string, JsonElement>(p.Overrides),
                DisabledSurfaces = new List<string>(p.DisabledSurfaces),
            },
            ExternalSnapshots = externalSnapshots,
        };
    }

    /// <summary>构建事务前置快照，记录当前活动状态、上一版本、档案、外部快照与配置摘要。</summary>
    /// <param name="txId">事务 ID。</param>
    /// <param name="kind">事务类型。</param>
    /// <param name="preExternals">事务前捕获的外部状态快照。</param>
    private TransactionPre BuildPre(string txId, string kind, List<ExternalSnapshot> preExternals)
    {
        var pre = new TransactionPre
        {
            TxId = txId,
            Kind = kind,
            SessionId = _options.SessionId,
            CapturedAt = Time.NowIso(),
            Active = _active,
            Previous = _previous,
            Profile = CurrentProfile(_active),
            ExternalSnapshots = preExternals,
            ConfigDigests = _active?.Bindings.ToDictionary(b => b.Surface, b => b.ConfigDigest) ?? new(),
        };
        if (_active != null) pre.Active = _active;
        return pre;
    }
}

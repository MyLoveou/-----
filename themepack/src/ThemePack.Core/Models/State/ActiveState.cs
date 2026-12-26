namespace ThemePack.Core;

/// <summary>当前生效的主题运行状态（Active），是控制面的唯一“当前承诺”，只在事务或 LiveMutation 成功提交时替换。</summary>
public sealed class ActiveState
{
    /// <summary>Active 状态文件格式版本，当前为 1。</summary>
    public int StateFormatVersion { get; set; } = 1;

    /// <summary>状态文件类型常量，固定为 "active"。</summary>
    public string Kind { get; set; } = "active";

    /// <summary>所属用户登录会话的十进制编号。</summary>
    public string SessionId { get; set; } = "1";

    /// <summary>当前用户 SID 的哈希，用于隔离其他用户的运行状态。</summary>
    public string UserSidHash { get; set; } = "";

    /// <summary>激活状态的单调递增纪元，每次成功替换 Active 加 1，并作为 CAS 依据。</summary>
    public int StateEpoch { get; set; }

    /// <summary>当前生效主题的标识。</summary>
    public string ThemeId { get; set; } = "";

    /// <summary>当前生效主题的 SemVer 版本。</summary>
    public string ThemeVersion { get; set; } = "";

    /// <summary>当前生效主题包 generation 的内容哈希。</summary>
    public string Generation { get; set; } = "";

    /// <summary>当前生效 Profile 的标识。</summary>
    public string ProfileId { get; set; } = "default";

    /// <summary>当前生效 Profile 的修订号。</summary>
    public int ProfileRevision { get; set; }

    /// <summary>当前生效的预设标识。</summary>
    public string PresetId { get; set; } = "dark";

    /// <summary>Profile 有效值的规范化摘要；只覆盖 Profile 值，不含绑定与配置摘要。</summary>
    public string ResolvedProfileDigest { get; set; } = "";

    /// <summary>当前主题是否处于启用状态；仅 disable 事务会将其置为 false。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>是否处于安全模式；安全模式下不启动动态层。</summary>
    public bool SafeMode { get; set; }

    /// <summary>用户停用的表面标识列表，与 Profile 的有效停用集合一致。</summary>
    public List<string> DisabledSurfaces { get; set; } = new();

    /// <summary>各表面解析并物化后的 provider 路由绑定列表。</summary>
    public List<ResolvedBinding> Bindings { get; set; } = new();

    /// <summary>当前存在的降级记录列表，可与绑定并存，但与用户停用分开维护。</summary>
    public List<Degradation> Degradations { get; set; } = new();

    /// <summary>最近一次以 ApplyTransaction 写入或替换 Active 的事务标识；LiveMutation 不修改该值。</summary>
    public string TransactionId { get; set; } = "";

    /// <summary>当前 Active 作为新当前被提交的 UTC 时间（ISO-8601）。</summary>
    public string AppliedAt { get; set; } = Time.NowIso();

    /// <summary>最近一次整主题健康检查通过并提交的 UTC 时间（ISO-8601）；无记录时为空。</summary>
    public string? LastHealthyAt { get; set; }

    /// <summary>将当前状态投影为 ActiveSnapshot 冻结快照，集合做浅拷贝以避免后续修改相互影响。</summary>
    /// <returns>与当前 Active 内容一致的冻结快照。</returns>
    public ActiveSnapshot ToSnapshot() => new()
    {
        SessionId = SessionId,
        UserSidHash = UserSidHash,
        StateEpoch = StateEpoch,
        ThemeId = ThemeId,
        ThemeVersion = ThemeVersion,
        Generation = Generation,
        ProfileId = ProfileId,
        ProfileRevision = ProfileRevision,
        PresetId = PresetId,
        ResolvedProfileDigest = ResolvedProfileDigest,
        Enabled = Enabled,
        SafeMode = SafeMode,
        DisabledSurfaces = [.. DisabledSurfaces],
        Bindings = [.. Bindings],
        Degradations = [.. Degradations],
        TransactionId = TransactionId,
        AppliedAt = AppliedAt,
        LastHealthyAt = LastHealthyAt,
    };

    /// <summary>从冻结快照还原 ActiveState，集合做浅拷贝以避免与快照共享可变列表。</summary>
    /// <param name="s">要还原的 Active 冻结快照。</param>
    /// <param name="lastHealthyAt">可选的最近健康时间覆盖值；为空时沿用快照中的值。</param>
    /// <returns>还原后的 ActiveState 实例。</returns>
    public static ActiveState FromSnapshot(ActiveSnapshot s, string? lastHealthyAt = null) => new()
    {
        SessionId = s.SessionId,
        UserSidHash = s.UserSidHash,
        StateEpoch = s.StateEpoch,
        ThemeId = s.ThemeId,
        ThemeVersion = s.ThemeVersion,
        Generation = s.Generation,
        ProfileId = s.ProfileId,
        ProfileRevision = s.ProfileRevision,
        PresetId = s.PresetId,
        ResolvedProfileDigest = s.ResolvedProfileDigest,
        Enabled = s.Enabled,
        SafeMode = s.SafeMode,
        DisabledSurfaces = [.. s.DisabledSurfaces],
        Bindings = [.. s.Bindings],
        Degradations = [.. s.Degradations],
        TransactionId = s.TransactionId,
        AppliedAt = s.AppliedAt,
        LastHealthyAt = lastHealthyAt ?? s.LastHealthyAt,
    };
}

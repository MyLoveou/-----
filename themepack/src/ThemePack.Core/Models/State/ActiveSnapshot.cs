namespace ThemePack.Core;

/// <summary>ActiveState 去除格式版本与类型标记后的冻结快照，用于 PreviousState 与操作前快照。</summary>
public sealed class ActiveSnapshot
{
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

    /// <summary>当前主题是否处于启用状态；停用后仍保留该快照。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>是否处于安全模式；安全模式下不启动动态层。</summary>
    public bool SafeMode { get; set; }

    /// <summary>用户停用的表面标识列表。</summary>
    public List<string> DisabledSurfaces { get; set; } = new();

    /// <summary>各表面解析并物化后的 provider 路由绑定列表。</summary>
    public List<ResolvedBinding> Bindings { get; set; } = new();

    /// <summary>当前存在的降级记录列表。</summary>
    public List<Degradation> Degradations { get; set; } = new();

    /// <summary>最近一次以 ApplyTransaction 写入或替换 Active 的事务标识。</summary>
    public string TransactionId { get; set; } = "";

    /// <summary>当前 Active 作为新当前被提交的 UTC 时间（ISO-8601）。</summary>
    public string AppliedAt { get; set; } = Time.NowIso();

    /// <summary>最近一次整主题健康检查通过并提交的 UTC 时间（ISO-8601）；无记录时为空。</summary>
    public string? LastHealthyAt { get; set; }
}

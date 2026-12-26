namespace ThemePack.Core;

/// <summary>事务开始前捕获的只读恢复点（pre），记录旧状态与外部快照；只写一次，供补偿与启动恢复使用。</summary>
public sealed class TransactionPre
{
    /// <summary>事务 pre 文件的格式版本，当前为 1。</summary>
    public int TxFormatVersion { get; set; } = 1;

    /// <summary>所属事务的标识。</summary>
    public string TxId { get; set; } = "";

    /// <summary>所属事务的类型，取值为 TxKinds 常量之一。</summary>
    public string Kind { get; set; } = "";

    /// <summary>所属事务的用户会话编号。</summary>
    public string SessionId { get; set; } = "1";

    /// <summary>捕获恢复点的 UTC 时间（ISO-8601），在基线落盘之后、任何外部写入之前。</summary>
    public string CapturedAt { get; set; } = Time.NowIso();

    /// <summary>事务开始前的旧 Active 完整状态；首次应用时为空。</summary>
    public ActiveState? Active { get; set; }

    /// <summary>事务开始前的旧 Previous 状态；无 Previous 时为空。</summary>
    public PreviousState? Previous { get; set; }

    /// <summary>事务开始前的旧 Profile 完整值；尚无 Profile 时为空。</summary>
    public Profile? Profile { get; set; }

    /// <summary>捕获时点持有的受管外部状态快照引用列表。</summary>
    public List<ExternalSnapshot> ExternalSnapshots { get; set; } = new();

    /// <summary>旧 Active 各表面绑定的配置摘要映射（表面标识 → configDigest）。</summary>
    public Dictionary<string, string> ConfigDigests { get; set; } = new();

    /// <summary>随事务冻结的“允许部分恢复”授权，默认 false。</summary>
    public bool AllowPartial { get; set; }

    /// <summary>随事务冻结的“允许覆盖外部状态”授权，默认 false。</summary>
    public bool AllowOverwriteExternal { get; set; }

    /// <summary>事务目标主题的标识；为空表示不针对特定主题。</summary>
    public string? TargetThemeId { get; set; }

    /// <summary>事务开始前目标主题的 Profile 旧值，用于恢复被新主题覆盖的 Profile。</summary>
    public Profile? TargetProfileBefore { get; set; }
}

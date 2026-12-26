namespace ThemePack.Core;

/// <summary>上一份健康 Active 的冻结状态（“上一主题”），供显式回滚或恢复回滚使用；只保留最近一个。</summary>
public sealed class PreviousState
{
    /// <summary>Previous 状态文件格式版本，当前为 1。</summary>
    public int StateFormatVersion { get; set; } = 1;

    /// <summary>状态文件类型常量，固定为 "previous"。</summary>
    public string Kind { get; set; } = "previous";

    /// <summary>冻结旧 Active 的 UTC 时间（ISO-8601），即取代事务的提交时刻。</summary>
    public string CapturedAt { get; set; } = Time.NowIso();

    /// <summary>冻结的旧 Active 的 state epoch，必须与所冻结 Active 的值一致。</summary>
    public int StateEpoch { get; set; }

    /// <summary>触发本次冻结的事务标识（apply 或 rollback）。</summary>
    public string ReplacedByTransactionId { get; set; } = "";

    /// <summary>旧 Active 的完整冻结快照（不含 stateFormatVersion 与 kind 字段）。</summary>
    public ActiveSnapshot Active { get; set; } = new();

    /// <summary>冻结时旧 Active 对应当前有效 Profile 的完整快照，回滚时据此以新修订号写回。</summary>
    public ProfileSnapshot ProfileSnapshot { get; set; } = new();

    /// <summary>旧 Active 所持受管外部状态的快照引用列表。</summary>
    public List<ExternalSnapshot> ExternalSnapshots { get; set; } = new();
}

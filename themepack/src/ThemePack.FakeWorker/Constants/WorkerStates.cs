namespace ThemePack.FakeWorker;

/// <summary>状态机使用的状态字面常量；与协议 <c>state</c> 事件和 health 语义一致。</summary>
internal static class WorkerStates
{
    /// <summary>未 prepare 或 rollback(restore:null) 后的空闲状态。</summary>
    public const string Idle = "Idle";

    /// <summary>prepare 成功后的就绪状态。</summary>
    public const string Ready = "Ready";

    /// <summary>commit 成功或 rollback(restore) 后的生效状态。</summary>
    public const string Active = "Active";

    /// <summary>覆盖式暂停原因集合非空时的状态。</summary>
    public const string Paused = "Paused";
}

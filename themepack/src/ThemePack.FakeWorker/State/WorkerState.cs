namespace ThemePack.FakeWorker;

/// <summary>
/// fake worker 的内存状态机：prepared/active 代快照、覆盖式暂停原因集合与状态字面。
/// 写操作只在状态队列的 stateGate 内发生；health 等读取可能并发，故快照引用与状态字面为 volatile。
/// </summary>
internal sealed class WorkerState
{
    /// <summary>已 prepare 的待提交代快照；未 prepare 时为 null。</summary>
    private volatile GenerationSnapshot? _prepared;

    /// <summary>已 commit 生效的代快照；未 commit 或已清除时为 null。</summary>
    private volatile GenerationSnapshot? _active;

    /// <summary>覆盖式暂停原因集合（ordinal 去重）；只在状态队列内替换。</summary>
    private readonly HashSet<string> _pausedReasons = new(StringComparer.Ordinal);

    /// <summary>当前状态字面（Idle/Ready/Active/Paused）。</summary>
    private volatile string _state = WorkerStates.Idle;

    /// <summary>当前状态字面（Idle/Ready/Active/Paused）。</summary>
    public string Label => _state;

    /// <summary>当前生效代：active 优先，否则 prepared；都没有时为 null。</summary>
    public GenerationSnapshot? Current => _active ?? _prepared;

    /// <summary>已 prepare 的待提交快照；未 prepare 时为 null。</summary>
    public GenerationSnapshot? Prepared => _prepared;

    /// <summary>记录 prepare 成功：prepared 替换为快照并把状态字面置为 Ready。</summary>
    /// <param name="snapshot">本次 prepare 生成的新代快照。</param>
    public void MarkPrepared(GenerationSnapshot snapshot)
    {
        _prepared = snapshot;
        _state = WorkerStates.Ready;
    }

    /// <summary>记录 commit 成功：以 prepared 的克隆作为 active，并把状态字面置为 Active。</summary>
    /// <param name="prepared">已校验通过的 prepared 快照。</param>
    public void MarkCommitted(GenerationSnapshot prepared)
    {
        _active = prepared.Clone();
        _state = WorkerStates.Active;
    }

    /// <summary>记录 rollback(restore) 成功：active/prepared 同时指向恢复快照，状态置为 Active。</summary>
    /// <param name="snapshot">由 restore 快照重建的代快照。</param>
    public void MarkRestored(GenerationSnapshot snapshot)
    {
        _active = snapshot;
        _prepared = snapshot.Clone();
        _state = WorkerStates.Active;
    }

    /// <summary>记录 rollback(restore:null) 成功：清空 prepared/active，状态置为 Idle。</summary>
    public void MarkCleared()
    {
        _active = null;
        _prepared = null;
        _state = WorkerStates.Idle;
    }

    /// <summary>把与当前代 generation 匹配的 active/prepared 快照的 ConfigDigest 更新为新摘要。</summary>
    /// <param name="generation">当前生效代的 generation。</param>
    /// <param name="newDigest">applyDelta 记录的新 configDigest。</param>
    public void UpdateDigest(string generation, string newDigest)
    {
        if (_active is not null && string.Equals(_active.Generation, generation, StringComparison.Ordinal))
        {
            _active.ConfigDigest = newDigest;
        }
        if (_prepared is not null && string.Equals(_prepared.Generation, generation, StringComparison.Ordinal))
        {
            _prepared.ConfigDigest = newDigest;
        }
    }

    /// <summary>
    /// 用 incoming 集合覆盖式替换暂停原因，并按原因集合推导状态字面：
    /// 非空 → Paused；为空 → active 存在则 Active，prepared 存在则 Ready，否则 Idle。
    /// </summary>
    /// <param name="reasons">去重后的新原因集合（pause 与 resume 都直接覆盖）。</param>
    public void ReplacePausedReasons(IReadOnlyCollection<string> reasons)
    {
        _pausedReasons.Clear();
        foreach (var reason in reasons) _pausedReasons.Add(reason);

        var baseState = _active is not null
            ? WorkerStates.Active
            : (_prepared is not null ? WorkerStates.Ready : WorkerStates.Idle);
        _state = _pausedReasons.Count > 0 ? WorkerStates.Paused : baseState;
    }

    /// <summary>返回当前暂停原因的副本，按 ordinal 升序排序（用于响应 effectiveReasons）。</summary>
    public List<string> GetEffectiveReasons()
        => _pausedReasons.OrderBy(r => r, StringComparer.Ordinal).ToList();
}

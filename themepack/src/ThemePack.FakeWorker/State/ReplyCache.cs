namespace ThemePack.FakeWorker;

/// <summary>6 个状态变更方法的已完成终态回复缓存（最近 128 个 messageId），用于重复 messageId 重放。</summary>
internal sealed class ReplyCache
{
    /// <summary>最多缓存的终态回复条数；超过后按 FIFO 淘汰最旧 messageId。</summary>
    private const int Capacity = 128;

    /// <summary>messageId → 终态回复的映射。</summary>
    private readonly Dictionary<string, WorkerReply> _replies = new(StringComparer.Ordinal);

    /// <summary>按写入顺序记录 messageId，用于淘汰最旧项。</summary>
    private readonly Queue<string> _order = new();

    /// <summary>尝试取出已缓存终态回复。</summary>
    /// <param name="messageId">重复请求的 messageId。</param>
    /// <param name="reply">命中时的缓存回复。</param>
    /// <returns>命中缓存时为 true。</returns>
    public bool TryGet(string messageId, out WorkerReply reply)
    {
        if (_replies.TryGetValue(messageId, out var cached))
        {
            reply = cached;
            return true;
        }
        reply = null!;
        return false;
    }

    /// <summary>缓存一条已完成终态回复；空 messageId 或已存在时不覆盖、不重复入队。</summary>
    /// <param name="messageId">请求的 messageId。</param>
    /// <param name="reply">已发送的终态回复。</param>
    public void Remember(string? messageId, WorkerReply reply)
    {
        if (string.IsNullOrEmpty(messageId)) return;
        if (_replies.ContainsKey(messageId)) return;
        _replies[messageId] = reply;
        _order.Enqueue(messageId);
        while (_order.Count > Capacity)
        {
            var evicted = _order.Dequeue();
            _replies.Remove(evicted);
        }
    }
}

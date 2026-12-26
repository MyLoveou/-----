using System.Text.Json;

namespace ThemePack.Core;

/// <summary>LiveMutation 开始前的只读恢复点，记录旧的 Profile、Active 与配置摘要，用于失败回滚和启动恢复。</summary>
public sealed class LiveMutationPre
{
    /// <summary>操作 pre 文件的格式版本，当前为 1。</summary>
    public int OpFormatVersion { get; set; } = 1;

    /// <summary>所属操作的标识。</summary>
    public string OpId { get; set; } = "";

    /// <summary>所属操作的类型，取值为 OpKinds 常量之一。</summary>
    public string Kind { get; set; } = "";

    /// <summary>捕获恢复点的 UTC 时间（ISO-8601）。</summary>
    public string CapturedAt { get; set; } = Time.NowIso();

    /// <summary>操作前的旧 Profile 完整值；尚无 Profile 时为空。</summary>
    public Profile? Profile { get; set; }

    /// <summary>操作前的旧 Active 相关状态快照；无 Active 时为空。</summary>
    public ActiveSnapshot? Active { get; set; }

    /// <summary>操作前各表面的配置摘要映射（表面标识 → configDigest）。</summary>
    public Dictionary<string, string> ConfigDigests { get; set; } = new();

    /// <summary>本次操作的目标值，仅用于校验与崩溃对账，不会被重放。</summary>
    public JsonElement? Target { get; set; }
}

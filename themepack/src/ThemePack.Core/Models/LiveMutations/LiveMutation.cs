using System.Text.Json;

namespace ThemePack.Core;

/// <summary>运行期轻量变更操作（LiveMutation）日志；不开启 ApplyTransaction、不切换 generation，用于 profile.apply 与 surface.* 操作。</summary>
public sealed class LiveMutation
{
    /// <summary>操作日志与 pre 文件的格式版本，当前为 1。</summary>
    public int OpFormatVersion { get; set; } = 1;

    /// <summary>操作唯一标识（op- 前缀的 ULID），同时作为相关文件的主干名。</summary>
    public string OpId { get; set; } = "";

    /// <summary>操作类型，取值为 OpKinds 常量之一。</summary>
    public string Kind { get; set; } = "";

    /// <summary>操作当前状态，取值为 OpStates 常量之一。</summary>
    public string State { get; set; } = OpStates.Validating;

    /// <summary>操作所属用户会话的十进制编号。</summary>
    public string SessionId { get; set; } = "1";

    /// <summary>关联标识，约定与 OpId 相同。</summary>
    public string CorrelationId { get; set; } = "";

    /// <summary>操作触发来源（client、health 或 startup）。</summary>
    public string Trigger { get; set; } = "client";

    /// <summary>profile.apply 期望的 Profile 当前修订号，用于 CAS 校验；不适用时为空。</summary>
    public int? ExpectedRevision { get; set; }

    /// <summary>本次操作影响的表面标识列表。</summary>
    public List<string> Targets { get; set; } = new();

    /// <summary>按操作类型规范化后的请求内容。</summary>
    public JsonElement? Requested { get; set; }

    /// <summary>操作前快照文件的相对路径（state/ops 目录下，以 opId 命名）。</summary>
    public string PreSnapshotRef { get; set; } = "";

    /// <summary>操作成功或终态的结果摘要。</summary>
    public JsonElement? Result { get; set; }

    /// <summary>操作失败时的结构化错误对象；成功提交时为空。</summary>
    public ErrorObject? Error { get; set; }

    /// <summary>操作创建时的 UTC 时间（ISO-8601）。</summary>
    public string CreatedAt { get; set; } = Time.NowIso();

    /// <summary>操作最近一次写入的 UTC 时间（ISO-8601）。</summary>
    public string UpdatedAt { get; set; } = Time.NowIso();

    /// <summary>操作进入终态的 UTC 时间（ISO-8601）；尚未完成时为空。</summary>
    public string? CompletedAt { get; set; }

    /// <summary>该操作是否由启动恢复流程收敛到终态。</summary>
    public bool Recovered { get; set; }

    /// <summary>启动恢复流程收敛该操作的 UTC 时间（ISO-8601）；未被恢复时为空。</summary>
    public string? RecoveredAt { get; set; }
}

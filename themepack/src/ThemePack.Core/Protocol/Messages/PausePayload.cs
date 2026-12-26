namespace ThemePack.Core;

/// <summary>pause 与 resume 请求负载，以覆盖式完整原因集合表达当前应暂停的全部原因。</summary>
public sealed class PausePayload
{
    /// <summary>当前生效的暂停原因集合（如 fullscreen:monitor-1、session-locked、energy-saver）。</summary>
    public List<string> Reasons { get; set; } = new();
}

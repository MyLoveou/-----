using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>describe 成功响应的 payload：fake worker 的固定能力声明。</summary>
internal sealed class DescribePayload
{
    /// <summary>Provider 标识（来自 THEMEPACK_WORKER_PROVIDER_ID）。</summary>
    public string ProviderId { get; set; } = "";

    /// <summary>Provider 版本（来自 THEMEPACK_WORKER_PROVIDER_VERSION）。</summary>
    public string ProviderVersion { get; set; } = "";

    /// <summary>节点名，fake worker 恒为 <c>fake</c>。</summary>
    public string Node { get; set; } = "fake";

    /// <summary>能力声明，固定为 <c>[{id:"fake.&lt;surface&gt;",version:"1.0.0"}]</c>。</summary>
    public List<WorkerCapability> Capabilities { get; set; } = new();

    /// <summary>声明的运行模式；按契约列出 <c>live</c> 与 <c>preview</c>。</summary>
    public List<string> Modes { get; set; } = new() { "live", "preview" };

    /// <summary>重载模式，固定为 <c>new-worker</c>。</summary>
    public string ReloadMode { get; set; } = "new-worker";

    /// <summary>支持的 apply 模式，固定为 <c>in-place</c> 与 <c>rebuild</c>。</summary>
    public List<string> ApplyModes { get; set; } = new() { "in-place", "rebuild" };

    /// <summary>是否支持布局编辑；fake 恒为 false。</summary>
    public bool LayoutEdit { get; set; }

    /// <summary>输出类别，固定为 <c>fake</c>。</summary>
    public List<string> Outputs { get; set; } = new() { "fake" };

    /// <summary>是否支持无障碍输出；fake 恒为 false。</summary>
    public bool A11y { get; set; }
}

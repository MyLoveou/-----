using System.Text.Json;

namespace ThemePack.S0Harness;

/// <summary>S0 harness 报告 JSON 的共享序列化配置；集中在此，ReportWriter 不再内联构造。</summary>
internal static class HarnessJson
{
    /// <summary>报告 JSON 序列化选项：缩进、camelCase 属性名与 UnsafeRelaxedJsonEscaping 编码。</summary>
    public static readonly JsonSerializerOptions ReportJson = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}

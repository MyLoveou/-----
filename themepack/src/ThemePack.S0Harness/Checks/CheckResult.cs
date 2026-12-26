namespace ThemePack.S0Harness;

/// <summary>单条检查结果；序列化后对应 report.json 的 checks 数组元素。</summary>
public sealed class CheckResult
{
    /// <summary>检查名称，与既有 harness 的 check 名称保持一致。</summary>
    public string Name { get; }

    /// <summary>检查是否通过。</summary>
    public bool Ok { get; }

    /// <summary>失败时附加的诊断信息；无附加信息时为 null。</summary>
    public object? Detail { get; }

    /// <summary>保存检查名称、通过标记与可选诊断详情。</summary>
    public CheckResult(string name, bool ok, object? detail)
    {
        Name = name;
        Ok = ok;
        Detail = detail;
    }
}

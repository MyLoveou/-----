using ThemePack.Core;

namespace ThemePack.S0.Tests;

/// <summary>构造 ProfileApplyParams 的公共工具，统一 ExpectedRevision 与单选项数值变更的写法。</summary>
public static class ProfileParams
{
    /// <summary>构造只包含一个数值选项变更的 ProfileApplyParams。</summary>
    public static ProfileApplyParams With(string optionId, double value, int expectedRevision) => new()
    {
        ExpectedRevision = expectedRevision,
        Changes = new() { new OptionChange { OptionId = optionId, Value = TestJson.Number(value) } },
    };
}

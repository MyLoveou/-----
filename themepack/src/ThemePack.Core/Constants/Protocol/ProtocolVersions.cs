namespace ThemePack.Core;

/// <summary>Supervisor 与 worker 之间线协议版本常量。S0 原型固定使用 1.0；新增版本时在此登记，不得在消息类中散落字面量。</summary>
public static class ProtocolVersions
{
    /// <summary>当前 S0 fake-worker / control 原型线协议主版本。</summary>
    public const string V1 = "1.0";
}

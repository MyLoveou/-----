namespace ThemePack.Core;

/// <summary>标识生成相关常量；集中定义后，Ids 与测试不再复制字面量。</summary>
public static class IdConstants
{
    /// <summary>生成 ULID 使用的 Crockford Base32 字母表（不含易混淆的 I、L、O、U）。</summary>
    public const string UlidAlphabet = "0123456789ABCDEFGHJKMNPQRSTUVWXYZ";
}

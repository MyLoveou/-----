namespace ThemePack.FakeWorker;

/// <summary>从配置文件读出的主题身份快照；只保存 themeId/themeVersion，不解释 options 或 pointer。</summary>
internal sealed class ConfigSnapshot
{
    /// <summary>创建主题身份快照。</summary>
    /// <param name="themeId">配置声明的主题 ID；缺失时为空字符串。</param>
    /// <param name="themeVersion">配置声明的主题版本；缺失时为空字符串。</param>
    public ConfigSnapshot(string themeId, string themeVersion)
    {
        ThemeId = themeId;
        ThemeVersion = themeVersion;
    }

    /// <summary>配置声明的主题 ID；缺失时为空字符串。</summary>
    public string ThemeId { get; }

    /// <summary>配置声明的主题版本；缺失时为空字符串。</summary>
    public string ThemeVersion { get; }
}

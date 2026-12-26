namespace ThemePack.Core;

/// <summary>素材引用项，指向 prepare 时需要加载的只读素材文件。</summary>
public sealed class AssetRefPayload
{
    /// <summary>素材引用标识（如内容哈希）。</summary>
    public string Ref { get; set; } = "";

    /// <summary>素材在主题包或解析目录内的相对路径。</summary>
    public string Path { get; set; } = "";
}

namespace ThemePack.FakeWorker;

/// <summary>集中封装环境变量读取与空值判断，避免业务代码散落 Environment 调用。</summary>
internal static class EnvReader
{
    /// <summary>读取环境变量原始值；未设置时返回 null。</summary>
    public static string? Get(string name) => Environment.GetEnvironmentVariable(name);

    /// <summary>读取必填环境变量；未设置时返回空字符串（调用前应已确认非空）。</summary>
    public static string Required(string name) => Environment.GetEnvironmentVariable(name) ?? "";

    /// <summary>判断值是否为 null、空串或纯空白。</summary>
    public static bool IsBlank(string? value) => string.IsNullOrWhiteSpace(value);

    /// <summary>读取环境变量，空字符串按未配置处理返回 null；纯空白值保留原样。</summary>
    public static string? GetNonEmpty(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrEmpty(value) ? null : value;
    }
}

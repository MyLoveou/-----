namespace ThemePack.Core;

/// <summary>UTC 时间工具，统一运行态时间的取值与格式。</summary>
public static class Time
{
    /// <summary>返回当前 UTC 时间，格式为 yyyy-MM-ddTHH:mm:ss.fffZ（毫秒精度）。</summary>
    /// <returns>当前 UTC 时间的 ISO-8601 字符串。</returns>
    public static string NowIso() => DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");

    /// <summary>返回当前 UTC 时间偏移。</summary>
    /// <returns>当前 UTC 时间的 DateTimeOffset。</returns>
    public static DateTimeOffset Now() => DateTimeOffset.UtcNow;
}

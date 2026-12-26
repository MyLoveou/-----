namespace ThemePack.FakeWorker;

/// <summary>日志脱敏器：把管道名与名称含敏感关键词的环境变量值替换为 <c>&lt;redacted&gt;</c>。</summary>
internal sealed class SecretRedactor
{
    /// <summary>按长度降序排列的敏感值，保证较长值先于其子串被替换。</summary>
    private readonly string[] _secrets;

    /// <summary>规范化敏感值列表：仅保留长度至少 3 的值，去重后按长度降序排列。</summary>
    /// <param name="secrets">候选敏感值（管道名与敏感环境变量值）。</param>
    public SecretRedactor(IEnumerable<string> secrets)
    {
        _secrets = secrets
            .Where(s => !string.IsNullOrEmpty(s) && s.Length >= 3)
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(s => s.Length)
            .ToArray();
    }

    /// <summary>对单段文本做脱敏；未命中任何敏感值时原样返回。</summary>
    /// <param name="text">待写入日志的文本。</param>
    /// <returns>脱敏后的文本。</returns>
    public string Redact(string text)
    {
        if (string.IsNullOrEmpty(text) || _secrets.Length == 0) return text;
        foreach (var secret in _secrets)
        {
            if (text.Contains(secret, StringComparison.Ordinal))
            {
                text = text.Replace(secret, "<redacted>", StringComparison.Ordinal);
            }
        }
        return text;
    }

    /// <summary>
    /// 从当前进程环境收集敏感值：管道名，加上名称含 TOKEN/NONCE/SECRET/PASSWORD/CREDENTIAL/AUTH
    /// 且值长度至少 3 的环境变量值。收集失败只保留管道名。
    /// </summary>
    /// <param name="pipe">Supervisor 预建的管道名。</param>
    /// <returns>用于脱敏的原始敏感值数组。</returns>
    public static string[] CollectFromEnvironment(string pipe)
    {
        var secrets = new List<string> { pipe };
        try
        {
            foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
            {
                var name = entry.Key as string ?? "";
                var value = entry.Value as string ?? "";
                if (value.Length < 3) continue;
                if (IsSecretName(name)) secrets.Add(value);
            }
        }
        catch
        {
            // Redaction is best-effort for extra env values; the pipe name is always covered.
        }
        return secrets.Where(s => !string.IsNullOrEmpty(s)).Distinct(StringComparer.Ordinal).ToArray();
    }

    /// <summary>判断环境变量名是否含敏感关键词（不区分大小写）。</summary>
    private static bool IsSecretName(string name)
        => name.Contains("TOKEN", StringComparison.OrdinalIgnoreCase)
           || name.Contains("NONCE", StringComparison.OrdinalIgnoreCase)
           || name.Contains("SECRET", StringComparison.OrdinalIgnoreCase)
           || name.Contains("PASSWORD", StringComparison.OrdinalIgnoreCase)
           || name.Contains("CREDENTIAL", StringComparison.OrdinalIgnoreCase)
           || name.Contains("AUTH", StringComparison.OrdinalIgnoreCase);
}

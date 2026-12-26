namespace ThemePack.S0Harness;

/// <summary>证据卫生：运行结束后把两个数据根中仍残留的控制令牌与管道文件覆盖为脱敏文本。</summary>
public static class EvidenceHygiene
{
    /// <summary>对每个数据根的 state/control.token、state/control.pipe 及其备份文件写入脱敏占位文本。</summary>
    public static void RedactScopeSecrets(IEnumerable<string> scopeRoots)
    {
        foreach (var scopeRoot in scopeRoots)
        {
            foreach (var relativePath in new[] { "state/control.token", "state/control.pipe" })
            {
                var path = Path.Combine(scopeRoot, relativePath);
                if (!File.Exists(path)) continue;
                File.WriteAllText(path, "<redacted>\n");
                var directory = Path.GetDirectoryName(path)!;
                foreach (var backup in Directory.GetFiles(directory, Path.GetFileName(path) + ".*.bak"))
                {
                    File.WriteAllText(backup, "<redacted>\n");
                }
            }
        }
    }
}

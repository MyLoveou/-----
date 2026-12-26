using System.Text.RegularExpressions;
using ThemePack.Core;

namespace ThemePack.FakeWorker;

/// <summary>从环境变量读取、校验并组装 <see cref="FakeWorkerOptions"/>；错误信息不泄露变量值。</summary>
internal static class FakeWorkerOptionsLoader
{
    /// <summary>安全 surface 标识正则：仅允许字母、数字、下划线和连字符，长度 1..64。</summary>
    private static readonly Regex SafeSurfacePattern = new("^[A-Za-z0-9_-]{1,64}$", RegexOptions.CultureInvariant);

    /// <summary>必填环境变量清单（字段名, 环境变量名），用于一次性报告所有缺失项。</summary>
    private static readonly (string Key, string EnvVar)[] RequiredVariables =
    {
        ("pipe", FakeWorkerEnv.Pipe),
        ("workerId", FakeWorkerEnv.WorkerId),
        ("bootId", FakeWorkerEnv.BootId),
        ("surface", FakeWorkerEnv.Surface),
        ("providerId", FakeWorkerEnv.ProviderId),
        ("providerVersion", FakeWorkerEnv.ProviderVersion),
        ("role", FakeWorkerEnv.Role),
        ("session", FakeWorkerEnv.SessionId),
        ("externalDir", FakeWorkerEnv.ExternalDir),
    };

    /// <summary>加载入口：先一次性检查所有必填变量，再读取并校验具体配置。</summary>
    /// <param name="options">加载成功时的配置；失败时为 null。</param>
    /// <param name="error">失败原因（只包含变量名与规则）。</param>
    /// <returns>配置完整且合法时为 true。</returns>
    public static bool TryLoad(out FakeWorkerOptions? options, out string error)
    {
        options = null;
        error = "";

        var missing = RequiredVariables
            .Where(r => EnvReader.IsBlank(EnvReader.Get(r.EnvVar)))
            .Select(r => r.EnvVar)
            .ToList();
        if (missing.Count > 0)
        {
            // Only variable NAMES are reported; values may contain the pipe name.
            error = "missing required environment variable(s): " + string.Join(", ", missing);
            return false;
        }
        return TryBuild(out options, out error);
    }

    /// <summary>读取所有必填值，完成 role/surface/路径校验后构造配置对象。</summary>
    private static bool TryBuild(out FakeWorkerOptions? options, out string error)
    {
        options = null;
        error = "";

        var pipe = EnvReader.Required(FakeWorkerEnv.Pipe);
        var workerId = EnvReader.Required(FakeWorkerEnv.WorkerId);
        var bootId = EnvReader.Required(FakeWorkerEnv.BootId);
        var surface = EnvReader.Required(FakeWorkerEnv.Surface);
        var providerId = EnvReader.Required(FakeWorkerEnv.ProviderId);
        var providerVersion = EnvReader.Required(FakeWorkerEnv.ProviderVersion);
        var role = EnvReader.Required(FakeWorkerEnv.Role);
        var sessionId = EnvReader.Required(FakeWorkerEnv.SessionId);
        var externalDirRaw = EnvReader.Required(FakeWorkerEnv.ExternalDir);

        if (!TryValidateRole(role, out error)) return false;
        if (!TryValidateSurface(surface, out error)) return false;
        if (!TryResolveExternalPaths(externalDirRaw, surface, out var externalDir, out var externalFile, out error)) return false;

        options = new FakeWorkerOptions
        {
            Pipe = pipe,
            WorkerId = workerId,
            BootId = bootId,
            Surface = surface,
            ProviderId = providerId,
            ProviderVersion = providerVersion,
            Role = role,
            SessionId = sessionId,
            ExternalDir = externalDir,
            ExternalFile = externalFile,
            Fault = EnvReader.GetNonEmpty(FakeWorkerEnv.Fault),
            LogPath = ResolveLogPath(EnvReader.Get(FakeWorkerEnv.LogPath)),
            Secrets = SecretRedactor.CollectFromEnvironment(pipe),
        };
        return true;
    }

    /// <summary>校验角色必须精确为 <c>live</c>；preview 在 S0 不实现。</summary>
    private static bool TryValidateRole(string role, out string error)
    {
        if (string.Equals(role, "live", StringComparison.Ordinal))
        {
            error = "";
            return true;
        }
        error = $"{FakeWorkerEnv.Role} must be 'live' for this S0 worker (preview is out of scope)";
        return false;
    }

    /// <summary>校验 surface 只能由安全字符组成，避免外部状态路径逃逸。</summary>
    private static bool TryValidateSurface(string surface, out string error)
    {
        if (SafeSurfacePattern.IsMatch(surface))
        {
            error = "";
            return true;
        }
        error = $"{FakeWorkerEnv.Surface} must be a safe surface identifier ([A-Za-z0-9_-], 1..64 chars)";
        return false;
    }

    /// <summary>解析外部状态目录并确认目标文件是目录的直接子文件（防路径逃逸）。</summary>
    private static bool TryResolveExternalPaths(string rawDir, string surface, out string externalDir, out string externalFile, out string error)
    {
        externalDir = "";
        externalFile = "";
        error = "";
        try
        {
            externalDir = Path.GetFullPath(rawDir);
            externalFile = Path.Combine(externalDir, surface + ".json");
            var relative = Path.GetRelativePath(externalDir, externalFile);
            if (Path.IsPathRooted(relative) || relative.StartsWith("..", StringComparison.Ordinal) || relative.Contains(Path.DirectorySeparatorChar))
            {
                error = $"{FakeWorkerEnv.ExternalDir} does not resolve to a safe external state location";
                return false;
            }
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or System.Security.SecurityException)
        {
            error = $"{FakeWorkerEnv.ExternalDir} is not a valid directory path";
            return false;
        }
    }

    /// <summary>解析日志路径；非法路径只打印变量名警告并禁用文件日志。</summary>
    private static string? ResolveLogPath(string? logRaw)
    {
        if (string.IsNullOrWhiteSpace(logRaw)) return null;
        try
        {
            return Path.GetFullPath(logRaw);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or System.Security.SecurityException)
        {
            Console.Error.WriteLine($"fake-worker: warning: {FakeWorkerEnv.LogPath} is not a valid path; file logging disabled");
            return null;
        }
    }
}

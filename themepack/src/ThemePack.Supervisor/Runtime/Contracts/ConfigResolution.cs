using System.Text.Json;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>主题配置解析：生成表面配置、规范摘要、解析绑定与工作进程计划。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>为指定主题、表面与档案生成解析配置并落盘，返回配置文件路径与摘要。</summary>
    /// <param name="theme">目标主题。</param>
    /// <param name="surface">表面名称。</param>
    /// <param name="profile">解析配置使用的档案。</param>
    private (string path, string digest) BuildConfig(S0Theme theme, string surface, Profile profile)
    {
        var options = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        double? fontSize = null;
        foreach (var spec in S0Options.All.Where(o => o.Surface == surface).OrderBy(o => o.OptionId, StringComparer.Ordinal))
        {
            object? value = S0Options.DefaultValue(spec.OptionId);
            if (profile.Overrides.TryGetValue(spec.OptionId, out var je))
                value = S0Options.CoerceValue(spec.OptionId, je);
            options[spec.OptionId] = value;
            if (spec.OptionId == S0OptionIds.WidgetsFontSize && value is double d) fontSize = d;
        }
        var config = new Dictionary<string, object?>
        {
            ["themeId"] = theme.ThemeId,
            ["themeVersion"] = theme.ThemeVersion,
            ["generation"] = theme.Generation,
            ["surface"] = surface,
            ["presetId"] = profile.PresetId,
            ["options"] = options,
            ["typography"] = new Dictionary<string, object?> { ["fontSize"] = fontSize ?? 14 },
        };
        var json = TpJson.Serialize(config, indented: false);
        var digest = TpJson.Sha256Prefixed(json);
        var path = ResolvedConfigPath(digest);
        if (!File.Exists(path)) AtomicFile.WriteAllText(path, TpJson.Serialize(config, indented: true));
        return (path, digest);
    }

    /// <summary>计算档案的规范摘要：按名称排序覆盖项与禁用表面后计算 sha256。</summary>
    /// <param name="profile">需要计算摘要的档案。</param>
    private static string ResolvedProfileDigest(Profile profile)
    {
        var sorted = new SortedDictionary<string, JsonElement>(profile.Overrides, StringComparer.Ordinal);
        var canon = new
        {
            profileId = profile.ProfileId,
            revision = profile.Revision,
            presetId = profile.PresetId,
            overrides = sorted.ToDictionary(kv => kv.Key, kv => kv.Value),
            disabledSurfaces = profile.DisabledSurfaces.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
        };
        return TpJson.Sha256Prefixed(TpJson.Serialize(canon));
    }

    /// <summary>根据主题与档案构建全部表面的解析绑定及对应的工作进程启动计划。</summary>
    /// <param name="theme">目标主题。</param>
    /// <param name="profile">解析配置使用的档案。</param>
    /// <param name="txId">事务或启动标签，用于工作进程日志文件名。</param>
    private (List<ResolvedBinding> bindings, List<WorkerPlan> plans) BuildBindingsAndPlans(S0Theme theme, Profile profile, string txId)
    {
        var bindings = new List<ResolvedBinding>();
        var plans = new List<WorkerPlan>();
        foreach (var spec in theme.Surfaces)
        {
            var (path, digest) = BuildConfig(theme, spec.Surface, profile);
            bindings.Add(BuildResolvedBinding(spec, digest));
            plans.Add(BuildWorkerPlan(theme, spec, profile, path, digest, txId));
        }
        return (bindings, plans);
    }

    /// <summary>为单个表面规格构建解析绑定，记录路由、提供方、能力版本与配置摘要。</summary>
    /// <param name="spec">表面规格。</param>
    /// <param name="configDigest">该表面解析配置的摘要。</param>
    private static ResolvedBinding BuildResolvedBinding(S0SurfaceSpec spec, string configDigest) => new()
    {
        Surface = spec.Surface,
        RouteId = spec.RouteId,
        ProviderId = spec.ProviderId,
        ProviderVersion = spec.ProviderVersion,
        CapabilityVersions = new() { ["fake." + spec.Surface] = "1.0.0" },
        ConfigDigest = configDigest,
    };

    /// <summary>为单个表面构建工作进程启动计划，包括包根目录、配置路径、故障注入与日志路径。</summary>
    /// <param name="theme">目标主题。</param>
    /// <param name="spec">表面规格。</param>
    /// <param name="profile">解析配置使用的档案。</param>
    /// <param name="configPath">解析配置文件路径。</param>
    /// <param name="configDigest">解析配置摘要。</param>
    /// <param name="txId">事务或启动标签，用于工作进程日志文件名。</param>
    private WorkerPlan BuildWorkerPlan(S0Theme theme, S0SurfaceSpec spec, Profile profile, string configPath, string configDigest, string txId) => new()
    {
        Surface = spec.Surface,
        ProviderId = spec.ProviderId,
        ProviderVersion = spec.ProviderVersion,
        Generation = theme.Generation,
        ThemeId = theme.ThemeId,
        ThemeVersion = theme.ThemeVersion,
        RouteId = spec.RouteId,
        PresetId = profile.PresetId,
        PackRoot = PackDirectory(theme.Generation),
        ConfigPath = configPath,
        ConfigDigest = configDigest,
        Fault = _options.FaultFor(spec.Surface, theme.Generation),
        LogPath = Path.Combine(_store.WorkerLogDir, $"worker-{spec.Surface}-{theme.Alias}-{txId[..Math.Min(txId.Length, 14)]}.log"),
    };

    /// <summary>计算指定主题、表面与档案的配置摘要，供增量提交更新绑定时使用。</summary>
    /// <param name="theme">目标主题。</param>
    /// <param name="surface">表面名称。</param>
    /// <param name="profile">解析配置使用的档案。</param>
    private string BindingsDigestFor(S0Theme theme, string surface, Profile profile)
        => BuildConfig(theme, surface, profile).digest;
}

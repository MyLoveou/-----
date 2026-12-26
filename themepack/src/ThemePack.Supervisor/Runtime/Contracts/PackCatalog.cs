using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>为 S0 目录中的假主题生成并落盘包清单与路由计划。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>确保 S0 目录中每个假主题的包目录、manifest.json 与 plan.json 都已写入。</summary>
    private void EnsurePacks()
    {
        foreach (var theme in S0Themes.All)
        {
            var dir = PackDirectory(theme.Generation);
            Directory.CreateDirectory(dir);
            WritePackManifest(theme, dir);
            WritePackPlan(theme, dir);
        }
    }

    /// <summary>写入指定假主题的包清单 manifest.json，包含格式版本、世代、表面与构建说明。</summary>
    /// <param name="theme">假主题目录项。</param>
    /// <param name="dir">包目录绝对路径。</param>
    private static void WritePackManifest(S0Theme theme, string dir)
    {
        AtomicFile.WriteJson(Path.Combine(dir, "manifest.json"), new
        {
            packFormatVersion = "1",
            themeId = theme.ThemeId,
            themeVersion = theme.ThemeVersion,
            generation = theme.Generation,
            presetId = theme.PresetId,
            surfaces = theme.Surfaces.Select(s => new { surface = s.Surface, routeId = s.RouteId, providerId = s.ProviderId, providerVersion = s.ProviderVersion, required = s.Required }),
            build = new { compiler = "s0-fake-catalog", note = "M0 S0 prototype only; not produced by themec" },
        });
    }

    /// <summary>写入指定假主题的路由计划 plan.json，包含预设、默认预设与各表面路由策略。</summary>
    /// <param name="theme">假主题目录项。</param>
    /// <param name="dir">包目录绝对路径。</param>
    private static void WritePackPlan(S0Theme theme, string dir)
    {
        AtomicFile.WriteJson(Path.Combine(dir, "plan.json"), new
        {
            planVersion = "1",
            themeId = theme.ThemeId,
            generation = theme.Generation,
            presets = new[] { theme.PresetId },
            defaultPreset = theme.PresetId,
            surfaces = theme.Surfaces.Select(s => new
            {
                surface = s.Surface, required = s.Required, routeId = s.RouteId, providerId = s.ProviderId,
                providerVersion = s.ProviderVersion, routePolicy = new { onMissing = "fail", onRuntimeFailure = "rollback" },
            }),
        });
    }
}

using System.Text.Json;
using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>profile.apply 的增量应用与失败回退：逐表面发送增量并记录已应用内容以便撤销。</summary>
public sealed partial class SupervisorRuntime
{
    /// <summary>对每个目标表面依次计算新旧配置并发送 applyDelta 请求，记录已应用项供失败回退。</summary>
    /// <param name="theme">活动主题。</param>
    /// <param name="oldActive">变更前的活动状态。</param>
    /// <param name="oldProfile">变更前的档案。</param>
    /// <param name="newProfile">变更后的档案预览。</param>
    /// <param name="bySurface">按表面分组的选项变更。</param>
    /// <param name="targets">按名称排序的目标表面列表。</param>
    /// <param name="opId">操作 ID。</param>
    /// <param name="applied">输出：已成功应用的表面、旧摘要与旧配置路径。</param>
    /// <param name="ct">增量应用期间的取消令牌。</param>
    private async Task ApplyProfileDeltasAsync(S0Theme theme, ActiveState oldActive, Profile oldProfile, Profile newProfile,
        Dictionary<string, List<(S0OptionSpec spec, OptionChange change)>> bySurface, List<string> targets, string opId,
        List<(string surface, string oldDigest, string oldPath)> applied, CancellationToken ct)
    {
        var workers = SnapshotWorkers();
        foreach (var surface in targets)
        {
            var worker = workers.FirstOrDefault(w => w.Surface == surface)
                ?? throw Fail(ErrorCodes.ApplyValidationFailed, $"no live worker for {surface}", "apply", surface);
            var oldBinding = oldActive.Bindings.First(b => b.Surface == surface);
            var (oldPath, oldDigest) = BuildConfig(theme, surface, oldProfile);
            var (newPath, newDigest) = BuildConfig(theme, surface, newProfile);
            var changes = bySurface[surface];
            var rebuild = changes.Any(c => c.spec.ApplyMode == ApplyModes.Rebuild);
            var payload = BuildApplyDeltaPayload(oldActive.Generation, oldBinding.ConfigDigest, newPath, newDigest, opId, surface, rebuild, changes);
            await worker.ApplyDeltaAsync(payload, opId, opId, ct);
            applied.Add((surface, oldDigest, oldPath));
        }
    }

    /// <summary>根据表面变更、重建模式与新配置路径构建 applyDelta 请求载荷。</summary>
    /// <param name="generation">当前主题世代。</param>
    /// <param name="baseDigest">非重建时的基础配置摘要。</param>
    /// <param name="newPath">新解析配置路径。</param>
    /// <param name="newDigest">新解析配置摘要。</param>
    /// <param name="opId">操作 ID。</param>
    /// <param name="surface">目标表面。</param>
    /// <param name="rebuild">是否整面重建。</param>
    /// <param name="changes">该表面的选项变更列表。</param>
    private static ApplyDeltaPayload BuildApplyDeltaPayload(string generation, string baseDigest, string newPath, string newDigest,
        string opId, string surface, bool rebuild, List<(S0OptionSpec spec, OptionChange change)> changes) => new()
    {
        Generation = generation,
        BaseConfigDigest = rebuild ? null : baseDigest,
        ConfigDigest = newDigest,
        ConfigPath = newPath,
        OpId = opId,
        Rebuild = rebuild,
        Surface = surface,
        Changes = rebuild ? new() : changes.Select(c => new DeltaChange
        {
            Pointer = c.spec.Pointer,
            Value = c.spec.ValueKind == "number" ? JsonSerializer.SerializeToElement(S0Options.CoerceValue(c.spec.OptionId, c.change.Value)) : c.change.Value,
        }).ToList(),
    };

    /// <summary>失败回退时逐个重放已应用表面的旧配置增量，单项失败只记录日志不中断后续回退。</summary>
    /// <param name="oldActive">变更前的活动状态。</param>
    /// <param name="opId">操作 ID。</param>
    /// <param name="applied">已成功应用的表面清单。</param>
    /// <param name="ct">回退期间的取消令牌。</param>
    private async Task RevertProfileDeltasAsync(ActiveState oldActive, string opId, List<(string surface, string oldDigest, string oldPath)> applied, CancellationToken ct)
    {
        foreach (var (surface, oldDigest, oldPath) in applied)
        {
            try
            {
                var worker = SnapshotWorkers().FirstOrDefault(x => x.Surface == surface);
                if (worker == null) continue;
                await worker.ApplyDeltaAsync(new ApplyDeltaPayload
                {
                    Generation = oldActive.Generation, ConfigDigest = oldDigest, ConfigPath = oldPath,
                    Rebuild = true, OpId = opId, Surface = surface,
                }, opId, opId, ct);
            }
            catch (Exception rex) { _store.Log.Write("op.revert.failed", new { surface, error = rex.Message }, opId); }
        }
    }
}

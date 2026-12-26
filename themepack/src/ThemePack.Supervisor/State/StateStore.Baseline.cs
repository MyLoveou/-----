using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>StateStore 的基线阶段：首次外部写入前捕获基线，并按摘要寻址保存解析后的配置。</summary>
public sealed partial class StateStore
{
    /// <summary>在首次外部写入前捕获基线；若基线已存在则直接复用并记录 baseline.exists 日志。</summary>
    /// <param name="userSidHash">当前用户的 SID 摘要，写入基线用于标识归属。</param>
    /// <returns>已存在或新捕获的基线。</returns>
    public Baseline CaptureBaselineIfMissing(string userSidHash)
    {
        var existing = LoadBaseline();
        if (existing != null)
        {
            Log.Write("baseline.exists", new { existing.BaselineId, existing.CapturedAt, existing.ExternalDigest });
            return existing;
        }
        var snapshots = CaptureExternalSnapshots("baseline");
        var baseline = CreateBaseline(userSidHash, snapshots);
        SaveBaseline(baseline);
        Log.Write("baseline.captured", new { baseline.BaselineId, baseline.CapturedAt, baseline.ExternalDigest, snapshots = snapshots.Select(s => s.SnapshotRef) });
        return baseline;
    }

    /// <summary>根据外部快照组装一份完整基线记录。</summary>
    /// <param name="userSidHash">当前用户的 SID 摘要。</param>
    /// <param name="snapshots">已捕获的外部快照列表。</param>
    /// <returns>尚未持久化的基线对象。</returns>
    private Baseline CreateBaseline(string userSidHash, List<ExternalSnapshot> snapshots)
    {
        return new Baseline
        {
            BaselineId = Ids.NewBaselineId(),
            UserSidHash = userSidHash,
            CapturedAt = Time.NowIso(),
            CaptureComplete = true,
            ExternalSnapshots = snapshots,
            ExternalDigest = CurrentExternalDigest(),
            Gaps = new(),
        };
    }

    /// <summary>按配置内容的摘要寻址写入解析后的配置；已存在时复用已有文件。</summary>
    /// <param name="config">已解析的配置对象。</param>
    /// <returns>解析后配置文件的完整路径。</returns>
    public string WriteResolvedConfig(object config)
    {
        var json = TpJson.Serialize(config, indented: false);
        var digest = TpJson.Sha256Prefixed(json);
        var hex = digest["sha256:".Length..];
        var path = ResolvedConfigPath(hex);
        if (!File.Exists(path)) AtomicFile.WriteAllText(path, TpJson.Serialize(config, indented: true));
        return path;
    }

    /// <summary>计算解析后配置按摘要前两位分片的存储路径。</summary>
    /// <param name="hex">配置摘要的十六进制部分。</param>
    /// <returns>解析后配置文件的完整路径。</returns>
    private string ResolvedConfigPath(string hex)
        => Path.Combine(ResolvedDir, "sha256", hex[..2], hex + ".json");
}

using ThemePack.Core;

namespace ThemePack.Supervisor;

/// <summary>StateStore 的外部状态阶段：初始伪外部状态、快照捕获与恢复、摘要聚合与相对引用路径。</summary>
public sealed partial class StateStore
{
    /// <summary>为尚未存在的伪外部状态文件写入基线夹具，模拟首次安装前的系统外观。</summary>
    public void EnsureInitialExternalState()
    {
        foreach (var surface in new[] { Surfaces.Wallpaper, Surfaces.Widgets })
        {
            var path = Path.Combine(ExternalDir, surface + ".json");
            if (File.Exists(path)) continue;
            AtomicFile.WriteAllText(path, TpJson.Serialize(BuildInitialExternalPayload(surface), true));
        }
    }

    /// <summary>构造指定表面的初始外部状态负载。</summary>
    /// <param name="surface">外观表面名称。</param>
    /// <returns>按字段顺序排列的初始状态字典。</returns>
    private static Dictionary<string, object?> BuildInitialExternalPayload(string surface)
    {
        return new Dictionary<string, object?>
        {
            ["surface"] = surface,
            ["generation"] = "pre-theme",
            ["themeId"] = "pre-theme",
            ["themeVersion"] = "0.0.0",
            ["routeId"] = "baseline",
            ["configDigest"] = TpJson.Sha256Prefixed("pre-theme/" + surface),
            ["writtenBy"] = "baseline-fixture",
            ["writtenAt"] = Time.NowIso(),
        };
    }

    /// <summary>计算指定表面的伪外部状态文件路径。</summary>
    /// <param name="surface">外观表面名称。</param>
    /// <returns>外部状态 JSON 文件的完整路径。</returns>
    public string ExternalPath(string surface) => Path.Combine(ExternalDir, surface + ".json");

    /// <summary>枚举外部状态目录中已有状态文件的表面名，并按序数排序。</summary>
    /// <returns>按序数排序的表面名列表；目录不存在时返回空列表。</returns>
    public List<string> ExternalSurfaces()
    {
        if (!Directory.Exists(ExternalDir)) return new();
        return Directory.EnumerateFiles(ExternalDir, "*.json").Select(Path.GetFileNameWithoutExtension).Where(x => x != null).Select(x => x!).OrderBy(x => x, StringComparer.Ordinal).ToList();
    }

    /// <summary>聚合所有伪外部外观文件的摘要；仅由 S0 伪基线适配器使用。</summary>
    /// <returns>按「表面:文件摘要」逐行拼接后的 sha256 摘要。</returns>
    public string CurrentExternalDigest()
    {
        var lines = new List<string>();
        foreach (var surface in ExternalSurfaces())
        {
            var bytes = File.ReadAllBytes(ExternalPath(surface));
            lines.Add(surface + ":" + TpJson.Sha256Hex(bytes));
        }
        return TpJson.Sha256Prefixed(string.Join("\n", lines) + "\n");
    }

    /// <summary>把当前所有外部状态文件复制到指定快照子目录，并返回带摘要的快照记录。</summary>
    /// <param name="snapshotSubDir">快照子目录名，例如 baseline；允许包含正斜杠表示嵌套目录。</param>
    /// <returns>每个外部表面一条快照记录。</returns>
    public List<ExternalSnapshot> CaptureExternalSnapshots(string snapshotSubDir)
    {
        var result = new List<ExternalSnapshot>();
        var dir = SnapshotDirectory(snapshotSubDir);
        Directory.CreateDirectory(dir);
        foreach (var surface in ExternalSurfaces())
            result.Add(CaptureExternalSnapshot(surface, dir));
        return result;
    }

    /// <summary>计算快照子目录的完整路径，并把正斜杠转换为平台目录分隔符。</summary>
    /// <param name="snapshotSubDir">快照子目录名。</param>
    /// <returns>快照目录的完整路径。</returns>
    private string SnapshotDirectory(string snapshotSubDir)
        => Path.Combine(SnapshotsDir, snapshotSubDir.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>复制单个表面的外部状态文件到快照目录并生成快照记录。</summary>
    /// <param name="surface">外观表面名称。</param>
    /// <param name="dir">快照目标目录。</param>
    /// <returns>包含引用路径与摘要的快照记录。</returns>
    private ExternalSnapshot CaptureExternalSnapshot(string surface, string dir)
    {
        var src = ExternalPath(surface);
        var dst = Path.Combine(dir, surface + ".json");
        File.Copy(src, dst, true);
        var bytes = File.ReadAllBytes(dst);
        return new ExternalSnapshot
        {
            Surface = surface,
            ProviderId = "fake." + surface,
            Kind = "fake-external",
            SnapshotRef = ToRef(dst),
            Digest = TpJson.Sha256Prefixed(bytes),
            CapturedAt = Time.NowIso(),
        };
    }

    /// <summary>按快照记录恢复各表面的外部状态，并逐项校验恢复后的文件摘要。</summary>
    /// <param name="snapshots">要恢复的外部快照集合。</param>
    public void RestoreExternalSnapshots(IEnumerable<ExternalSnapshot> snapshots)
    {
        foreach (var snap in snapshots) RestoreExternalSnapshot(snap);
    }

    /// <summary>恢复单条外部快照：校验来源存在、复制到外部状态目录并核对摘要。</summary>
    /// <param name="snap">要恢复的外部快照记录。</param>
    private void RestoreExternalSnapshot(ExternalSnapshot snap)
    {
        var src = ResolveRef(snap.SnapshotRef);
        if (!File.Exists(src))
            throw new ThemePackException(ErrorCodes.ApplyRollbackFailed, $"external snapshot missing: {snap.SnapshotRef}", "apply", snap.Surface);
        var dst = ExternalPath(snap.Surface);
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
        File.Copy(src, dst, true);
        VerifySnapshotDigest(snap, dst);
    }

    /// <summary>校验恢复后的外部状态文件摘要是否与快照记录一致；不一致时抛出 ApplyRollbackFailed。</summary>
    /// <param name="snap">期望的快照记录，其 Digest 可为 null 表示跳过校验。</param>
    /// <param name="path">恢复后的外部状态文件路径。</param>
    private static void VerifySnapshotDigest(ExternalSnapshot snap, string path)
    {
        if (snap.Digest != null)
        {
            var actual = TpJson.Sha256Prefixed(File.ReadAllBytes(path));
            if (!string.Equals(actual, snap.Digest, StringComparison.Ordinal))
                throw new ThemePackException(ErrorCodes.ApplyRollbackFailed, $"external snapshot digest mismatch: {snap.Surface}", "apply", snap.Surface);
        }
    }

    /// <summary>把数据根目录内的完整路径转换为正斜杠形式的相对引用。</summary>
    /// <param name="fullPath">数据根目录内的文件完整路径。</param>
    /// <returns>相对数据根目录的引用路径。</returns>
    public string ToRef(string fullPath)
        => Path.GetRelativePath(DataRoot, fullPath).Replace('\\', '/');

    /// <summary>把相对引用解析为完整路径，并阻止越出数据根目录的路径穿越。</summary>
    /// <param name="rel">相对数据根目录的引用路径。</param>
    /// <returns>解析后的完整路径。</returns>
    public string ResolveRef(string rel)
    {
        var full = Path.GetFullPath(Path.Combine(DataRoot, rel.Replace('/', Path.DirectorySeparatorChar)));
        var root = DataRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && !string.Equals(full, DataRoot, StringComparison.OrdinalIgnoreCase))
            throw new ThemePackException(ErrorCodes.ApplyValidationFailed, $"snapshot ref escapes data root: {rel}", "validate");
        return full;
    }
}

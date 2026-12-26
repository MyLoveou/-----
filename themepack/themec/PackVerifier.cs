using System.IO.Compression;
using System.Text.Json.Nodes;

namespace ThemePack.Themec;

internal sealed class VerifyResult
{
    public bool Ok { get; set; }
    public string? Generation { get; set; }
    public List<Diagnostic> Diagnostics { get; set; } = new();
    public int FileCount { get; set; }
}

/// <summary>Verifies an unpacked ThemePack directory or a .themepack ZIP.</summary>
internal static class PackVerifier
{
    private static readonly string[] Required = { "manifest.json", "plan.json", "sourcemap.json", "assets/index.json", "integrity.json" };

    public static VerifyResult VerifyDirectory(string dir)
    {
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        var result = new VerifyResult();
        try
        {
            var root = Path.GetFullPath(dir);
            if (!Directory.Exists(root))
            {
                Fail(result, "E_PACK_MISSING", $"directory not found: {dir}");
                return result;
            }
            foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(root, path).Replace('\\', '/');
                if (Canonical.SafeRelative(rel) == "")
                {
                    Fail(result, "E_PACK_PATH_UNSAFE", $"unsafe path in pack: {rel}");
                    continue;
                }
                var attrs = File.GetAttributes(path);
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                {
                    Fail(result, "E_PACK_PATH_UNSAFE", $"reparse point not allowed: {rel}");
                    continue;
                }
                files[rel] = File.ReadAllBytes(path);
            }
            return VerifyFiles(files, result);
        }
        catch (Exception ex)
        {
            Fail(result, "E_PACK_VERIFY", ex.Message);
            return result;
        }
    }

    public static VerifyResult VerifyZip(string zipPath)
    {
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        var result = new VerifyResult();
        try
        {
            if (!File.Exists(zipPath)) { Fail(result, "E_PACK_MISSING", $"zip not found: {zipPath}"); return result; }
            using var fs = File.OpenRead(zipPath);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
            foreach (var entry in zip.Entries)
            {
                if (entry.FullName.EndsWith('/')) continue;
                var rel = entry.FullName.Replace('\\', '/');
                if (Canonical.SafeRelative(rel) == "" || rel != entry.FullName)
                {
                    Fail(result, "E_PACK_PATH_UNSAFE", $"unsafe zip entry: {entry.FullName}");
                    continue;
                }
                if (files.ContainsKey(rel)) { Fail(result, "E_PACK_PATH_UNSAFE", $"duplicate zip entry: {rel}"); continue; }
                using var s = entry.Open();
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                files[rel] = ms.ToArray();
            }
            return VerifyFiles(files, result);
        }
        catch (Exception ex)
        {
            Fail(result, "E_PACK_VERIFY", ex.Message);
            return result;
        }
    }

    private static VerifyResult VerifyFiles(SortedDictionary<string, byte[]> files, VerifyResult result)
    {
        result.FileCount = files.Count + (files.ContainsKey("integrity.json") ? 0 : 1);
        foreach (var required in Required)
            if (!files.ContainsKey(required)) Fail(result, "E_PACK_MISSING", $"required file missing: {required}");
        foreach (var rel in files.Keys)
        {
            var ext = Path.GetExtension(rel).ToLowerInvariant();
            if (ThemecConstants.ForbiddenPackExtensions.Contains(ext))
                Fail(result, "E_PACK_FORBIDDEN_FILE", $"forbidden file type in pack: {rel}");
            if (rel.StartsWith("source/", StringComparison.Ordinal) || rel.StartsWith(".themestudio/", StringComparison.Ordinal))
                Fail(result, "E_PACK_FORBIDDEN_FILE", $"source/cache must not be packed: {rel}");
        }
        if (files.Values.Any(b => b.Length >= 4 && b[0] == 0x7F && b[1] == (byte)'E' && b[2] == (byte)'L' && b[3] == (byte)'F'))
            Fail(result, "E_PACK_FORBIDDEN_FILE", "ELF executable content is not allowed in a pack");
        if (files.Values.Any(b => b.Length >= 2 && b[0] == (byte)'M' && b[1] == (byte)'Z'))
            Fail(result, "E_PACK_FORBIDDEN_FILE", "PE executable content is not allowed in a pack");
        if (result.Diagnostics.Any(d => d.Severity == "error")) return result;
        JsonObject? integrity = ParseObject(files, "integrity.json", result);
        JsonObject? manifest = ParseObject(files, "manifest.json", result);
        JsonObject? plan = ParseObject(files, "plan.json", result);
        JsonObject? sourcemap = ParseObject(files, "sourcemap.json", result);
        JsonObject? assetsIndex = ParseObject(files, "assets/index.json", result);
        if (integrity == null || manifest == null || plan == null || sourcemap == null || assetsIndex == null) return result;
        var generation = integrity["generation"]?.GetValue<string>() ?? "";
        if (!generation.StartsWith("sha256:") || generation.Length != 71)
            Fail(result, "E_PACK_GENERATION_MISMATCH", $"integrity.generation invalid: {generation}");
        if (manifest["generation"]?.GetValue<string>() != generation)
            Fail(result, "E_PACK_GENERATION_MISMATCH", "manifest.generation differs from integrity");
        if (plan["generation"]?.GetValue<string>() != generation)
            Fail(result, "E_PACK_GENERATION_MISMATCH", "plan.generation differs from integrity");
        VerifyIntegrityFiles(files, integrity, result);
        VerifyPlanReferences(files, plan, manifest, assetsIndex, result);
        if (result.Diagnostics.Any(d => d.Severity == "error")) return result;
        var recomputed = PackBuilder.ComputeGeneration(manifest, plan, files);
        if (recomputed != generation)
            Fail(result, "E_PACK_GENERATION_MISMATCH", $"recomputed generation {recomputed} differs from integrity {generation}");
        result.Generation = generation;
        result.Ok = !result.Diagnostics.Any(d => d.Severity == "error");
        return result;
    }

    private static void VerifyIntegrityFiles(SortedDictionary<string, byte[]> files, JsonObject integrity, VerifyResult result)
    {
        if (integrity["files"] is not JsonArray list) { Fail(result, "E_PACK_SCHEMA", "integrity.files[] missing"); return; }
        var listed = new Dictionary<string, (long Size, string Sha)>(StringComparer.Ordinal);
        foreach (var n in list)
        {
            if (n is not JsonObject f) continue;
            var path = f["path"]?.GetValue<string>() ?? "";
            if (path == "" || !listed.TryAdd(path, (f["size"]?.GetValue<long>() ?? -1, f["sha256"]?.GetValue<string>() ?? "")))
            { Fail(result, "E_PACK_SCHEMA", $"duplicate or invalid integrity entry: {path}"); continue; }
            if (path == "integrity.json") Fail(result, "E_PACK_SCHEMA", "integrity.json must not list itself");
            if (!files.TryGetValue(path, out var bytes)) { Fail(result, "E_PACK_MISSING", $"integrity lists missing file: {path}"); continue; }
            if (bytes.Length != listed[path].Size || Canonical.HashHex(bytes) != listed[path].Sha)
                Fail(result, "E_PACK_INTEGRITY_FAILED", $"hash/size mismatch: {path}");
        }
        foreach (var path in files.Keys)
            if (path != "integrity.json" && !listed.ContainsKey(path))
                Fail(result, "E_PACK_INTEGRITY_FAILED", $"unlisted extra file: {path}");
    }

    private static void VerifyPlanReferences(SortedDictionary<string, byte[]> files, JsonObject plan, JsonObject manifest, JsonObject assetsIndex, VerifyResult result)
    {
        if (plan["themeId"]?.GetValue<string>() != manifest["themeId"]?.GetValue<string>())
            Fail(result, "E_PACK_SCHEMA", "plan.themeId differs from manifest.themeId");
        if (plan["surfaces"] is not JsonArray surfaces) { Fail(result, "E_PACK_SCHEMA", "plan.surfaces[] missing"); return; }
        foreach (var sn in surfaces)
        {
            if (sn is not JsonObject s || s["routes"] is not JsonArray routes) continue;
            foreach (var rn in routes)
            {
                if (rn is not JsonObject r || r["artifacts"] is not JsonObject arts) continue;
                foreach (var (preset, arr) in arts)
                {
                    if (arr is not JsonArray list) continue;
                    foreach (var an in list)
                    {
                        if (an is not JsonObject a) continue;
                        var path = a["path"]?.GetValue<string>() ?? "";
                        var sha = a["sha256"]?.GetValue<string>() ?? "";
                        if (!files.TryGetValue(path, out var bytes)) { Fail(result, "E_PACK_MISSING", $"plan artifact missing: {path}"); continue; }
                        if (Canonical.HashHex(bytes) != sha) Fail(result, "E_PACK_INTEGRITY_FAILED", $"plan artifact hash mismatch: {path} ({preset})");
                        if (a["kind"] is null) Fail(result, "E_PACK_SCHEMA", $"plan artifact kind missing: {path}");
                    }
                }
            }
        }
        if (plan["optionBindings"] is JsonArray bindings)
        {
            foreach (var bn in bindings)
            {
                if (bn is not JsonObject b || b["targets"] is not JsonArray targets) continue;
                foreach (var tn in targets)
                {
                    if (tn is not JsonObject t) continue;
                    var path = t["artifactPath"]?.GetValue<string>() ?? "";
                    if (!files.ContainsKey(path)) Fail(result, "E_PACK_MISSING", $"optionBindings target missing: {path}");
                }
            }
        }
        if (assetsIndex["assets"] is JsonObject assets)
        {
            foreach (var (key, vn) in assets)
            {
                if (vn is not JsonObject a) continue;
                var sha = a["sha256"]?.GetValue<string>() ?? "";
                if (!key.StartsWith("sha256:") || key != "sha256:" + sha) Fail(result, "E_PACK_SCHEMA", $"assets index key/hash mismatch: {key}");
                var found = files.Keys.Any(p => p.StartsWith($"assets/sha256/{sha[..Math.Min(2, sha.Length)]}/{sha}", StringComparison.Ordinal));
                if (!found) Fail(result, "E_PACK_MISSING", $"asset file missing for {key}");
            }
        }
    }

    private static JsonObject? ParseObject(SortedDictionary<string, byte[]> files, string rel, VerifyResult result)
    {
        if (!files.TryGetValue(rel, out var bytes)) return null;
        try
        {
            return JsonNode.Parse(bytes) as JsonObject ?? ThrowSchema(result, $"{rel} must be a JSON object");
        }
        catch (Exception ex)
        {
            Fail(result, "E_PACK_SCHEMA", $"{rel} is not valid JSON: {ex.Message}");
            return null;
        }
    }

    private static JsonObject? ThrowSchema(VerifyResult result, string message)
    {
        Fail(result, "E_PACK_SCHEMA", message);
        return null;
    }

    private static void Fail(VerifyResult result, string code, string message) =>
        result.Diagnostics.Add(new Diagnostic { Severity = "error", Code = code, Message = message });
}

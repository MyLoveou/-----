using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ThemePack.Themec;

internal sealed class Diagnostic
{
    public string Severity { get; set; } = "error";
    public string Code { get; set; } = "";
    public string Message { get; set; } = "";
    public string? SourceRef { get; set; }

    public JsonObject ToJson() => new()
    {
        ["severity"] = Severity,
        ["code"] = Code,
        ["message"] = Message,
        ["sourceRef"] = SourceRef,
    };
}

internal sealed class RequirementModel
{
    public string Capability { get; set; } = "";
    public string Range { get; set; } = "^1.0";
    public string Need { get; set; } = "required";
}

internal sealed class RouteModel
{
    public string RouteId { get; set; } = "";
    public string ProviderId { get; set; } = "";
    public string ProviderVersion { get; set; } = "0.1.0";
    public List<string> Requires { get; set; } = new();
    public string PolicyOnMissing { get; set; } = "fail";
    public string PolicyOnRuntimeFailure { get; set; } = "rollback";
}

internal sealed class SurfaceModel
{
    public string Surface { get; set; } = "";
    public bool Required { get; set; }
    public JsonObject Spec { get; set; } = new();
    public string SpecPath { get; set; } = "";
    public List<RequirementModel> Requirements { get; set; } = new();
    public List<RouteModel> Routes { get; set; } = new();
    public List<string> Components { get; set; } = new();
    public List<Diagnostic> Warnings { get; set; } = new();
}

internal sealed class ParsedSource
{
    public string Root { get; set; } = "";
    public JsonObject Theme { get; set; } = new();
    public string ThemeId { get; set; } = "";
    public string ThemeVersion { get; set; } = "";
    public Dictionary<string, Dictionary<string, JsonNode?>> TokensByPreset { get; set; } = new();
    public Dictionary<string, JsonObject> Options { get; set; } = new();
    public List<string> OptionOrder { get; set; } = new();
    public Dictionary<string, JsonObject> Presets { get; set; } = new();
    public List<string> PresetOrder { get; set; } = new();
    public string DefaultPreset { get; set; } = "";
    public Dictionary<string, JsonObject> Components { get; set; } = new();
    public List<SurfaceModel> Surfaces { get; set; } = new();
    public SortedDictionary<string, JsonObject> Assets { get; set; } = new();
    public Dictionary<string, string> AssetSha { get; set; } = new();
    public Dictionary<string, string> AssetPaths { get; set; } = new();
    public string? CoverPath { get; set; }
    public List<Diagnostic> Warnings { get; set; } = new();
    public List<Diagnostic> Diagnostics { get; set; } = new();
    public bool HasErrors => Diagnostics.Any(d => d.Severity == "error");
    public JsonObject Metadata { get; set; } = new();
    public JsonObject Compat { get; set; } = new();
}

/// <summary>Reads and validates Source v0.1; builds effective presets, routes and assets.</summary>
internal sealed class SourceReader
{
    private readonly ParsedSource _m = new();
    private readonly HashSet<string> _themeKeys = new()
    {
        "$schema", "schemaVersion", "id", "version", "metadata", "compat", "tokens", "surfaces",
        "components", "options", "presets", "defaultPreset", "assets", "capabilities", "extensions", "previews",
    };

    public static (ParsedSource? Model, List<Diagnostic> Diagnostics) Read(string root)
    {
        var reader = new SourceReader();
        try
        {
            reader.Run(root);
        }
        catch (Exception ex)
        {
            reader.Error("E_SRC_PARSE", $"unexpected source error: {ex.Message}", "theme.json");
        }
        return (reader._m.HasErrors ? null : reader._m, reader._m.Diagnostics);
    }

    private void Run(string root)
    {
        _m.Root = Path.GetFullPath(root);
        var theme = ReadJson("theme.json", "theme.json");
        if (theme is not JsonObject t)
        {
            Error("E_SRC_SCHEMA", "theme.json must be a JSON object", "theme.json");
            return;
        }
        _m.Theme = t;
        foreach (var key in t.Select(k => k.Key))
        {
            if (!_themeKeys.Contains(key)) Error("E_SRC_UNKNOWN_FIELD", $"unknown theme.json field '{key}'", "theme.json#/" + key);
        }
        ValidateIdentity(t);
        if (_m.HasErrors) return;
        ReadTokens(t);
        ReadComponents(t);
        ReadSurfaces(t);
        ReadAssets(t);
        ReadOptions(t);
        ReadPresets(t);
        ReadPreviews(t);
        CheckCapabilities(t);
        CheckUsedAssets();
    }

    private void ValidateIdentity(JsonObject t)
    {
        if (Str(t["schemaVersion"]) != ThemecConstants.SourceSchemaVersion)
            Error("E_SRC_SCHEMA", $"schemaVersion must be '{ThemecConstants.SourceSchemaVersion}'", "theme.json#/schemaVersion");
        var id = Str(t["id"]);
        if (!Regex.IsMatch(id, ThemecConstants.ThemeIdRegex) || id.Length > 80)
            Error("E_SRC_ID", "id must be reverse-DNS lowercase and <=80 chars", "theme.json#/id");
        var version = Str(t["version"]);
        if (!Regex.IsMatch(version, ThemecConstants.SemVerRegex))
            Error("E_SRC_VERSION", "version must be SemVer 2.0.0", "theme.json#/version");
        _m.ThemeId = id;
        _m.ThemeVersion = version;
        if (t["metadata"] is not JsonObject md)
        {
            Error("E_SRC_SCHEMA", "metadata object is required", "theme.json#/metadata");
        }
        else
        {
            _m.Metadata = md;
            if (Str(md["name"]).Length == 0) Error("E_SRC_SCHEMA", "metadata.name is required", "theme.json#/metadata/name");
            if (md["author"] is not JsonObject au || Str(au["name"]).Length == 0)
                Error("E_SRC_SCHEMA", "metadata.author.name is required", "theme.json#/metadata/author");
            if (Str(md["license"]).Length == 0) Error("E_SRC_SCHEMA", "metadata.license is required", "theme.json#/metadata/license");
        }
        if (t["compat"] is not JsonObject compat)
        {
            Error("E_SRC_SCHEMA", "compat object is required", "theme.json#/compat");
        }
        else
        {
            _m.Compat = compat;
            if (Str(compat["minSupervisor"]).Length == 0)
                Error("E_SRC_SCHEMA", "compat.minSupervisor is required", "theme.json#/compat/minSupervisor");
            if (compat["platforms"] is not JsonArray pl || pl.Count == 0)
                Error("E_SRC_SCHEMA", "compat.platforms[] is required", "theme.json#/compat/platforms");
        }
        if (t["extensions"] is not null and not JsonObject)
            Error("E_SRC_SCHEMA", "extensions must be an object", "theme.json#/extensions");
    }

    private void ReadTokens(JsonObject t)
    {
        if (t["tokens"] is not JsonObject tokens)
        {
            Error("E_SRC_SCHEMA", "tokens object is required", "theme.json#/tokens");
            return;
        }
        var entry = SafePath(tokens["entry"]);
        if (entry == "") { Error("E_SRC_PATH", "tokens.entry invalid", "theme.json#/tokens/entry"); return; }
        var baseLeaves = ReadTokenLeaves(entry, out var baseOk);
        if (!baseOk) return;
        var modes = new Dictionary<string, Dictionary<string, JsonObject>>();
        if (tokens["modes"] is not JsonObject modesObj || modesObj.Count == 0)
        {
            Error("E_SRC_SCHEMA", "tokens.modes must be a non-empty object", "theme.json#/tokens/modes");
            return;
        }
        foreach (var (mode, pathNode) in modesObj)
        {
            var p = SafePath(pathNode);
            if (p == "") { Error("E_SRC_PATH", $"tokens.modes.{mode} invalid", $"theme.json#/tokens/modes/{mode}"); continue; }
            modes[mode] = ReadTokenLeaves(p, out _);
        }
        var defaultMode = Str(tokens["defaultMode"]);
        if (!modes.ContainsKey(defaultMode))
            Error("E_CMP_TOKEN_UNRESOLVED", $"tokens.defaultMode '{defaultMode}' has no mode file", "theme.json#/tokens/defaultMode");
        _m.PresetOrder = (t["presets"] as JsonArray)?.Select(Str).Where(s => s.Length > 0).ToList() ?? new();
        _m.DefaultPreset = Str(t["defaultPreset"]);
        foreach (var presetId in _m.PresetOrder)
        {
            var presetPath = $"presets/{presetId}.json";
            if (ReadJson(presetPath, "theme.json#/presets") is not JsonObject preset) continue;
            var mode = Str(preset["mode"]);
            if (mode == "") mode = defaultMode;
            if (!modes.TryGetValue(mode, out var modeLeaves))
            {
                Error("E_PRESET_MODE", $"preset '{presetId}' references unknown mode '{mode}'", $"presets/{presetId}.json#/mode");
                continue;
            }
            var merged = new Dictionary<string, JsonObject>(baseLeaves, StringComparer.Ordinal);
            foreach (var kv in modeLeaves) merged[kv.Key] = kv.Value;
            if (preset["tokens"] is JsonObject ptokens)
            {
                foreach (var kv in ptokens)
                {
                    if (kv.Value is JsonObject leaf && ValidateLeaf(kv.Key, leaf, $"presets/{presetId}.json#/tokens/{kv.Key}"))
                        merged[kv.Key] = leaf;
                }
            }
            var resolved = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
            foreach (var key in merged.Keys)
            {
                var v = ResolveToken(key, merged, new HashSet<string>(), $"presets/{presetId}.json#/tokens/{key}", out var ok);
                if (ok) resolved[key] = v;
            }
            _m.TokensByPreset[presetId] = resolved;
        }
    }

    private Dictionary<string, JsonObject> ReadTokenLeaves(string relPath, out bool ok)
    {
        ok = false;
        var result = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        if (ReadJson(relPath, relPath) is not JsonObject obj)
        {
            Error("E_SRC_PATH", $"token file not found or not an object: {relPath}", relPath);
            return result;
        }
        foreach (var kv in obj)
        {
            if (kv.Value is not JsonObject leaf) { Error("E_CMP_TOKEN_UNRESOLVED", $"token '{kv.Key}' must be an object", $"{relPath}#/{kv.Key}"); continue; }
            if (!ValidateLeaf(kv.Key, leaf, $"{relPath}#/{kv.Key}")) continue;
            result[kv.Key] = leaf;
        }
        ok = true;
        return result;
    }

    private bool ValidateLeaf(string key, JsonObject leaf, string sourceRef)
    {
        if (leaf["$ref"] is not null)
        {
            if (leaf.Count != 1 || Str(leaf["$ref"]).Length == 0)
                Error("E_CMP_TOKEN_UNRESOLVED", $"token '{key}' has an invalid $ref", sourceRef);
            return true;
        }
        var type = Str(leaf["$type"]);
        if (type == "" || leaf["$value"] is null)
        {
            Error("E_CMP_TOKEN_UNRESOLVED", $"token '{key}' needs $type/$value or $ref", sourceRef);
            return false;
        }
        var value = leaf["$value"];
        var good = type switch
        {
            "color" => Regex.IsMatch(Str(value), "^#[0-9A-Fa-f]{6}([0-9A-Fa-f]{2})?$"),
            "font" or "string" => Str(value).Length > 0,
            "number" => Num(value) != null,
            "duration" => Regex.IsMatch(Str(value), "^[0-9]+(ms|s)$"),
            _ => false,
        };
        if (!good) Error("E_CMP_TOKEN_TYPE", $"token '{key}' value does not match type '{type}'", sourceRef);
        return good;
    }

    private JsonNode? ResolveToken(string key, Dictionary<string, JsonObject> map, HashSet<string> stack, string sourceRef, out bool ok)
    {
        ok = false;
        if (!map.TryGetValue(key, out var leaf))
        {
            Error("E_CMP_TOKEN_UNRESOLVED", $"token reference '{key}' is unresolved", sourceRef);
            return null;
        }
        var refKey = Str(leaf["$ref"]);
        if (refKey != "")
        {
            if (!stack.Add(key))
            {
                Error("E_CMP_TOKEN_CYCLE", $"token cycle includes '{key}'", sourceRef);
                return null;
            }
            var v = ResolveToken(refKey, map, stack, sourceRef, out ok);
            stack.Remove(key);
            return v;
        }
        ok = true;
        return leaf["$value"]?.DeepClone();
    }

    private void ReadComponents(JsonObject t)
    {
        if (t["components"] is not JsonArray arr) return;
        foreach (var idNode in arr)
        {
            var id = Str(idNode);
            if (id == "") continue;
            if (!Regex.IsMatch(id, ThemecConstants.ComponentIdRegex))
                Error("E_SRC_ID", $"componentId '{id}' is invalid", "theme.json#/components");
            var rel = $"components/{id}.json";
            if (ReadJson(rel, rel) is not JsonObject c) { Error("E_SRC_SCHEMA", $"component '{id}' missing", rel); continue; }
            if (Str(c["componentId"]) != id) Error("E_SRC_SCHEMA", $"component file id mismatch for '{id}'", rel);
            var surface = Str(c["surface"]);
            if (!ThemecConstants.Surfaces.Contains(surface)) Error("E_SRC_SCHEMA", $"component '{id}' has unknown surface '{surface}'", rel);
            if (surface == "widgets" && !ThemecConstants.WidgetKinds.Contains(Str(c["kind"])))
                Error("E_SRC_SCHEMA", $"component '{id}' has unsupported widget kind '{Str(c["kind"])}'", rel);
            _m.Components[id] = c;
        }
    }

    private void ReadSurfaces(JsonObject t)
    {
        if (t["surfaces"] is not JsonArray surfaces || surfaces.Count == 0)
        {
            Error("E_SRC_SCHEMA", "surfaces[] is required", "theme.json#/surfaces");
            return;
        }
        var seen = new HashSet<string>();
        for (var i = 0; i < surfaces.Count; i++)
        {
            var sref = $"theme.json#/surfaces/{i}";
            if (surfaces[i] is not JsonObject entry) { Error("E_SRC_SCHEMA", "surface entry must be an object", sref); continue; }
            var surface = Str(entry["surface"]);
            if (!ThemecConstants.Surfaces.Contains(surface)) { Error("E_SRC_SCHEMA", $"unknown surface '{surface}'", sref); continue; }
            if (!seen.Add(surface)) { Error("E_SRC_SCHEMA", $"duplicate surface '{surface}'", sref); continue; }
            var specPath = SafePath(entry["spec"]);
            if (specPath == "") { Error("E_SRC_PATH", "surface spec path invalid", sref + "/spec"); continue; }
            if (ReadJson(specPath, sref + "/spec") is not JsonObject spec) { Error("E_SRC_PATH", $"surface spec missing: {specPath}", sref); continue; }
            if (Str(spec["surface"]) != surface) Error("E_SRC_SCHEMA", $"spec surface mismatch for '{surface}'", specPath);
            var sm = new SurfaceModel
            {
                Surface = surface, Required = entry["required"] is JsonValue rv && rv.TryGetValue<bool>(out var rb) && rb,
                Spec = spec, SpecPath = specPath,
            };
            if (spec["requirements"] is JsonArray reqs)
            {
                foreach (var rn in reqs)
                {
                    if (rn is not JsonObject ro) continue;
                    var req = new RequirementModel { Capability = Str(ro["capability"]), Range = Str(ro["range"]) is { Length: > 0 } rg ? rg : "^1.0", Need = Str(ro["need"]) };
                    if (req.Need == "") req.Need = "required";
                    if (!ThemecConstants.NeedValues.Contains(req.Need)) Error("E_SRC_SCHEMA", $"invalid need '{req.Need}'", specPath);
                    if (!Regex.IsMatch(req.Capability, ThemecConstants.CapabilityRegex)) Error("E_SRC_SCHEMA", $"invalid capability id '{req.Capability}'", specPath);
                    if (!ThemecConstants.KnownCapabilities.Contains(req.Capability))
                        Error("E_CMP_CAPABILITY_UNKNOWN", $"unknown capability '{req.Capability}'", specPath);
                    sm.Requirements.Add(req);
                }
            }
            if (spec["components"] is JsonArray comps)
                sm.Components = comps.Select(Str).Where(x => x.Length > 0).ToList();
            foreach (var cid in sm.Components)
                if (!_m.Components.ContainsKey(cid)) Error("E_CMP_COMPONENT_MISSING", $"surface '{surface}' references missing component '{cid}'", specPath);
            _m.Surfaces.Add(sm);
        }
    }

    private void ReadAssets(JsonObject t)
    {
        var rel = SafePath(t["assets"]);
        if (rel == "") { Error("E_SRC_PATH", "assets path invalid", "theme.json#/assets"); return; }
        if (ReadJson(rel, rel) is not JsonObject assets) { Error("E_SRC_PATH", $"assets file missing: {rel}", rel); return; }
        foreach (var (alias, node) in assets)
        {
            if (!Regex.IsMatch(alias, ThemecConstants.AssetAliasRegex)) Error("E_SRC_ID", $"asset alias '{alias}' invalid", rel);
            if (node is not JsonObject a) { Error("E_SRC_SCHEMA", $"asset '{alias}' must be an object", rel); continue; }
            var path = SafePath(a["path"]);
            if (path == "" || !File.Exists(Full(path))) { Error("E_ASSET_MISSING", $"asset '{alias}' file missing or unsafe: {a["path"]}", rel); continue; }
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (!ThemecConstants.AllowedMediaExtensions.Contains(ext)) { Error("E_ASSET_UNSAFE", $"asset '{alias}' has unsupported extension '{ext}'", rel); continue; }
            if (IsReparsePoint(path)) { Error("E_ASSET_UNSAFE", $"asset '{alias}' is a reparse point", rel); continue; }
            var bytes = File.ReadAllBytes(Full(path));
            var sha = Canonical.HashHex(bytes);
            _m.Assets[alias] = a;
            _m.AssetSha[alias] = sha;
            _m.AssetPaths[alias] = path;
        }
    }

    private void ReadOptions(JsonObject t)
    {
        var rel = SafePath(t["options"]);
        if (rel == "") { Error("E_SRC_PATH", "options path invalid", "theme.json#/options"); return; }
        if (ReadJson(rel, rel) is not JsonArray opts) { Error("E_SRC_PATH", $"options file missing: {rel}", rel); return; }
        for (var i = 0; i < opts.Count; i++)
        {
            var sref = $"{rel}#/{i}";
            if (opts[i] is not JsonObject o) { Error("E_SRC_SCHEMA", "option must be an object", sref); continue; }
            var id = Str(o["id"]);
            if (!Regex.IsMatch(id, ThemecConstants.OptionIdRegex) || id.Length > 64)
            {
                Error("E_SRC_ID", $"option id '{id}' invalid", sref);
                continue;
            }
            if (_m.Options.ContainsKey(id)) { Error("E_SRC_ID", $"duplicate option '{id}'", sref); continue; }
            var type = Str(o["type"]);
            if (!ThemecConstants.OptionTypes.Contains(type)) { Error("E_SRC_SCHEMA", $"option '{id}' has invalid type '{type}'", sref); continue; }
            if (o["target"] is not JsonObject target || !ThemecConstants.Surfaces.Contains(Str(target["surface"])))
            {
                Error("E_SRC_SCHEMA", $"option '{id}' target.surface is invalid", sref);
                continue;
            }
            var surface = Str(target["surface"]);
            if (!_m.Surfaces.Any(s => s.Surface == surface)) { Error("E_OPTION_TARGET", $"option '{id}' targets surface not in theme: {surface}", sref); continue; }
            var comp = Str(target["component"]);
            if (comp != "" && !_m.Components.ContainsKey(comp)) { Error("E_OPTION_TARGET", $"option '{id}' targets missing component '{comp}'", sref); continue; }
            var applyMode = Str(o["applyMode"]) is { Length: > 0 } am ? am : "in-place";
            if (!ThemecConstants.ApplyModes.Contains(applyMode)) Error("E_SRC_SCHEMA", $"option '{id}' applyMode invalid", sref);
            if (o["layoutEdit"] is JsonValue le && le.TryGetValue<bool>(out var leb) && leb && type != "geometry")
                Error("E_SRC_SCHEMA", $"option '{id}' layoutEdit only allowed for geometry", sref);
            if (!ValidateOptionValue(o, o["default"], out var msg))
                Error("E_OPTION_DEFAULT", $"option '{id}' default invalid: {msg}", sref + "/default");
            _m.Options[id] = o;
            _m.OptionOrder.Add(id);
        }
    }

    private void ReadPresets(JsonObject t)
    {
        if (!_m.PresetOrder.Contains(_m.DefaultPreset)) Error("E_PRESET_DEFAULT", $"defaultPreset '{_m.DefaultPreset}' not listed", "theme.json#/defaultPreset");
        foreach (var id in _m.PresetOrder)
        {
            var rel = $"presets/{id}.json";
            if (!Regex.IsMatch(id, ThemecConstants.PresetIdRegex)) { Error("E_SRC_ID", $"preset id '{id}' invalid", rel); continue; }
            if (ReadJson(rel, rel) is not JsonObject p) { Error("E_PRESET_MISSING", $"preset file missing: {rel}", rel); continue; }
            if (Str(p["id"]) != id) Error("E_SRC_SCHEMA", $"preset id mismatch in {rel}", rel);
            if (p["options"] is JsonObject po)
            {
                foreach (var (optId, val) in po)
                {
                    if (!_m.Options.TryGetValue(optId, out var opt)) { Error("E_PRESET_OPTION_UNKNOWN", $"preset '{id}' has unknown option '{optId}'", rel); continue; }
                    if (!ValidateOptionValue(opt, val, out var msg)) Error("E_PRESET_OPTION_INVALID", $"preset '{id}' option '{optId}' invalid: {msg}", rel);
                }
            }
            _m.Presets[id] = p;
        }
    }

    private void ReadPreviews(JsonObject t)
    {
        if (t["previews"] is not JsonObject pv || pv["cover"] is null) return;
        var cover = SafePath(pv["cover"]);
        if (cover == "" || !File.Exists(Full(cover))) { Error("E_SRC_PATH", $"previews.cover missing or unsafe: {pv["cover"]}", "theme.json#/previews/cover"); return; }
        if (!ThemecConstants.AllowedPreviewExtensions.Contains(Path.GetExtension(cover).ToLowerInvariant()))
        {
            Error("E_SRC_PATH", "previews.cover extension not allowed", "theme.json#/previews/cover");
            return;
        }
        _m.CoverPath = cover;
    }

    private void CheckCapabilities(JsonObject t)
    {
        var routes = new Dictionary<string, List<(string RouteId, string Provider, string[] Caps)>>();
        routes["wallpaper"] = new() { ("static", "wallpaper.native", new[] { "wallpaper.image" }) };
        routes["widgets"] = new() { ("native", "widgets.native", new[] { "widgets.clock", "widgets.date", "widgets.text.static", "widgets.system.cpu", "widgets.system.memory" }) };
        routes["input"] = new() { ("weasel", "input.weasel", new[] { "input.candidate.color", "input.candidate.font", "input.candidate.geometry", "input.candidate.layout", "input.candidate.icon" }) };
        routes["pet"] = new();
        var active = new List<SurfaceModel>();
        foreach (var sm in _m.Surfaces)
        {
            var reqd = sm.Requirements.Where(r => r.Need == "required").Select(r => r.Capability).ToList();
            var candidates = routes[sm.Surface].Where(r => reqd.All(c => r.Caps.Contains(c))).ToList();
            if (candidates.Count == 0)
            {
                if (sm.Required)
                {
                    Error("E_CMP_CAPABILITY_UNAVAILABLE", $"required surface '{sm.Surface}' has no route satisfying [{string.Join(", ", reqd)}]", sm.SpecPath);
                }
                else
                {
                    Warn("W_CMP_OPTIONAL_SURFACE_DROPPED", $"optional surface '{sm.Surface}' dropped: no route satisfies [{string.Join(", ", reqd)}]", sm.SpecPath);
                }
                continue;
            }
            var first = candidates[0];
            foreach (var r in sm.Requirements.Where(r => r.Need == "preferred"))
            {
                if (routes[sm.Surface].Any(rt => rt.Caps.Contains(r.Capability))) continue;
                Warn("W_CMP_CAPABILITY_FALLBACK", $"preferred capability '{r.Capability}' unavailable on target; using available route (first route '{first.RouteId}')", sm.SpecPath);
            }
            foreach (var r in sm.Requirements.Where(r => r.Need == "optional"))
            {
                if (routes[sm.Surface].Any(rt => rt.Caps.Contains(r.Capability))) continue;
                Warn("W_CMP_CAPABILITY_OPTIONAL_DROPPED", $"optional capability '{r.Capability}' unavailable; dropped", sm.SpecPath);
            }
            var reqs = new List<string>();
            foreach (var c in reqd)
            {
                var r = sm.Requirements.FirstOrDefault(x => x.Capability == c);
                reqs.Add($"{c}@{r?.Range ?? "^1.0"}");
            }
            sm.Routes.Add(new RouteModel
            {
                RouteId = first.RouteId, ProviderId = first.Provider, ProviderVersion = "0.1.0", Requires = reqs,
                PolicyOnMissing = "fail", PolicyOnRuntimeFailure = "rollback",
            });
            active.Add(sm);
        }
        _m.Surfaces = active;
        if (t["capabilities"] is JsonObject caps)
        {
            foreach (var need in new[] { "require", "prefer" })
            {
                if (caps[need] is not JsonArray arr) continue;
                foreach (var n in arr)
                {
                    if (n is not JsonObject co) continue;
                    var cap = Str(co["capability"]);
                    if (!ThemecConstants.KnownCapabilities.Contains(cap)) { Error("E_CMP_CAPABILITY_UNKNOWN", $"unknown global capability '{cap}'", $"theme.json#/capabilities/{need}"); continue; }
                    var available = routes.Values.SelectMany(x => x).Any(r => r.Caps.Contains(cap));
                    if (need == "require" && !available) Error("E_CMP_CAPABILITY_UNAVAILABLE", $"required global capability '{cap}' unavailable", "theme.json#/capabilities/require");
                    if (need == "prefer" && !available) Warn("W_CMP_CAPABILITY_FALLBACK", $"preferred global capability '{cap}' unavailable", "theme.json#/capabilities/prefer");
                }
            }
        }
    }

    private void CheckUsedAssets()
    {
        foreach (var sm in _m.Surfaces)
        {
            if (sm.Surface == "wallpaper" && sm.Spec["content"] is JsonObject content)
            {
                var kind = Str(content["kind"]);
                if (kind == "image")
                {
                    var alias = Str(content["asset"]);
                    if (!_m.Assets.ContainsKey(alias)) Error("E_ASSET_UNKNOWN", $"wallpaper content asset '{alias}' not found in assets.json", sm.SpecPath);
                }
            }
        }
    }

    private bool ValidateOptionValue(JsonObject option, JsonNode? value, out string error)
    {
        error = "";
        var type = Str(option["type"]);
        switch (type)
        {
            case "boolean":
                if (value is not JsonValue bv || !bv.TryGetValue<bool>(out _)) { error = "expected boolean"; return false; }
                break;
            case "enum":
                if (option["constraints"]?["values"] is not JsonArray ev || ev.All(v => Str(v) != Str(value))) { error = "not in allowed enum values"; return false; }
                break;
            case "number":
                if (Num(value) is not double nd) { error = "expected number"; return false; }
                if (!CheckNumeric(option, nd, out error)) return false;
                break;
            case "integer":
                if (Num(value) is not double n || n != Math.Round(n)) { error = "expected integer"; return false; }
                if (!CheckNumeric(option, n, out error)) return false;
                break;
            case "string":
                if (value is not JsonValue sv || !sv.TryGetValue<string>(out var s)) { error = "expected string"; return false; }
                if (option["constraints"]?["maxLength"] is JsonValue ml && ml.TryGetValue<int>(out var maxLen) && s.Length > maxLen) { error = "too long"; return false; }
                break;
            case "color":
                if (!Regex.IsMatch(Str(value), "^#[0-9A-Fa-f]{6}([0-9A-Fa-f]{2})?$")) { error = "expected #RRGGBB color"; return false; }
                break;
            case "assetRef":
                if (!_m.Assets.ContainsKey(Str(value))) { error = $"unknown asset alias '{Str(value)}'"; return false; }
                break;
            case "geometry":
                if (!ValidateGeometry(value, out error)) return false;
                break;
            default:
                error = "unsupported option type";
                return false;
        }
        return true;
    }

    private static bool CheckNumeric(JsonObject option, double val, out string error)
    {
        error = "";
        var constraints = option["constraints"] as JsonObject;
        if (constraints?["min"] is { } min && Num(min) is double lo && val < lo) { error = "below min"; return false; }
        if (constraints?["max"] is { } max && Num(max) is double hi && val > hi) { error = "above max"; return false; }
        if (constraints?["step"] is { } step && Num(step) is double st && st > 0 && Math.Abs((val / st) - Math.Round(val / st)) > 1e-9) { error = "not on step"; return false; }
        return true;
    }

    private static bool ValidateGeometry(JsonNode? value, out string error)
    {
        error = "";
        if (value is not JsonObject g) { error = "geometry must be an object"; return false; }
        var anchors = new[] { "top-left", "top-center", "top-right", "center-left", "center", "center-right", "bottom-left", "bottom-center", "bottom-right" };
        if (Str(g["displayId"]) != "primary") { error = "displayId must be 'primary'"; return false; }
        if (!anchors.Contains(Str(g["anchor"]))) { error = "anchor invalid"; return false; }
        if (g["offset"] is not JsonObject off || Num(off["x"]) == null || Num(off["y"]) == null || Str(off["unit"]) != "px") { error = "offset {x,y,unit:'px'} required"; return false; }
        if (g["opacity"] is not { } opv || Num(opv) is not double op || op < 0 || op > 1) { error = "opacity must be 0..1"; return false; }
        if (g["size"] is { } sz)
        {
            if (sz is not JsonObject so || Num(so["width"]) is not double w || Num(so["height"]) is not double h || w <= 0 || h <= 0 || Str(so["unit"]) != "px")
            { error = "size must be {width,height,unit:'px'} positive"; return false; }
        }
        if (g["scale"] is { } sc && (Num(sc) is not double sv || sv < 0.25 || sv > 4)) { error = "scale must be 0.25..4"; return false; }
        if (g["facing"] is { } fc && Str(fc) is not ("left" or "right")) { error = "facing must be left|right"; return false; }
        return true;
    }

    private JsonNode? ReadJson(string rel, string sourceRef)
    {
        if (!TryFull(rel, out var full))
        {
            Error("E_SRC_PATH", $"path is unsafe or outside workspace: {rel}", sourceRef);
            return null;
        }
        if (!File.Exists(full))
        {
            Error("E_SRC_PATH", $"file not found: {rel}", sourceRef);
            return null;
        }
        try
        {
            return JsonNode.Parse(File.ReadAllText(full), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        }
        catch (Exception ex)
        {
            Error("E_SRC_JSON", $"invalid JSON in {rel}: {ex.Message}", sourceRef);
            return null;
        }
    }

    private bool TryFull(string rel, out string full)
    {
        full = "";
        var safe = SafePath(rel);
        if (safe == "") return false;
        try
        {
            full = Path.GetFullPath(Path.Combine(_m.Root, safe.Replace('/', Path.DirectorySeparatorChar)));
            var rootPrefix = _m.Root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return full.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private string Full(string rel) => Path.GetFullPath(Path.Combine(_m.Root, rel.Replace('/', Path.DirectorySeparatorChar)));

    private bool IsReparsePoint(string rel)
    {
        var parts = rel.Split('/');
        var cur = _m.Root;
        foreach (var part in parts)
        {
            cur = Path.Combine(cur, part);
            try { if ((File.GetAttributes(cur) & FileAttributes.ReparsePoint) != 0) return true; } catch { return true; }
        }
        return false;
    }

    private static string SafePath(JsonNode? n) => Canonical.SafeRelative(Str(n));

    private static string Str(JsonNode? n)
    {
        if (n is JsonValue v && v.TryGetValue<string>(out var s)) return s;
        return "";
    }

    private static double? Num(JsonNode? n)
    {
        if (n is JsonValue v)
        {
            if (v.TryGetValue<double>(out var d)) return d;
            if (v.TryGetValue<long>(out var l)) return l;
        }
        return null;
    }

    private void Error(string code, string message, string? sourceRef = null) =>
        _m.Diagnostics.Add(new Diagnostic { Severity = "error", Code = code, Message = message, SourceRef = sourceRef });

    private void Warn(string code, string message, string? sourceRef = null)
    {
        var d = new Diagnostic { Severity = "warning", Code = code, Message = message, SourceRef = sourceRef };
        _m.Diagnostics.Add(d);
        _m.Warnings.Add(d);
    }
}

using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace ThemePack.Themec;

internal sealed class BuildResult
{
    public bool Ok { get; set; }
    public string? Generation { get; set; }
    public string? OutPath { get; set; }
    public string? ZipSha256 { get; set; }
    public List<Diagnostic> Diagnostics { get; set; } = new();
    public List<string> Files { get; set; } = new();
}

/// <summary>Compiles a validated Source v0.1 into a deterministic ThemePack v0 directory or .themepack ZIP.</summary>
internal static class PackBuilder
{
    public static BuildResult Compile(string sourceDir, string outDir, string? irPath = null, bool force = true)
    {
        var result = new BuildResult();
        var (model, diagnostics) = SourceReader.Read(sourceDir);
        result.Diagnostics = diagnostics;
        if (model == null) { result.Ok = false; return result; }
        try
        {
            var fullOut = Path.GetFullPath(outDir);
            if (Directory.Exists(fullOut) && Directory.EnumerateFileSystemEntries(fullOut).Any())
            {
                if (!force) throw new InvalidOperationException($"output directory is not empty: {outDir}");
                Directory.Delete(fullOut, true);
            }
            Directory.CreateDirectory(fullOut);
            var files = BuildFiles(model, result);
            foreach (var kv in files)
            {
                var path = Path.Combine(fullOut, kv.Key.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, kv.Value);
            }
            if (!string.IsNullOrWhiteSpace(irPath))
            {
                File.WriteAllText(Path.GetFullPath(irPath), Canonical.Json(BuildIr(model)), new UTF8Encoding(false));
            }
            result.OutPath = fullOut;
            result.Files = files.Keys.ToList();
            var verify = PackVerifier.VerifyDirectory(fullOut);
            if (!verify.Ok)
            {
                result.Diagnostics.AddRange(verify.Diagnostics);
                result.Ok = false;
                return result;
            }
            result.Ok = true;
            result.Generation = verify.Generation;
            return result;
        }
        catch (Exception ex)
        {
            result.Diagnostics.Add(new Diagnostic { Severity = "error", Code = "E_CMP_BUILD", Message = ex.Message });
            result.Ok = false;
            return result;
        }
    }

    public static BuildResult Export(string sourceDir, string zipPath)
    {
        var temp = Path.Combine(Path.GetTempPath(), "themepack-export-" + Guid.NewGuid().ToString("N"));
        try
        {
            var build = Compile(sourceDir, temp, null, true);
            if (!build.Ok) return build;
            var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var rel in build.Files)
                files[rel] = File.ReadAllBytes(Path.Combine(temp, rel.Replace('/', Path.DirectorySeparatorChar)));
            Canonical.CreateDeterministicZip(files, zipPath);
            var verify = PackVerifier.VerifyZip(zipPath);
            build.Diagnostics.AddRange(verify.Diagnostics);
            build.Ok = verify.Ok;
            build.Generation = verify.Generation;
            build.OutPath = Path.GetFullPath(zipPath);
            build.ZipSha256 = Canonical.HashHex(File.ReadAllBytes(zipPath));
            return build;
        }
        catch (Exception ex)
        {
            return new BuildResult
            {
                Ok = false, Diagnostics = { new Diagnostic { Severity = "error", Code = "E_CMP_EXPORT", Message = ex.Message } },
            };
        }
        finally
        {
            try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
        }
    }

    private static SortedDictionary<string, byte[]> BuildFiles(ParsedSource m, BuildResult result)
    {
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        var presets = m.PresetOrder.Where(p => m.TokensByPreset.ContainsKey(p) && m.Presets.ContainsKey(p)).ToList();
        var planSurfaces = new JsonArray();
        var artifactHashes = new Dictionary<string, string>(StringComparer.Ordinal);
        var sourcemap = new JsonObject();
        var adapterVersions = new JsonObject();
        foreach (var preset in presets)
        {
            foreach (var sm in m.Surfaces)
            {
                var route = sm.Routes[0];
                var path = "";
                byte[] bytes;
                JsonObject map;
                switch (sm.Surface)
                {
                    case "wallpaper":
                        path = $"artifacts/wallpaper/native/static.{preset}.json";
                        (bytes, map) = BuildWallpaper(m, sm, preset, path);
                        break;
                    case "widgets":
                        path = $"artifacts/widgets/native/widgets.{preset}.json";
                        (bytes, map) = BuildWidgets(m, sm, preset, path);
                        break;
                    case "input":
                        path = $"artifacts/input/weasel/candidate.{preset}.yaml";
                        (bytes, map) = BuildInput(m, sm, preset, path);
                        break;
                    default:
                        continue;
                }
                files[path] = bytes;
                artifactHashes[path] = Canonical.HashHex(bytes);
                sourcemap[path] = map;
                adapterVersions[route.ProviderId] = route.ProviderVersion;
            }
        }
        foreach (var sm in m.Surfaces)
        {
            var lr = sm.Routes[0];
            var artifactsForPreset = new JsonObject();
            foreach (var preset in presets)
            {
                var path = sm.Surface switch
                {
                    "wallpaper" => $"artifacts/wallpaper/native/static.{preset}.json",
                    "widgets" => $"artifacts/widgets/native/widgets.{preset}.json",
                    "input" => $"artifacts/input/weasel/candidate.{preset}.yaml",
                    _ => "",
                };
                if (path == "") continue;
                var kind = sm.Surface switch { "wallpaper" => "wallpaper-native", "widgets" => "widgets-native", "input" => "input-weasel", _ => "" };
                artifactsForPreset[preset] = new JsonArray(new JsonObject
                {
                    ["kind"] = kind, ["path"] = path, ["sha256"] = artifactHashes[path],
                });
            }
            var reqs = new JsonArray();
            foreach (var r in sm.Requirements) reqs.Add(new JsonObject { ["capability"] = r.Capability, ["range"] = r.Range, ["need"] = r.Need });
            var routes = new JsonArray(new JsonObject
            {
                ["routeId"] = lr.RouteId, ["priority"] = 0,
                ["requires"] = new JsonArray(lr.Requires.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),
                ["provider"] = new JsonObject { ["id"] = lr.ProviderId, ["version"] = lr.ProviderVersion },
                ["artifacts"] = artifactsForPreset,
                ["policy"] = new JsonObject { ["onMissing"] = lr.PolicyOnMissing, ["onRuntimeFailure"] = lr.PolicyOnRuntimeFailure },
            });
            var comps = new JsonArray();
            if (sm.Surface == "widgets") foreach (var c in sm.Components) comps.Add(c);
            planSurfaces.Add(new JsonObject
            {
                ["surface"] = sm.Surface, ["required"] = sm.Required, ["components"] = comps,
                ["requirements"] = reqs, ["routes"] = routes,
                ["policy"] = new JsonObject { ["onMissing"] = "fail", ["onRuntimeFailure"] = "rollback" },
            });
        }
        var assetsIndex = BuildAssets(m, files, result);
        files["assets/index.json"] = Encoding.UTF8.GetBytes(Canonical.Json(assetsIndex));
        if (m.CoverPath != null)
        {
            files["previews/cover.png"] = File.ReadAllBytes(Path.Combine(m.Root, m.CoverPath.Replace('/', Path.DirectorySeparatorChar)));
        }
        files["sourcemap.json"] = Encoding.UTF8.GetBytes(Canonical.Json(new JsonObject
        {
            ["sourcemapVersion"] = "1", ["artifacts"] = sourcemap,
        }));
        var warnings = new JsonArray(m.Warnings.Select(w => (JsonNode?)JsonValue.Create($"{w.Code}: {w.Message}")).ToArray());
        var bindings = BuildBindings(m, presets);
        var target = new JsonObject
        {
            ["os"] = "windows", ["arch"] = "x64", ["minBuild"] = 26300, ["catalog"] = ThemecConstants.CatalogId,
        };
        var plan = new JsonObject
        {
            ["planVersion"] = ThemecConstants.PlanVersion, ["themeId"] = m.ThemeId, ["generation"] = "",
            ["presets"] = new JsonArray(presets.Select(p => (JsonNode?)JsonValue.Create(p)).ToArray()),
            ["defaultPreset"] = m.DefaultPreset, ["target"] = target,
            ["surfaces"] = planSurfaces, ["optionBindings"] = bindings, ["extensions"] = new JsonArray(), ["warnings"] = warnings,
        };
        var capsRequired = new JsonArray();
        var capsPreferred = new JsonArray();
        if (m.Theme["capabilities"] is JsonObject caps)
        {
            foreach (var n in caps["require"] as JsonArray ?? new JsonArray())
                if (n is JsonObject r) capsRequired.Add(new JsonObject { ["capability"] = r["capability"]?.DeepClone(), ["range"] = r["range"]?.DeepClone() });
            foreach (var n in caps["prefer"] as JsonArray ?? new JsonArray())
                if (n is JsonObject r) capsPreferred.Add(new JsonObject { ["capability"] = r["capability"]?.DeepClone(), ["range"] = r["range"]?.DeepClone() });
        }
        var manifest = new JsonObject
        {
            ["manifestVersion"] = ThemecConstants.ManifestVersion, ["themeId"] = m.ThemeId, ["themeVersion"] = m.ThemeVersion,
            ["sourceSchemaVersion"] = ThemecConstants.SourceSchemaVersion,
            ["metadata"] = m.Metadata.DeepClone(), ["compat"] = m.Compat.DeepClone(), ["target"] = target.DeepClone(),
            ["capabilities"] = new JsonObject { ["required"] = capsRequired, ["preferred"] = capsPreferred },
            ["presets"] = new JsonArray(presets.Select(p => (JsonNode?)JsonValue.Create(p)).ToArray()),
            ["defaultPreset"] = m.DefaultPreset,
            ["previews"] = m.CoverPath != null ? new JsonArray("previews/cover.png") : new JsonArray(),
            ["generation"] = "",
            ["build"] = new JsonObject
            {
                ["compilerVersion"] = ThemecConstants.CompilerVersion,
                ["catalogDigest"] = CatalogDigest(),
                ["adapterVersions"] = adapterVersions,
            },
        };
        var generation = ComputeGeneration(manifest, plan, files);
        plan["generation"] = generation;
        manifest["generation"] = generation;
        files["plan.json"] = Encoding.UTF8.GetBytes(Canonical.Json(plan));
        files["manifest.json"] = Encoding.UTF8.GetBytes(Canonical.Json(manifest));
        var integrityFiles = new JsonArray();
        foreach (var kv in files)
        {
            integrityFiles.Add(new JsonObject
            {
                ["path"] = kv.Key, ["size"] = kv.Value.Length, ["sha256"] = Canonical.HashHex(kv.Value),
            });
        }
        files["integrity.json"] = Encoding.UTF8.GetBytes(Canonical.Json(new JsonObject
        {
            ["integrityVersion"] = "1", ["generation"] = generation, ["files"] = integrityFiles,
        }));
        return files;
    }

    private static JsonArray BuildBindings(ParsedSource m, List<string> presets)
    {
        var bindings = new JsonArray();
        foreach (var optId in m.OptionOrder)
        {
            var opt = m.Options[optId];
            var target = opt["target"]!.AsObject();
            var surface = target["surface"]!.GetValue<string>();
            var sm = m.Surfaces.FirstOrDefault(s => s.Surface == surface);
            if (sm == null) continue;
            var route = sm.Routes[0];
            var pointer = optId switch
            {
                "wallpaper.fit" => "/fit",
                "input.candidate.font-size" => "/font/size",
                _ when optId.EndsWith(".geometry") => $"/widgets/{ComponentIndex(m, sm, optId)}/geometry",
                _ when optId.EndsWith(".show-seconds") => $"/widgets/{ComponentIndex(m, sm, optId)}/props/showSeconds",
                _ => "/",
            };
            var targets = new JsonArray();
            foreach (var preset in presets)
            {
                var path = surface switch
                {
                    "wallpaper" => $"artifacts/wallpaper/native/static.{preset}.json",
                    "widgets" => $"artifacts/widgets/native/widgets.{preset}.json",
                    "input" => $"artifacts/input/weasel/candidate.{preset}.yaml",
                    _ => "",
                };
                if (path == "") continue;
                targets.Add(new JsonObject
                {
                    ["routeId"] = route.RouteId, ["presetId"] = preset, ["artifactPath"] = path, ["pointer"] = pointer,
                });
            }
            bindings.Add(new JsonObject
            {
                ["optionId"] = optId, ["applyMode"] = opt["applyMode"]?.GetValue<string>() ?? "in-place", ["targets"] = targets,
            });
        }
        return bindings;
    }

    private static int ComponentIndex(ParsedSource m, SurfaceModel sm, string optionId)
    {
        var comps = sm.Surface == "widgets" ? sm.Components : new List<string>();
        var matched = comps.FindIndex(c => optionId.StartsWith($"widgets.{c}.", StringComparison.Ordinal));
        return Math.Max(0, matched);
    }

    private static (byte[] Bytes, JsonObject Map) BuildWallpaper(ParsedSource m, SurfaceModel sm, string preset, string path)
    {
        var content = sm.Spec["content"] as JsonObject ?? new JsonObject();
        var alias = content["asset"]?.GetValue<string>() ?? "";
        var sha = m.AssetSha.GetValueOrDefault(alias, "");
        var fit = OptionValue(m, preset, "wallpaper.fit")?.GetValue<string>() ?? content["fit"]?.GetValue<string>() ?? "cover";
        var obj = new JsonObject
        {
            ["kind"] = "wallpaper-native", ["artifactVersion"] = "1", ["surface"] = "wallpaper", ["route"] = "static", ["preset"] = preset,
            ["type"] = "image", ["asset"] = "sha256:" + sha, ["assetAlias"] = alias, ["fit"] = fit,
            ["tokens"] = new JsonObject
            {
                ["surfaceBg"] = Token(m, preset, "color.surface.bg")?.DeepClone(),
                ["surfaceFg"] = Token(m, preset, "color.surface.fg")?.DeepClone(),
                ["accent"] = Token(m, preset, "color.accent")?.DeepClone(),
            },
        };
        var map = new JsonObject
        {
            ["/asset"] = "assets.json#" + alias, ["/fit"] = "options.json#" + "wallpaper.fit",
            ["/tokens/surfaceBg"] = "tokens/base.json#color.surface.bg",
            ["/tokens/accent"] = "tokens/base.json#color.accent",
        };
        return (Encoding.UTF8.GetBytes(Canonical.Json(obj)), map);
    }

    private static (byte[] Bytes, JsonObject Map) BuildWidgets(ParsedSource m, SurfaceModel sm, string preset, string path)
    {
        var widgets = new JsonArray();
        var map = new JsonObject();
        var idx = 0;
        foreach (var cid in sm.Components)
        {
            if (!m.Components.TryGetValue(cid, out var comp)) continue;
            var props = (comp["props"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            var showSeconds = OptionValue(m, preset, $"widgets.{cid}.show-seconds");
            if (showSeconds is JsonValue sb && sb.TryGetValue<bool>(out var show)) props["showSeconds"] = show;
            var geometry = OptionValue(m, preset, $"widgets.{cid}.geometry")?.DeepClone();
            widgets.Add(new JsonObject
            {
                ["componentId"] = cid, ["kind"] = comp["kind"]?.DeepClone(), ["props"] = props,
                ["geometry"] = geometry, ["update"] = comp["update"]?.DeepClone(),
                ["style"] = new JsonObject
                {
                    ["foreground"] = Token(m, preset, "color.surface.fg")?.DeepClone(), ["surface"] = Token(m, preset, "color.surface.bg")?.DeepClone(),
                    ["accent"] = Token(m, preset, "color.accent")?.DeepClone(), ["fontFamily"] = Token(m, preset, "typography.font.family")?.DeepClone(),
                    ["radius"] = Token(m, preset, "radius.card")?.DeepClone(),
                },
            });
            map[$"/widgets/{idx}/props"] = $"components/{cid}.json#/props";
            map[$"/widgets/{idx}/geometry"] = $"options.json#widgets.{cid}.geometry";
            map[$"/widgets/{idx}/style/accent"] = "tokens/base.json#color.accent";
            idx++;
        }
        var obj = new JsonObject
        {
            ["kind"] = "widgets-native", ["artifactVersion"] = "1", ["surface"] = "widgets", ["preset"] = preset,
            ["widgets"] = widgets, ["cost"] = new JsonObject { ["defaultLightweight"] = true, ["animation"] = false },
        };
        return (Encoding.UTF8.GetBytes(Canonical.Json(obj)), map);
    }

    private static (byte[] Bytes, JsonObject Map) BuildInput(ParsedSource m, SurfaceModel sm, string preset, string path)
    {
        var cand = sm.Spec["candidate"] as JsonObject ?? new JsonObject();
        var bg = Hex(Token(m, preset, "color.candidate.bg"));
        var hl = Hex(Token(m, preset, "color.candidate.highlight"));
        var txt = Hex(Token(m, preset, "color.candidate.text"));
        var family = Token(m, preset, "typography.font.family")?.GetValue<string>() ?? "Microsoft YaHei UI";
        var size = OptionValue(m, preset, "input.candidate.font-size")?.GetValue<double>() ?? 16;
        var layout = cand["layout"]?.GetValue<string>() ?? "horizontal";
        var radius = Token(m, preset, "radius.card")?.GetValue<double>() ?? 12;
        var sb = new StringBuilder();
        sb.AppendLine("# Generated by ThemePack themec v0.1.0. Do not edit.");
        sb.AppendLine($"kind: input-weasel");
        sb.AppendLine($"artifactVersion: \"1\"");
        sb.AppendLine($"surface: input");
        sb.AppendLine($"route: weasel");
        sb.AppendLine($"preset: {preset}");
        sb.AppendLine("style:");
        sb.AppendLine("  color:");
        sb.AppendLine($"    candidate_background: \"{bg}\"");
        sb.AppendLine($"    candidate_highlight: \"{hl}\"");
        sb.AppendLine($"    candidate_text: \"{txt}\"");
        sb.AppendLine("  font:");
        sb.AppendLine($"    family: \"{family.Replace("\"", "\\\"")}\"");
        sb.AppendLine($"    size: {size.ToString("0.###", CultureInfo.InvariantCulture)}");
        sb.AppendLine("  layout:");
        sb.AppendLine($"    orientation: {layout}");
        sb.AppendLine($"    corner_radius: {radius.ToString("0.###", CultureInfo.InvariantCulture)}");
        var map = new JsonObject
        {
            ["/color/candidate_background"] = "tokens/base.json#color.candidate.bg",
            ["/color/candidate_highlight"] = "tokens/base.json#color.candidate.highlight",
            ["/color/candidate_text"] = "tokens/base.json#color.candidate.text",
            ["/font/family"] = "tokens/base.json#typography.font.family",
            ["/font/size"] = "options.json#input.candidate.font-size",
        };
        return (new UTF8Encoding(false).GetBytes(sb.ToString().Replace("\r\n", "\n")), map);
    }

    private static JsonObject BuildAssets(ParsedSource m, SortedDictionary<string, byte[]> files, BuildResult result)
    {
        var used = new List<string>();
        foreach (var sm in m.Surfaces)
        {
            if (sm.Surface == "wallpaper" && sm.Spec["content"] is JsonObject content && content["asset"]?.GetValue<string>() is { Length: > 0 } alias)
                used.Add(alias);
        }
        used = used.Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
        var index = new JsonObject { ["assetsVersion"] = "1", ["assets"] = new JsonObject() };
        var assets = index["assets"]!.AsObject();
        foreach (var alias in used)
        {
            if (!m.Assets.TryGetValue(alias, out var a)) continue;
            var sha = m.AssetSha[alias];
            var ext = Path.GetExtension(m.AssetPaths[alias]).ToLowerInvariant();
            var packPath = $"assets/sha256/{sha[..2]}/{sha}{ext}";
            files[packPath] = File.ReadAllBytes(Path.Combine(m.Root, m.AssetPaths[alias].Replace('/', Path.DirectorySeparatorChar)));
            var entry = new JsonObject
            {
                ["mediaType"] = a["mediaType"]?.DeepClone(), ["size"] = files[packPath].Length, ["sha256"] = sha,
            };
            if (a["width"] != null) entry["width"] = a["width"]!.DeepClone();
            if (a["height"] != null) entry["height"] = a["height"]!.DeepClone();
            if (a["license"] != null) entry["license"] = a["license"]!.DeepClone();
            assets["sha256:" + sha] = entry;
        }
        foreach (var alias in m.Assets.Keys)
            if (!used.Contains(alias)) result.Diagnostics.Add(new Diagnostic { Severity = "warning", Code = "W_ASSET_UNUSED", Message = $"asset '{alias}' is unused and was not packed" });
        return index;
    }

    internal static string ComputeGeneration(JsonObject manifest, JsonObject plan, SortedDictionary<string, byte[]> files)
    {
        var manifestHash = manifest.DeepClone().AsObject();
        manifestHash.Remove("generation"); manifestHash.Remove("build");
        var planHash = plan.DeepClone().AsObject();
        planHash.Remove("generation");
        var sb = new StringBuilder();
        sb.Append(ThemecConstants.GenerationPrefix);
        sb.Append(Canonical.HashJson(manifestHash)).Append('\n');
        sb.Append(Canonical.HashJson(planHash)).Append('\n');
        sb.Append(Canonical.HashJson(files["sourcemap.json"].Length > 0 ? JsonNode.Parse(files["sourcemap.json"]) : null)).Append('\n');
        sb.Append(Canonical.HashJson(JsonNode.Parse(files["assets/index.json"]))).Append('\n');
        foreach (var kv in files)
        {
            if (kv.Key is "manifest.json" or "plan.json" or "sourcemap.json" or "assets/index.json" or "integrity.json") continue;
            var sha = Canonical.HashHex(kv.Value);
            sb.Append("sha256:").Append(Canonical.HashHex(Encoding.UTF8.GetBytes(kv.Key + "\n" + kv.Value.Length.ToString(CultureInfo.InvariantCulture) + "\n" + sha))).Append('\n');
        }
        return "sha256:" + Canonical.HashHex(Encoding.UTF8.GetBytes(sb.ToString()));
    }

    private static string CatalogDigest()
    {
        var catalog = string.Join("\n", new[]
        {
            ThemecConstants.CatalogId, ThemecConstants.CompilerVersion,
            "wallpaper|wallpaper.native|static|wallpaper.image",
            "widgets|widgets.native|native|widgets.clock,widgets.date,widgets.text.static,widgets.system.cpu,widgets.system.memory",
            "input|input.weasel|weasel|input.candidate.color,input.candidate.font,input.candidate.geometry,input.candidate.layout,input.candidate.icon",
        });
        return Canonical.HashPrefixed(Encoding.UTF8.GetBytes(catalog));
    }

    private static JsonNode? OptionValue(ParsedSource m, string preset, string optionId)
    {
        if (!m.Options.TryGetValue(optionId, out var opt)) return null;
        if (m.Presets.TryGetValue(preset, out var p) && p["options"] is JsonObject po && po[optionId] != null) return po[optionId]!.DeepClone();
        return opt["default"]?.DeepClone();
    }

    private static JsonNode? Token(ParsedSource m, string preset, string key)
    {
        if (!m.TokensByPreset.TryGetValue(preset, out var map)) return null;
        return map.TryGetValue(key, out var v) ? v : null;
    }

    private static string Hex(JsonNode? n)
    {
        var s = n?.GetValue<string>() ?? "#000000";
        return s.StartsWith('#') ? "0x" + s[1..].ToUpperInvariant() : s;
    }

    private static JsonObject BuildIr(ParsedSource m)
    {
        var root = new JsonObject
        {
            ["irVersion"] = ThemecConstants.IrVersion, ["themeId"] = m.ThemeId, ["themeVersion"] = m.ThemeVersion,
            ["presets"] = new JsonObject(), ["surfaces"] = new JsonArray(), ["warnings"] = new JsonArray(m.Warnings.Select(w => (JsonNode?)JsonValue.Create($"{w.Code}: {w.Message}")).ToArray()),
        };
        foreach (var (preset, tokens) in m.TokensByPreset)
        {
            var tok = new JsonObject();
            foreach (var kv in tokens.OrderBy(k => k.Key, StringComparer.Ordinal)) tok[kv.Key] = kv.Value?.DeepClone();
            root["presets"]!.AsObject()[preset] = new JsonObject { ["tokens"] = tok };
        }
        foreach (var sm in m.Surfaces)
        {
            root["surfaces"]!.AsArray().Add(new JsonObject
            {
                ["surface"] = sm.Surface, ["required"] = sm.Required,
                ["requirements"] = new JsonArray(sm.Requirements.Select(r => (JsonNode?)new JsonObject { ["capability"] = r.Capability, ["need"] = r.Need }).ToArray()),
                ["routes"] = new JsonArray(sm.Routes.Select(r => (JsonNode?)new JsonObject { ["routeId"] = r.RouteId, ["provider"] = r.ProviderId, ["requires"] = new JsonArray(r.Requires.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()) }).ToArray()),
            });
        }
        return root;
    }
}

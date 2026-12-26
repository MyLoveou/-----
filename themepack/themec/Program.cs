using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ThemePack.Themec;

internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            Console.WriteLine("themec v" + ThemecConstants.CompilerVersion + " — ThemePack authoring CLI v0 (source -> pack -> verify)");
            Console.WriteLine("commands: init <dir> [--force] | validate <source> [--json] | compile <source> --out <dir> [--emit-ir <file>] | export <source> --out <file.themepack> | verify <pack-dir|file.themepack> | catalog [--json]");
            return 0;
        }
        var cmd = args[0];
        var rest = args.Skip(1).ToArray();
        try
        {
            return cmd switch
            {
                "init" => Init(rest),
                "validate" => Validate(rest),
                "compile" => Compile(rest),
                "export" => Export(rest),
                "verify" => Verify(rest),
                "catalog" => Catalog(rest),
                "version" => Version(),
                _ => Usage($"unknown command '{cmd}'"),
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("themec: " + ex.Message);
            return 2;
        }
    }

    private static int Init(string[] a)
    {
        var (pos, opts) = Split(a, new[] { "--force" });
        if (pos.Count != 1) return Usage("init requires <dir>");
        try
        {
            Template.Write(pos[0], opts.ContainsKey("--force"));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("themec init: " + ex.Message);
            return 1;
        }
        Console.WriteLine($"initialized source: {Path.GetFullPath(pos[0])}");
        Console.WriteLine("next: themec validate <dir> ; themec compile <dir> --out <pack-dir> ; themec export <dir> --out <file.themepack>");
        return 0;
    }

    private static int Validate(string[] a)
    {
        var (pos, opts) = Split(a, new[] { "--json" });
        if (pos.Count != 1) return Usage("validate requires <source>");
        var (model, diags) = SourceReader.Read(pos[0]);
        var ok = model != null && !diags.Any(d => d.Severity == "error");
        if (opts.ContainsKey("--json"))
        {
            Console.WriteLine(OutJson("validate", ok, model?.ThemeId, null, diags));
        }
        else
        {
            PrintDiagnostics(diags);
            Console.WriteLine(ok ? $"validate: OK themeId={model?.ThemeId}" : "validate: FAILED");
        }
        return ok ? 0 : 1;
    }

    private static int Compile(string[] a)
    {
        var (pos, opts) = Split(a, new[] { "--json", "--out", "--emit-ir" });
        if (pos.Count != 1 || !opts.TryGetValue("--out", out var outDir)) return Usage("compile requires <source> --out <dir>");
        opts.TryGetValue("--emit-ir", out var irPath);
        var r = PackBuilder.Compile(pos[0], outDir!, irPath, true);
        if (opts.ContainsKey("--json")) Console.WriteLine(OutJson("compile", r.Ok, null, r.Generation, r.Diagnostics));
        else
        {
            PrintDiagnostics(r.Diagnostics);
            if (r.Ok) Console.WriteLine($"compile: OK generation={r.Generation} files={r.Files.Count} out={r.OutPath}");
            else Console.WriteLine("compile: FAILED");
        }
        return r.Ok ? 0 : 1;
    }

    private static int Export(string[] a)
    {
        var (pos, opts) = Split(a, new[] { "--json", "--out" });
        if (pos.Count != 1 || !opts.TryGetValue("--out", out var zip)) return Usage("export requires <source> --out <file.themepack>");
        var r = PackBuilder.Export(pos[0], zip!);
        if (opts.ContainsKey("--json")) Console.WriteLine(OutJson("export", r.Ok, null, r.Generation, r.Diagnostics) + $"\nzip={zip}\nzipSha256={r.ZipSha256}");
        else
        {
            PrintDiagnostics(r.Diagnostics);
            if (r.Ok) Console.WriteLine($"export: OK generation={r.Generation} zip={r.OutPath} zipSha256={r.ZipSha256}");
            else Console.WriteLine("export: FAILED");
        }
        return r.Ok ? 0 : 1;
    }

    private static int Verify(string[] a)
    {
        var (pos, opts) = Split(a, new[] { "--json" });
        if (pos.Count != 1) return Usage("verify requires <pack-dir|file.themepack>");
        var path = pos[0];
        var r = File.Exists(path) ? PackVerifier.VerifyZip(path) : PackVerifier.VerifyDirectory(path);
        var ok = r.Ok && r.Generation != null;
        if (opts.ContainsKey("--json")) Console.WriteLine(OutJson("verify", ok, null, r.Generation, r.Diagnostics));
        else
        {
            PrintDiagnostics(r.Diagnostics);
            Console.WriteLine(ok ? $"verify: OK generation={r.Generation} files={r.FileCount}" : "verify: FAILED");
        }
        return ok ? 0 : 1;
    }

    private static int Catalog(string[] a)
    {
        var (_, opts) = Split(a, new[] { "--json" });
        var obj = new JsonObject
        {
            ["compilerVersion"] = ThemecConstants.CompilerVersion,
            ["catalog"] = ThemecConstants.CatalogId,
            ["providers"] = new JsonArray(ThemecConstants.ProviderIds.Select(p => (JsonNode?)JsonValue.Create(p)).ToArray()),
            ["capabilities"] = new JsonArray(ThemecConstants.KnownCapabilities.Select(c => (JsonNode?)JsonValue.Create(c)).ToArray()),
            ["surfaces"] = new JsonArray(ThemecConstants.Surfaces.Select(s => (JsonNode?)JsonValue.Create(s)).ToArray()),
            ["routes"] = new JsonObject
            {
                ["wallpaper"] = new JsonArray("static:wallpaper.image"),
                ["widgets"] = new JsonArray("native:widgets.clock,widgets.date,widgets.system.cpu,widgets.system.memory,widgets.text.static"),
                ["input"] = new JsonArray("weasel:input.candidate.color,input.candidate.font,input.candidate.geometry,input.candidate.layout,input.candidate.icon"),
                ["pet"] = new JsonArray(),
            },
        };
        Console.WriteLine(Canonical.Json(obj));
        return 0;
    }

    private static int Version()
    {
        Console.WriteLine($"themec {ThemecConstants.CompilerVersion} (source schema {ThemecConstants.SourceSchemaVersion}, pack manifest {ThemecConstants.ManifestVersion}, plan {ThemecConstants.PlanVersion})");
        return 0;
    }

    private static int Usage(string message)
    {
        Console.Error.WriteLine("themec: " + message);
        return 2;
    }

    private static void PrintDiagnostics(List<Diagnostic> diags)
    {
        foreach (var d in diags)
            Console.WriteLine($"{d.Severity} {d.Code}{(d.SourceRef != null ? " [" + d.SourceRef + "]" : "")}: {d.Message}");
    }

    private static string OutJson(string command, bool ok, string? themeId, string? generation, List<Diagnostic> diags)
    {
        var obj = new JsonObject
        {
            ["ok"] = ok, ["command"] = command, ["themeId"] = themeId, ["generation"] = generation,
            ["diagnostics"] = new JsonArray(diags.Select(d => (JsonNode?)d.ToJson()).ToArray()),
        };
        return Canonical.Json(obj);
    }

    private static (List<string> Positional, Dictionary<string, string?> Options) Split(string[] args, string[] valueOptions)
    {
        var pos = new List<string>();
        var opts = new Dictionary<string, string?>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            if (valueOptions.Contains(a) && a is "--out" or "--emit-ir")
            {
                if (i + 1 >= args.Length) throw new ArgumentException($"missing value for {a}");
                opts[a] = args[++i];
            }
            else if (a.StartsWith("--", StringComparison.Ordinal))
            {
                opts[a] = null;
            }
            else pos.Add(a);
        }
        return (pos, opts);
    }
}

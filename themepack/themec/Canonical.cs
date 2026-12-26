using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ThemePack.Themec;

/// <summary>Canonical JSON, SHA-256 and deterministic ZIP helpers for themec v0.</summary>
internal static class Canonical
{
    public static string Json(JsonNode? node)
    {
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions
               {
                   Indented = false,
                   Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
               }))
        {
            WriteNode(writer, node);
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    public static string HashJson(JsonNode? node) => HashPrefixed(Encoding.UTF8.GetBytes(Json(node)));

    public static string HashPrefixed(byte[] bytes) => "sha256:" + Hex(SHA256.HashData(bytes));

    public static string HashHex(byte[] bytes) => Hex(SHA256.HashData(bytes));

    public static string Hex(byte[] bytes) => Convert.ToHexString(bytes).ToLowerInvariant();

    public static string SafeRelative(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        var norm = path.Replace('\\', '/').Trim();
        if (norm.StartsWith('/') || norm.Contains(':') || norm.Split('/').Any(s => s == ".." || s == "." || s == ""))
        {
            return "";
        }
        return norm;
    }

    public static void CreateDeterministicZip(SortedDictionary<string, byte[]> files, string zipPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(zipPath))!);
        if (File.Exists(zipPath)) File.Delete(zipPath);
        using var fs = new FileStream(zipPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        using var archive = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: false);
        var stamp = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
        foreach (var kv in files)
        {
            var entry = archive.CreateEntry(kv.Key, CompressionLevel.Optimal);
            entry.LastWriteTime = stamp;
            using var stream = entry.Open();
            stream.Write(kv.Value);
        }
    }

    private static void WriteNode(Utf8JsonWriter writer, JsonNode? node)
    {
        switch (node)
        {
            case null:
                writer.WriteNullValue();
                break;
            case JsonObject obj:
                writer.WriteStartObject();
                foreach (var kv in obj.OrderBy(k => k.Key, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(kv.Key);
                    WriteNode(writer, kv.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonArray arr:
                writer.WriteStartArray();
                foreach (var item in arr) WriteNode(writer, item);
                writer.WriteEndArray();
                break;
            default:
                node.WriteTo(writer);
                break;
        }
    }
}

using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BoomStick;

public record Rule(
    [property: JsonPropertyName("t")] string Type,
    string? Url = null, string? Match = null, string[]? Steps = null, string? Label = null,
    string? Project = null, string? Path = null, string? Repo = null,
    string? Win = null, string? Rel = null, string[]? Archs = null, string? Strip = null,
    string? Sum = null, bool Backup = false);

/// <summary>One image that can be downloaded. Url may be "fido:..." until it is resolved. Checksum is a hash or the address of a checksum file.</summary>
public record Download(string Label, string Url, string? Checksum = null, long Size = 0, string Arch = "x64")
{
    public override string ToString() => Size > 0 ? $"{Label}  ({Fmt.Size(Size)})" : Label;
}

public class OsEntry
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Category { get; init; }
    public string Home { get; init; } = "";
    public string Description { get; init; } = "";
    public Rule[] Rules { get; init; } = [];
    public List<Download>? Downloads { get; set; }
    public bool OwnIsoOnly => Rules.Length == 0 && Downloads is null;
    /// <summary>What to do when BoomStick has no download for this system.</summary>
    public string[] Steps { get; init; } = DefaultSteps;
    public static readonly string[] DefaultSteps =
    [
        "Click Website and download the PC (64-bit) version. Prefer an ISO or IMG file.",
        "If you get a 7z, RAR or ZIP file, leave it as it is. BoomStick looks inside and unpacks the image.",
        "Click \"Use my own ISO\" below the list and choose the file."
    ];
    public string Tag => !OwnIsoOnly ? Category : "Bring your own ISO";
}

public static class Fmt
{
    public static string Size(long b) => b >= 1_000_000_000 ? $"{b / 1e9:0.#} GB" : b >= 1_000_000 ? $"{b / 1e6:0} MB" : $"{b / 1e3:0} KB";
}

public static class Catalog
{
    const string FeedUrl = "https://github.com/quickemu-project/quickget_configs/releases/download/daily/quickget_data.json";
    public static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    public static string DataDir { get; } = Directory.CreateDirectory(
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BoomStick")).FullName;
    static string FeedCache => System.IO.Path.Combine(DataDir, "quickget_data.json");

    record Raw(string Id, string Name, string Cat, string Home, string Desc, Rule[] Src, string[]? How = null);

    public static byte[] Resource(string name)
    {
        using var s = typeof(Catalog).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
        using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray();
    }

    public static List<OsEntry> Load()
    {
        var all = JsonSerializer.Deserialize<Raw[]>(Resource("catalog.json"), Json)!
            .Select(r => new OsEntry { Id = r.Id, Name = r.Name, Category = r.Cat, Home = r.Home, Description = r.Desc, Rules = r.Src, Steps = r.How ?? OsEntry.DefaultSteps }).ToList();
        List<OsEntry> feed;
        try { feed = ParseFeed(File.ReadAllBytes(FeedCache)); }
        catch { feed = ParseFeed(Resource("quickget_data.json")); }
        return Merge(all, feed);
    }

    /// <summary>Fetches today's feed. The bundled copy stays in use if this fails.</summary>
    public static async Task<bool> RefreshFeedAsync(HttpClient http)
    {
        try
        {
            if (File.Exists(FeedCache) && DateTime.UtcNow - File.GetLastWriteTimeUtc(FeedCache) < TimeSpan.FromHours(20)) return false;
            var data = await http.GetByteArrayAsync(FeedUrl);
            if (ParseFeed(data).Count < 20) return false;
            await File.WriteAllBytesAsync(FeedCache, data);
            return true;
        }
        catch { return false; }
    }

    static List<OsEntry> Merge(List<OsEntry> a, List<OsEntry> b) =>
        a.Concat(b.Where(f => a.All(x => x.Id != f.Id)))
         .OrderBy(o => o.Category == "Windows" ? 0 : 1)
         .ThenBy(o => o.Category == "Windows" ? (o.OwnIsoOnly ? 1 : 0) : 0)
         .ThenBy(o => o.Category == "Windows" ? "" : o.Name, StringComparer.OrdinalIgnoreCase).ToList();

    static readonly HashSet<string> Bsd = ["freebsd", "ghostbsd", "dragonflybsd"];

    public static List<OsEntry> ParseFeed(byte[] data)
    {
        var res = new List<OsEntry>();
        using var doc = JsonDocument.Parse(data);
        foreach (var os in doc.RootElement.EnumerateArray())
        {
            string id = os.GetProperty("name").GetString()!;
            if (id is "macos" or "windows" or "windows-server" || res.Any(r => r.Id == id)) continue;
            var dl = new List<Download>();
            foreach (var rel in os.GetProperty("releases").EnumerateArray())
            {
                string arch = Str(rel, "arch") switch { "aarch64" => "ARM64", "riscv64" => "RISC-V", _ => "x64" };
                foreach (var kind in new[] { "iso", "img", "disk_images" })
                {
                    if (!rel.TryGetProperty(kind, out var list) || list.ValueKind != JsonValueKind.Array) continue;
                    foreach (var item in list.EnumerateArray())
                    {
                        // Only raw disk images can be written to a stick.
                        if (kind == "disk_images" && Str(item, "format") is { } f && !f.Equals("raw", StringComparison.OrdinalIgnoreCase)) continue;
                        var src = kind == "disk_images" ? item.GetProperty("source") : item;
                        if (!src.TryGetProperty("web", out var web) || Str(web, "url") is not { } url) continue;
                        if (url.Contains(".qcow2") || (kind == "disk_images" && Str(item, "format") is null)) continue;
                        var label = $"{Str(rel, "release")} {Str(rel, "edition")}".Trim() + (arch == "x64" ? "" : $" · {arch}");
                        if (kind == "disk_images") label += " (disk image)";
                        dl.Add(new Download(label, url, Str(web, "checksum"), 0, arch));
                    }
                }
            }
            if (dl.Count == 0) continue;
            res.Add(new OsEntry
            {
                Id = id, Name = Str(os, "pretty_name") ?? id, Home = Str(os, "homepage") ?? "", Description = Str(os, "description") ?? "",
                Category = Bsd.Contains(id) ? "BSD & Unix" : id == "freedos" ? "Other systems" : "Linux",
                Downloads = [.. dl.OrderBy(Resolver.Rank)]
            });
        }
        return res;
    }

    static string? Str(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}

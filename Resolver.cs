using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BoomStick;

/// <summary>Turns catalog rules into current download links.</summary>
public class Resolver(HttpClient http)
{
    static readonly string[] Languages = ["English", "English International", "Arabic", "Brazilian Portuguese", "Bulgarian", "Chinese (Simplified)",
        "Chinese (Traditional)", "Croatian", "Czech", "Danish", "Dutch", "Estonian", "Finnish", "French", "French Canadian", "German", "Greek", "Hebrew",
        "Hungarian", "Italian", "Japanese", "Korean", "Latvian", "Lithuanian", "Norwegian", "Polish", "Portuguese", "Romanian", "Russian",
        "Serbian Latin", "Slovak", "Slovenian", "Spanish", "Spanish (Mexico)", "Swedish", "Thai", "Turkish", "Ukrainian"];

    public static HttpClient NewClient()
    {
        var c = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, ConnectTimeout = TimeSpan.FromSeconds(15), MaxConnectionsPerServer = 4, ConnectCallback = Net.ConnectAsync })
        { Timeout = TimeSpan.FromSeconds(40) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("BoomStick/1.0");
        return c;
    }

    public async Task<List<Download>> ResolveAsync(OsEntry os, CancellationToken ct)
    {
        if (os.Downloads is { Count: > 0 }) return os.Downloads;
        Exception? last = null;
        var res = await RunAll(os.Rules.Where(r => !r.Backup));
        if (res.Count == 0) res = await RunAll(os.Rules.Where(r => r.Backup));
        if (res.Count == 0) throw new InvalidOperationException("No download link was found." + (last is null ? "" : " " + last.Message));
        return os.Downloads = res;

        async Task<List<Download>> RunAll(IEnumerable<Rule> rules)
        {
            var parts = await Task.WhenAll(rules.Select(async r =>
            {
                try { return await RetryAsync(() => RunAsync(r, ct), ct); }
                catch (Exception e) when (!ct.IsCancellationRequested) { last = e; return []; }
            }));
            ct.ThrowIfCancellationRequested();
            return parts.SelectMany(x => x).DistinctBy(d => d.Url).OrderBy(Rank).ToList();
        }
    }

    /// <summary>Tries again after a lost connection, because one dropped packet should not hide a system.</summary>
    public static async Task<T> RetryAsync<T>(Func<Task<T>> run, CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            try { return await run(); }
            catch (Exception e) when (attempt < 4 && !ct.IsCancellationRequested && e is OperationCanceledException or HttpRequestException { StatusCode: null }) { await Task.Delay(700 * attempt, ct); }
        }
    }

    static readonly Regex Unfinished = new(@"(^|[^a-z])(alpha|beta|rc|nightly|unstable|testing|dev|devel|debug|bonuscd)(?![a-z])", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    /// <summary>The first entry is preselected, so ordinary PC images come first and test builds come last.</summary>
    public static int Rank(Download d) => (d.Arch switch { "x64" => 0, "x86" => 2, _ => 4 }) + (Unfinished.IsMatch(d.Label) || (!d.Url.StartsWith("fido:") && Unfinished.IsMatch(FileOf(d.Url))) ? 1 : 0);

    Task<List<Download>> RunAsync(Rule r, CancellationToken ct) => r.Type switch
    {
        "direct" => Task.FromResult(new List<Download> { new(r.Label!, r.Url!, r.Sum, 0, ArchOf(r.Url!)) }),
        "text" => TextAsync(r, ct),
        "index" => IndexAsync(r, ct),
        "sourceforge" => SourceForgeAsync(r, ct),
        "github" => GitHubAsync(r, ct),
        "evalcenter" => EvalCenterAsync(r, ct),
        "fido" => Task.FromResult(r.Archs!.SelectMany(a => Languages.Select(l => new Download($"{r.Win} · {l} · {a}", $"fido:{r.Win}|{r.Rel}|{l}|{a}", null, 0, a == "ARM64" ? "ARM64" : a))).ToList()),
        _ => throw new NotSupportedException(r.Type)
    };

    async Task<List<Download>> IndexAsync(Rule r, CancellationToken ct)
    {
        var d = await CrawlAsync(new Uri(r.Url!), r.Steps ?? [], 0, r.Match!, ct);
        // Some sites only link the checksum file, whose name is the image name plus an ending.
        return r.Strip is null ? d : d.Select(x => new Download(NameOf(x.Url[..^r.Strip.Length]), x.Url[..^r.Strip.Length], null, 0, x.Arch)).ToList();
    }

    static readonly Regex Links = new("""(?:href|src)\s*=\s*["']?([^"'\s>]+)|(https?://[^\s"'<>\\)]+)""", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    async Task<List<Download>> CrawlAsync(Uri page, string[] steps, int depth, string match, CancellationToken ct)
    {
        using var resp = await http.GetAsync(page, ct);
        resp.EnsureSuccessStatusCode();
        var html = (await resp.Content.ReadAsStringAsync(ct)).Replace("\\/", "/").Replace("\\u002F", "/").Replace("&#34;", "\"").Replace("&quot;", "\"");
        var links = Links.Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value))
            .Select(h => Uri.TryCreate(page, h, out var u) && u.Scheme.StartsWith("http") ? u.GetLeftPart(UriPartial.Path) : null)
            .OfType<string>().Distinct();
        var rx = new Regex(depth < steps.Length ? steps[depth] : match, RegexOptions.IgnoreCase);
        var hits = links.Where(u => rx.IsMatch(Uri.UnescapeDataString(u))).OrderByDescending(u => u, Natural.Instance).ToList();
        if (depth == steps.Length)
            return hits.Take(60).Select(u => new Download(NameOf(u), u, null, 0, ArchOf(u))).ToList();

        hits.RemoveAll(u => u == page.ToString());
        // Numbered folders: take the newest that has an image. Named folders (editions): take all of them.
        bool versions = Regex.IsMatch(steps[depth], @"\\d") || hits.Count == 1;
        if (versions && !steps[depth].Contains("Mageia-"))
        {
            foreach (var h in hits.Take(5))
            {
                try { var r = await CrawlAsync(new Uri(h), steps, depth + 1, match, ct); if (r.Count > 0) return r; }
                catch (HttpRequestException) { }
            }
            return [];
        }
        var all = await Task.WhenAll(hits.Take(12).Select(async h =>
        {
            try { return await CrawlAsync(new Uri(h), steps, depth + 1, match, ct); } catch (HttpRequestException) { return []; }
        }));
        return all.SelectMany(x => x).ToList();
    }

    /// <summary>Every match of a pattern on a page fills in the label, address and checksum templates.</summary>
    async Task<List<Download>> TextAsync(Rule r, CancellationToken ct)
    {
        var page = WebUtility.HtmlDecode(await http.GetStringAsync(r.Url, ct));
        return Regex.Matches(page, r.Match!).Select(m => new Download(m.Result(r.Label!), m.Result(r.Path!), r.Sum is null ? null : m.Result(r.Sum), 0, ArchOf(m.Value)))
            .DistinctBy(d => d.Url).OrderByDescending(d => d.Label, Natural.Instance).Take(20).ToList();
    }

    async Task<List<Download>> SourceForgeAsync(Rule r, CancellationToken ct)
    {
        var xml = XDocument.Parse(await http.GetStringAsync($"https://sourceforge.net/projects/{r.Project}/rss?limit=100&path={r.Path ?? "/"}", ct));
        XNamespace media = "http://video.search.yahoo.com/mrss/";
        var rx = new Regex(r.Match!, RegexOptions.IgnoreCase);
        return xml.Descendants("item").Select(i =>
        {
            var path = i.Element("title")!.Value.Trim();
            var content = i.Element(media + "content");
            var hash = content?.Element(media + "hash")?.Value;
            long.TryParse(content?.Attribute("filesize")?.Value, out var size);
            var url = $"https://downloads.sourceforge.net/project/{r.Project}{string.Join("/", path.Split('/').Select(Uri.EscapeDataString))}";
            return (path, d: new Download(NameOf(path), url, hash, size, ArchOf(path)));
        }).Where(x => rx.IsMatch(x.path)).Take(40).Select(x => x.d).ToList();
    }

    async Task<List<Download>> GitHubAsync(Rule r, CancellationToken ct)
    {
        using var resp = await http.GetAsync($"https://api.github.com/repos/{r.Repo}/releases?per_page=15", ct);
        if ((int)resp.StatusCode is 403 or 429) throw new InvalidOperationException("GitHub limits how often links can be looked up. Try again in an hour.");
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var rx = new Regex(r.Match!, RegexOptions.IgnoreCase);
        foreach (var rel in doc.RootElement.EnumerateArray().OrderBy(x => x.GetProperty("prerelease").GetBoolean()))
        {
            var hits = rel.GetProperty("assets").EnumerateArray().Where(a => rx.IsMatch(a.GetProperty("name").GetString()!)).Select(a =>
            {
                var name = a.GetProperty("name").GetString()!;
                string? digest = a.TryGetProperty("digest", out var dg) && dg.ValueKind == JsonValueKind.String ? dg.GetString()!.Split(':')[^1] : null;
                return new Download($"{rel.GetProperty("tag_name").GetString()} · {NameOf(name)}", a.GetProperty("browser_download_url").GetString()!, digest, a.GetProperty("size").GetInt64(), ArchOf(name));
            }).ToList();
            if (hits.Count > 0) return hits;
        }
        return [];
    }

    async Task<List<Download>> EvalCenterAsync(Rule r, CancellationToken ct)
    {
        var html = WebUtility.HtmlDecode(await http.GetStringAsync(r.Url, ct));
        var links = Regex.Matches(html, @"https://go\.microsoft\.com/fwlink/[^\s""'<>\\]+", RegexOptions.IgnoreCase).Select(m => m.Value).Distinct().Take(120).ToList();
        using var gate = new SemaphoreSlim(12);
        var found = await Task.WhenAll(links.Select(async l =>
        {
            await gate.WaitAsync(ct);
            try
            {
                using var resp = await http.SendAsync(new HttpRequestMessage(HttpMethod.Head, l), HttpCompletionOption.ResponseHeadersRead, ct);
                var u = resp.RequestMessage!.RequestUri!;
                if (!resp.IsSuccessStatusCode || !u.AbsolutePath.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) || !u.Host.EndsWith(".microsoft.com")) return null;
                return new Download(NameOf(u.AbsolutePath), u.ToString(), null, resp.Content.Headers.ContentLength ?? 0, ArchOf(u.AbsolutePath));
            }
            catch (Exception) when (!ct.IsCancellationRequested) { return null; }
            finally { gate.Release(); }
        }));
        return found.OfType<Download>().DistinctBy(d => d.Url).OrderBy(d => d.Label.Contains("en-us", StringComparison.OrdinalIgnoreCase) ? 0 : 1).ToList();
    }

    /// <summary>Asks Microsoft for a time-limited Windows link, using the bundled Fido script.</summary>
    public async Task<Download> FinalizeAsync(Download d, CancellationToken ct)
    {
        if (!d.Url.StartsWith("fido:")) return d;
        var p = d.Url[5..].Split('|');
        var dir = Directory.CreateTempSubdirectory("boomstick-").FullName;
        try
        {
            var script = Path.Combine(dir, "Fido.ps1");
            await File.WriteAllBytesAsync(script, Catalog.Resource("Fido.ps1"), ct);
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script, "-Win", p[0], "-Rel", p[1], "-Ed", "Home/Pro/Edu", "-Lang", p[2] == "English" ? "^English$|United States" : $"^{p[2]}$", "-Arch", p[3], "-GetUrl" })
                psi.ArgumentList.Add(a);
            using var proc = Process.Start(psi)!;
            using var reg = ct.Register(() => { try { proc.Kill(true); } catch { } });
            var err = proc.StandardError.ReadToEndAsync(CancellationToken.None);
            var text = await proc.StandardOutput.ReadToEndAsync(CancellationToken.None);
            await proc.WaitForExitAsync(CancellationToken.None);
            ct.ThrowIfCancellationRequested();
            var url = text.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith("https://"));
            if (url is null || !new Uri(url).Host.EndsWith(".microsoft.com"))
                throw new InvalidOperationException("Microsoft did not provide a download link. A VPN, ad blocker or network filter can cause this, and Microsoft also limits repeated requests. " +
                    "Click Website to download the ISO from Microsoft, then pick it with \"Use my own ISO\". Details: " + (text.Trim() + " " + (await err).Trim()).Trim());
            return d with { Url = url };
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    /// <summary>The known checksum of a download, or one published for it. Returns null if there is none.</summary>
    public async Task<string?> ChecksumAsync(Download d, CancellationToken ct)
    {
        if (d.Checksum is null) return await FindChecksumAsync(d.Url, ct);
        if (!d.Checksum.StartsWith("http")) return d.Checksum;
        // The source is known to publish this file, so a problem with it must not pass as "no checksum".
        return ParseChecksum(await http.GetStringAsync(d.Checksum, ct), FileOf(d.Url), true) ?? throw new InvalidOperationException("The published checksum could not be read, so the download was not used. Nothing was erased. Try again later.");
    }

    /// <summary>Looks for a checksum published next to the image. Returns null if there is none.</summary>
    async Task<string?> FindChecksumAsync(string url, CancellationToken ct)
    {
        var u = new Uri(url); var bare = u.GetLeftPart(UriPartial.Path); var file = FileOf(url); var dir = bare[..(bare.LastIndexOf('/') + 1)];
        var stem = Regex.Replace(bare, @"\.(iso|img)$", "", RegexOptions.IgnoreCase);
        string[] own = [".sha256", ".sha256sum", ".sha256.txt", ".sha512", ".sha512sum", "-CHECKSUM", ".CHECKSUM", ".md5", ".md5sum", ".md5.txt"];
        string[] shared = ["SHA256SUMS", "sha256sums.txt", "sha256sum.txt", "SHA256SUMS.txt", "SHA256", "CHECKSUM", "SHA512SUMS", "SHA512", "signed-hashes.txt", "sha512sum.txt", "MD5SUMS", "MD5", "md5.txt"];
        var tries = own.Select(x => (u: bare + x, own: true)).Concat(stem == bare ? [] : own.Select(x => (u: stem + x, own: true))).Concat(shared.Select(x => (u: dir + x, own: false))).ToList();
        var got = await Task.WhenAll(tries.Select(async t =>
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); cts.CancelAfter(25000);
                using var resp = await http.GetAsync(t.u, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                if (!resp.IsSuccessStatusCode || resp.Content.Headers.ContentLength > 2_000_000 || resp.Content.Headers.ContentType?.MediaType == "text/html") return null;
                return ParseChecksum(await resp.Content.ReadAsStringAsync(cts.Token), file, t.own);
            }
            catch (Exception) when (!ct.IsCancellationRequested) { return null; }
        }));
        return got.OfType<string>().OrderByDescending(h => h.Length).FirstOrDefault();
    }

    public static string? ParseChecksum(string text, string file, bool own)
    {
        var name = new Regex(@"(?<![\w.\-])" + Regex.Escape(file) + @"(?![\w.\-])", RegexOptions.IgnoreCase);
        var hash = new Regex(@"(?<![0-9a-fA-F])(?:[0-9a-fA-F]{128}|[0-9a-fA-F]{64}|[0-9a-fA-F]{32})(?![0-9a-fA-F])");
        var lines = text.Split('\n');
        foreach (var l in lines) if (name.IsMatch(l) && hash.Match(l) is { Success: true } m) return m.Value.ToLowerInvariant();
        var any = hash.Matches(text);
        return own && any.Count == 1 ? any[0].Value.ToLowerInvariant() : null;
    }

    public static string FileOf(string url)
    {
        var u = new Uri(url);
        // Catalog addresses that do not contain a file name carry one after a #, which is never sent to the server.
        if (u.Fragment.Length > 1) return Uri.UnescapeDataString(u.Fragment[1..]);
        var p = Uri.UnescapeDataString(u.AbsolutePath).TrimEnd('/');
        if (p.EndsWith("/download")) p = p[..^9];
        return p[(p.LastIndexOf('/') + 1)..];
    }
    static string NameOf(string path) { var p = Regex.Replace(Uri.UnescapeDataString(path), "/download$", ""); return Regex.Replace(p[(p.LastIndexOf('/') + 1)..], @"[.-](iso|img|usb|usb-dd|bin)(\.(gz|xz|bz2|zip|zst|7z|rar))?$|\.(7z|rar|zip)$", "", RegexOptions.IgnoreCase); }
    static string ArchOf(string s) => Regex.IsMatch(s, "aarch64|arm64|_a64|snapdragon", RegexOptions.IgnoreCase) ? "ARM64" : Regex.IsMatch(s, "riscv", RegexOptions.IgnoreCase) ? "RISC-V" : Regex.IsMatch(s, @"i[3-6]86|32-?bit|(?<![a-z0-9])x86(?=[-_.](?!64|amd64))", RegexOptions.IgnoreCase) ? "x86" : "x64";
}

/// <summary>Sorts "10.2" after "9.10".</summary>
public class Natural : IComparer<string>
{
    public static readonly Natural Instance = new();
    public int Compare(string? a, string? b)
    {
        var x = Regex.Split(a ?? "", @"(\d+)"); var y = Regex.Split(b ?? "", @"(\d+)");
        for (int i = 0; i < Math.Min(x.Length, y.Length); i++)
        {
            int c = i % 2 == 1 && x[i].Length < 18 && y[i].Length < 18 ? long.Parse(x[i]).CompareTo(long.Parse(y[i])) : string.CompareOrdinal(x[i], y[i]);
            if (c != 0) return c;
        }
        return x.Length.CompareTo(y.Length);
    }
}

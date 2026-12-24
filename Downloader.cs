using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace BoomStick;

public class Downloader(IProgress<Update> progress)
{
    readonly HttpClient http = new(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(20), ConnectCallback = Net.ConnectAsync }) { Timeout = Timeout.InfiniteTimeSpan, DefaultRequestHeaders = { { "User-Agent", "BoomStick/1.0" } } };
    public static string Folder => Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "BoomStick")).FullName;

    /// <summary>Downloads to a .part file and resumes it if the connection drops.</summary>
    public async Task<string> GetAsync(string url, long maxSize, CancellationToken ct)
    {
        var name = string.Concat(Resolver.FileOf(url).Split(Path.GetInvalidFileNameChars()));
        if (name.Length < 3) name = "image.iso";
        // A short tag from the address keeps "current.iso" files from different places apart.
        var tag = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(new Uri(url).GetLeftPart(UriPartial.Path))))[..6].ToLowerInvariant();
        var final = Path.Combine(Folder, tag + "-" + name); var part = final + ".part";
        long reached = 0;
        for (int attempt = 0; ; attempt++)
        {
            try { return await TryGetAsync(url, final, part, maxSize, ct); }
            catch (Exception e) when (attempt < 8 && !ct.IsCancellationRequested && (e is HttpRequestException { StatusCode: null } or HttpIOException || e is IOException { InnerException: not null } || e is TimeoutException or OperationCanceledException))
            {
                // A large image can lose its connection many times, so only tries in a row without progress count.
                long now = File.Exists(part) ? new FileInfo(part).Length : 0;
                if (now > reached) { reached = now; attempt = 0; }
                progress.Report(new("Connection lost, retrying", -1)); await Task.Delay(Math.Min(30000, 2000 << attempt), ct);
            }
        }
    }

    async Task<string> TryGetAsync(string url, string final, string part, long maxSize, CancellationToken ct)
    {
        long have = File.Exists(part) ? new FileInfo(part).Length : 0;
        var req = new HttpRequestMessage(HttpMethod.Get, url);
        var tagFile = part + ".etag";
        // Resume only when the server can confirm that the file is still the same one.
        if (have > 0 && File.Exists(tagFile) && RangeConditionHeaderValue.TryParse(await File.ReadAllTextAsync(tagFile, ct), out var cond))
        { req.Headers.Range = new(have, null); req.Headers.IfRange = cond; }
        else have = 0;
        using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (resp.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable) { File.Delete(part); throw new HttpRequestException("Restarting the download"); }
        if ((int)resp.StatusCode is 429 or 500 or 502 or 503 or 504) throw new HttpRequestException($"The download server is busy ({(int)resp.StatusCode}). Try again later, or try another version.");
        if (!resp.IsSuccessStatusCode) throw new InvalidOperationException($"The download server answered {(int)resp.StatusCode} {resp.ReasonPhrase}. Try another version.");
        if (resp.Content.Headers.ContentType?.MediaType == "text/html") throw new InvalidOperationException("The server sent a web page instead of an image. Try another version, or download it from the website.");
        if (resp.StatusCode != HttpStatusCode.PartialContent) have = 0;
        long total = resp.Content.Headers.ContentLength is { } len ? len + have : 0;
        if (total > maxSize) throw new InvalidOperationException($"This image is {Fmt.Size(total)} and does not fit on the stick ({Fmt.Size(maxSize)}).");
        if (total > 0 && File.Exists(final) && new FileInfo(final).Length == total && resp.Content.Headers.LastModified is { } lm && File.GetLastWriteTimeUtc(final) >= lm.UtcDateTime) return final;
        long free = new DriveInfo(final).AvailableFreeSpace;
        if (total - have + (500L << 20) > free) throw new InvalidOperationException($"The download needs {Fmt.Size(total - have)} of free space on {final[..2]}, but only {Fmt.Size(free)} is left.");
        var strong = resp.Headers.ETag is { IsWeak: false } e ? e.ToString() : resp.Content.Headers.LastModified?.ToString("r");
        if (strong is not null) await File.WriteAllTextAsync(tagFile, strong, ct); else File.Delete(tagFile);

        await using (var o = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
        await using (var i = await resp.Content.ReadAsStreamAsync(ct))
        {
            var buf = new byte[1 << 20]; long done = have; var clock = Stopwatch.StartNew(); long lastMs = -1000;
            while (true)
            {
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct); idle.CancelAfter(45000);
                int n;
                try { n = await i.ReadAsync(buf, idle.Token); } catch (Exception x) when (!ct.IsCancellationRequested && x is OperationCanceledException or IOException) { throw new TimeoutException("The connection was lost. Try again to continue the download.", x); }
                if (n == 0) break;
                await o.WriteAsync(buf.AsMemory(0, n), ct); done += n;
                if (clock.ElapsedMilliseconds - lastMs < 200) continue;
                lastMs = clock.ElapsedMilliseconds;
                double speed = (done - have) / Math.Max(0.2, clock.Elapsed.TotalSeconds);
                var left = total > 0 && speed > 0 ? TimeSpan.FromSeconds((total - done) / speed) : TimeSpan.Zero;
                progress.Report(new($"Downloading · {Fmt.Size(done)}" + (total > 0 ? $" of {Fmt.Size(total)}" : "") + $" · {Fmt.Size((long)speed)}/s" + (total > 0 ? $" · {(left.TotalHours >= 1 ? left.ToString(@"h\:mm\:ss") : left.ToString(@"m\:ss"))} left" : ""), total > 0 ? 100.0 * done / total : -1));
            }
            if (total > 0 && done != total) throw new TimeoutException("The download ended early.");
        }
        File.Move(part, final, true); File.Delete(tagFile);
        return final;
    }

    public async Task VerifyAsync(string file, string expected, CancellationToken ct)
    {
        expected = expected.Trim().ToLowerInvariant();
        using HashAlgorithm? h = expected.Length switch { 32 => MD5.Create(), 40 => SHA1.Create(), 64 => SHA256.Create(), 96 => SHA384.Create(), 128 => SHA512.Create(), _ => null };
        if (h is null) throw new InvalidOperationException("The published checksum has an unknown format, so the download could not be checked.");
        await using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var buf = new byte[1 << 20]; long done = 0; int k = 0;
        for (int n; (n = await f.ReadAsync(buf, ct)) > 0;)
        {
            h.TransformBlock(buf, 0, n, null, 0); done += n;
            if (k++ % 32 == 0) progress.Report(new("Checking the download", 100.0 * done / f.Length));
        }
        h.TransformFinalBlock([], 0, 0);
        if (Convert.ToHexString(h.Hash!).ToLowerInvariant() == expected) return;
        f.Close(); File.Delete(file);
        throw new InvalidOperationException("The download does not match its published checksum, so it was deleted. Nothing was erased. Try again.");
    }
}

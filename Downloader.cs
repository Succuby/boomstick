using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace BootStick;

public class Downloader(IProgress<Update> progress)
{
    readonly HttpClient http = new(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(20) }) { Timeout = Timeout.InfiniteTimeSpan, DefaultRequestHeaders = { { "User-Agent", "BootStick/1.0" } } };
    public static string Folder => Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "BootStick")).FullName;

    /// <summary>Downloads to a .part file and resumes it if the connection drops.</summary>
    public async Task<string> GetAsync(string url, long maxSize, CancellationToken ct)
    {
        var name = string.Concat(Resolver.FileOf(url).Split(Path.GetInvalidFileNameChars()));
        if (name.Length < 3) name = "image.iso";
        // A short tag from the address keeps "current.iso" files from different places apart.
        var tag = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(new Uri(url).GetLeftPart(UriPartial.Path))))[..6].ToLowerInvariant();
        var final = Path.Combine(Folder, tag + "-" + name); var part = final + ".part";
        for (int attempt = 0; ; attempt++)
        {
            try { return await TryGetAsync(url, final, part, maxSize, ct); }
            catch (Exception e) when (attempt < 5 && !ct.IsCancellationRequested && (e is HttpRequestException { StatusCode: null } or HttpIOException || e is IOException { InnerException: not null } || e is TimeoutException))
            { progress.Report(new("Connection lost, retrying", -1)); await Task.Delay(2000 * (attempt + 1), ct); }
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
                try { n = await i.ReadAsync(buf, idle.Token); } catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new TimeoutException(); }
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

    static readonly string[] Images = [".iso", ".img", ".bin", ".raw", ".usb", ".usb-dd"];

    /// <summary>Unpacks .gz, .xz, .bz2, .lzma and .zip images. Other files are returned unchanged.</summary>
    public async Task<string> UnpackAsync(string file, long maxSize, CancellationToken ct)
    {
        var ext = Path.GetExtension(file).ToLowerInvariant();
        if (ext is not (".gz" or ".xz" or ".bz2" or ".zip" or ".lzma")) return ext is ".7z" or ".zst" or ".rar" ? throw new InvalidOperationException($"Unpack this {ext} file first, then choose the image inside it.") : file;
        var target = Path.Combine(Folder, Path.GetFileNameWithoutExtension(file) + (ext == ".zip" ? ".unpacked.img" : ""));
        await using var raw = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, true);
        ZipArchive? zip = null;
        try
        {
            Stream src;
            if (ext == ".zip")
            {
                zip = new ZipArchive(raw, ZipArchiveMode.Read);
                var entry = zip.Entries.Where(z => Images.Contains(Path.GetExtension(z.Name).ToLowerInvariant())).MaxBy(z => z.Length) ?? throw new InvalidOperationException("There is no disk image inside this zip file.");
                src = entry.Open();
            }
            else src = ext switch { ".gz" => new GZipStream(raw, CompressionMode.Decompress), ".xz" => new SharpCompress.Compressors.Xz.XZStream(raw), ".bz2" => new SharpCompress.Compressors.BZip2.BZip2Stream(raw, SharpCompress.Compressors.CompressionMode.Decompress, true), _ => Lzma(raw) };
            await using (src)
            await using (var o = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, true))
            {
                var buf = new byte[1 << 20]; long done = 0; int k = 0; var drive = new DriveInfo(target);
                for (int n; (n = await Task.Run(() => src.Read(buf, 0, buf.Length), ct)) > 0;)
                {
                    ct.ThrowIfCancellationRequested();
                    if ((done += n) > maxSize) throw new InvalidOperationException($"The unpacked image does not fit on the stick ({Fmt.Size(maxSize)}).");
                    if (k++ % 64 == 0)
                    {
                        if (drive.AvailableFreeSpace < 300L << 20) throw new InvalidOperationException("There is not enough free disk space to unpack the image.");
                        progress.Report(new($"Unpacking · {Fmt.Size(done)}", ext == ".zip" ? -1 : 100.0 * raw.Position / raw.Length));
                    }
                    await o.WriteAsync(buf.AsMemory(0, n), ct);
                }
            }
            return target;
        }
        catch { try { File.Delete(target); } catch { } throw; }
        finally { zip?.Dispose(); }
    }

    static Stream Lzma(Stream raw)
    {
        var props = new byte[5]; raw.ReadExactly(props);
        var len = new byte[8]; raw.ReadExactly(len);
        return new SharpCompress.Compressors.LZMA.LzmaStream(props, raw, raw.Length - 13, BitConverter.ToInt64(len));
    }
}

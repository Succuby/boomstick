using System.IO;
using System.Net.Http;
using System.Security.Cryptography;

namespace BoomStick;

/// <summary>Command-line checks used during development.</summary>
static class DevTools
{
    /// <summary>BoomStick.exe --check-links report.txt [id ...]: resolves every entry and asks its server for the first file, or for every file of the ids given.</summary>
    public static async Task CheckLinksAsync(string report, string[] ids)
    {
        using var http = Resolver.NewClient(); var res = new Resolver(http);
        var list = Catalog.Load().Where(o => ids.Length == 0 || ids.Contains(o.Id)).ToList();
        using var gate = new SemaphoreSlim(10);
        var lines = await Task.WhenAll(list.Select(async os =>
        {
            if (os.OwnIsoOnly) return $"OWN  {os.Id}";
            await gate.WaitAsync();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(240));
            try
            {
                var d = await res.ResolveAsync(os, cts.Token);
                if (d[0].Url.StartsWith("fido:") && ids.Length == 0) return $"FIDO {os.Id} {d.Count}";
                if (ids.Length > 0 && !d[0].Url.StartsWith("fido:")) return string.Join("\n", await Task.WhenAll(d.Select(CheckAsync)));
                return await CheckAsync(d[0]);

                async Task<string> CheckAsync(Download item)
                {
                    try
                    {
                        var first = await res.FinalizeAsync(item, cts.Token);
                        using var r = await Resolver.RetryAsync(() =>
                        {
                            var req = new HttpRequestMessage(HttpMethod.Get, first.Url); req.Headers.Range = new(0, 1023);
                            return http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                        }, cts.Token);
                        long size = r.Content.Headers.ContentRange?.Length ?? r.Content.Headers.ContentLength ?? 0;
                        bool ok = r.IsSuccessStatusCode && r.Content.Headers.ContentType?.MediaType != "text/html" && size > 100_000;
                        var sum = ok ? await res.ChecksumAsync(first, cts.Token) : null;
                        return $"{(ok ? "OK  " : "BAD ")} {os.Id} n={d.Count} {(int)r.StatusCode} {Fmt.Size(size)} sum={sum?.Length.ToString() ?? "none"} {(ids.Length > 0 ? item.Label + " " + item.Arch : string.Join(" ; ", d.Take(4).Select(x => x.Label)))} | {first.Url.Split('?')[0]}";
                    }
                    catch (Exception e) when (ids.Length > 0) { return $"FAIL {os.Id} {item.Label} {e.Message.ReplaceLineEndings(" ")} | {item.Url}"; }
                }
            }
            catch (Exception e) { return $"FAIL {os.Id} {e.Message.ReplaceLineEndings(" ")}"; }
            finally { gate.Release(); }
        }));
        await File.WriteAllLinesAsync(report, lines.Order());
    }

    /// <summary>BoomStick.exe --fetch report.txt id-file-or-address ...: downloads, verifies and unpacks without flashing.</summary>
    public static async Task FetchAsync(string report, string[] what)
    {
        using var http = Resolver.NewClient(); var res = new Resolver(http); var get = new Downloader(new Progress<Update>()); var o = new List<string>();
        foreach (var w in what)
            try
            {
                string file = w, sum = "local";
                if (!File.Exists(w))
                {
                    var d = w.StartsWith("http") ? new Download(w, w, null, 0, "x64") : await res.FinalizeAsync((await res.ResolveAsync(Catalog.Load().Single(x => x.Id == w), default))[0], default);
                    file = await get.GetAsync(d.Url, 1L << 40, default);
                    sum = await res.ChecksumAsync(d, default) ?? "none";
                    if (sum != "none") await get.VerifyAsync(file, sum, default);
                }
                var img = await Unpacker.UnpackAsync(file, null, 1L << 40, new Progress<Update>(), default);
                using var f = File.OpenRead(img);
                o.Add($"PASS {w} checksum={sum} raw={Flasher.IsRawBootable(img)} {img} sha256={Convert.ToHexString(await SHA256.HashDataAsync(f))}");
            }
            catch (StepsException e) { o.Add($"STEPS {w} {e.Message} || {string.Join(" | ", e.Steps)}"); }
            catch (Exception e) { o.Add($"FAIL {w} {e.GetType().Name} {e.Message}"); }
        File.WriteAllLines(report, o);
    }

    /// <summary>Flashes the only attached virtual disk through the real elevated worker. Never touches physical disks.</summary>
    public static async Task FlashVirtualAsync(string image, string log)
    {
        try
        {
            var disk = Disks.List(true).Single(d => d.Bus == 15);
            foreach (var (why, bad, virt) in new[] { ("changed disk", disk with { Size = disk.Size - 512 }, true), ("non-USB disk", disk, false) })
            {
                try { await Worker.RunElevatedAsync(image, bad, new Progress<Update>(), CancellationToken.None, virt); File.WriteAllText(log, "FAIL accepted a " + why); return; }
                catch (IOException x) when (x.Message.Contains("Nothing was erased")) { }
            }
            var warn = await Worker.RunElevatedAsync(image, disk, new Progress<Update>(u => { }), CancellationToken.None, true);
            File.WriteAllText(log, "PASS (refused a changed disk and a non-USB disk first) " + warn);
        }
        catch (Exception e) { File.WriteAllText(log, "FAIL " + e); }
    }

    /// <summary>Checks the write and verify logic against an ordinary file, plus checksum parsing.</summary>
    public static void SelfTest(string report)
    {
        var o = new List<string>(); void T(string n, bool ok) => o.Add((ok ? "PASS " : "FAIL ") + n);
        var dir = Directory.CreateTempSubdirectory("boomstick-test-").FullName;
        try
        {
            foreach (var size in new[] { 700, (1 << 20) + 5, (9 << 20) + 1234 })
            {
                string img = Path.Combine(dir, "i"), disk = Path.Combine(dir, "d"); long cap = 32 << 20;
                var data = RandomNumberGenerator.GetBytes(size); data[510] = 0x55; data[511] = 0xAA; File.WriteAllBytes(img, data);
                var junk = new byte[cap]; Array.Fill(junk, (byte)0xEE); File.WriteAllBytes(disk, junk);
                using (var h = Native.OpenDevice(disk, true)) using (var s = File.OpenRead(img)) new Flasher((_, _) => { }, default).WriteImage(s, h, cap, 512);
                var got = File.ReadAllBytes(disk);
                T($"write {size} bytes", got.AsSpan(0, size).SequenceEqual(data));
                T($"old partition backup cleared ({size})", got.AsSpan((int)cap - (1 << 20)).IndexOfAnyExcept((byte)0) < 0);
                T($"raw bootable detected ({size})", Flasher.IsRawBootable(img));
            }
            var plain = Path.Combine(dir, "p"); File.WriteAllBytes(plain, new byte[4096]); T("plain ISO not treated as raw", !Flasher.IsRawBootable(plain));
            string a = new('a', 64), b = new('b', 64);
            T("checksum list picks the exact file", Resolver.ParseChecksum($"{a}  xx-os.iso\n{b} *os.iso\n", "os.iso", false) == b);
            T("checksum BSD style", Resolver.ParseChecksum($"SHA256 (os.iso) = {a}", "os.iso", false) == a);
            T("checksum for other file ignored", Resolver.ParseChecksum($"{a}  other.iso", "os.iso", false) is null);
            T("no system disk offered", Disks.List().All(d => d.Blocked is not null || !d.Letters.Contains(Environment.SystemDirectory[..1])));
            T("file name after #", Resolver.FileOf("https://x.org/download?a=1#os-1.2.iso") == "os-1.2.iso");
            T("file name from path", Resolver.FileOf("https://x.org/a%20b/os.iso/download?x=1") == "os.iso");
            T("every listed system has a download", Catalog.Load().All(e => !e.OwnIsoOnly));
            T("natural sort", Natural.Instance.Compare("/22.10/", "/22.9/") > 0);
        }
        catch (Exception e) { o.Add("FAIL " + e); }
        finally { Directory.Delete(dir, true); }
        File.WriteAllLines(report, o);
    }
}

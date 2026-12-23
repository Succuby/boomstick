using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace BoomStick;

/// <summary>Writes an image to a disk. Runs only in the elevated worker.</summary>
public class Flasher(Action<string, double> report, CancellationToken ct)
{
    const int Chunk = 1 << 20, Buf = 4 << 20;
    const long Fat32Max = 32L << 30, Fat32File = uint.MaxValue;

    /// <summary>True if the image has its own boot record, so it can be copied to the stick sector by sector.</summary>
    public static bool IsRawBootable(string image)
    {
        using var f = File.OpenRead(image);
        var b = new byte[512];
        if (f.ReadAtLeast(b, 512, false) < 512 || b[510] != 0x55 || b[511] != 0xAA) return false;
        // Either a partition entry or boot code must be present.
        return Enumerable.Range(0, 4).Any(i => b[446 + i * 16 + 4] != 0) || b.AsSpan(0, 440).IndexOfAnyExcept((byte)0) >= 0;
    }

    public void Flash(string image, UsbDisk want, bool allowVirtual)
    {
        report("Checking the stick", -1);
        Recheck(image, want, allowVirtual);
        if (IsRawBootable(image)) WriteRaw(image, want, allowVirtual);
        else CopyFiles(image, want, allowVirtual);
    }

    /// <summary>Reads the disk list again and refuses if anything differs from what the user confirmed.</summary>
    static UsbDisk Recheck(string image, UsbDisk want, bool allowVirtual)
    {
        var d = Disks.List(allowVirtual).SingleOrDefault(x => x.Number == want.Number);
        if (d is null || !d.SameAs(want)) throw new InvalidOperationException("The USB stick changed since you confirmed it. Nothing was erased.");
        if (d.Blocked is not null) throw new InvalidOperationException(d.Blocked + " Nothing was erased.");
        if (d.Letters.Contains(Path.GetFullPath(image)[..1].ToUpperInvariant())) throw new InvalidOperationException("The image is stored on the stick you want to erase. Copy it to another drive first.");
        return d;
    }

    // ------------------------------------------------------------ Raw images (most Linux and BSD)
    void WriteRaw(string image, UsbDisk want, bool allowVirtual)
    {
        using var src = new FileStream(image, FileMode.Open, FileAccess.Read, FileShare.Read, Buf, FileOptions.SequentialScan);
        if (src.Length > want.Size) throw new InvalidOperationException($"The image needs {Fmt.Size(src.Length)}, but the stick holds {Fmt.Size(want.Size)}. Nothing was erased.");
        var disk = Recheck(image, want, allowVirtual);
        var locks = new List<SafeFileHandle>();
        try
        {
            LockVolumes(disk, locks);
            using var h = Native.OpenDevice($@"\\.\PhysicalDrive{disk.Number}", true);
            ct.ThrowIfCancellationRequested();
            Native.Control(h, Native.DeleteLayout);
            WriteImage(src, h, disk.Size, disk.SectorSize);
            Native.Control(h, Native.UpdateProperties);
        }
        finally { locks.ForEach(l => l.Dispose()); }
    }

    /// <summary>
    /// Writes and verifies everything except the first block, which goes last. The stick has no partition
    /// table until then, so Windows cannot mount it and change it halfway.
    /// </summary>
    public void WriteImage(Stream src, SafeFileHandle h, long diskSize, int sector)
    {
        long total = src.Length;
        using var a = new AlignedBuffer(Buf); using var b = new AlignedBuffer(Buf);
        using var first = new AlignedBuffer(Chunk);
        first.Span.Clear();
        Native.WriteAt(h, 0, first.Span);
        long tail = (diskSize - Chunk) / sector * sector;
        if (tail >= Chunk) Native.WriteAt(h, tail, first.Span[..(int)((diskSize - tail) / sector * sector)]); // old backup partition table
        int firstLen = Pad(src.ReadAtLeast(first.Span, Chunk, false), sector);

        var clock = Stopwatch.StartNew();
        for (long pos = Chunk; pos < total;)
        {
            ct.ThrowIfCancellationRequested();
            int n = Fill(src, a.Span, sector);
            Native.WriteAt(h, pos, a.Span[..n]);
            pos += n;
            Progress("Writing", pos, total, clock);
        }
        Native.Flush(h);

        src.Position = Chunk; clock.Restart();
        for (long pos = Chunk; pos < total;)
        {
            ct.ThrowIfCancellationRequested();
            int n = Fill(src, a.Span, sector);
            Native.ReadAt(h, pos, b.Span[..n]);
            Compare(a.Span[..n], b.Span[..n], pos);
            pos += n;
            Progress("Verifying", pos, total, clock);
        }
        Native.WriteAt(h, 0, first.Span[..firstLen]);
        Native.Flush(h);
        Native.ReadAt(h, 0, b.Span[..firstLen]);
        Compare(first.Span[..firstLen], b.Span[..firstLen], 0);
    }

    static int Pad(int n, int sector) => (n + sector - 1) / sector * sector;
    static int Fill(Stream s, Span<byte> buf, int sector)
    {
        int n = s.ReadAtLeast(buf, buf.Length, false), padded = Pad(n, sector);
        if (n == 0) throw new IOException("The image file ended early.");
        buf[n..padded].Clear();
        return padded;
    }
    static void Compare(ReadOnlySpan<byte> want, ReadOnlySpan<byte> got, long pos)
    {
        if (!want.SequenceEqual(got)) throw new IOException($"Verification failed near {Fmt.Size(pos)}. The stick returned different data than was written, so it may be faulty or have fake capacity.");
    }
    void Progress(string what, long done, long total, Stopwatch clock)
    {
        done = Math.Min(done, total);
        double speed = done / Math.Max(0.1, clock.Elapsed.TotalSeconds);
        report($"{what} · {Fmt.Size(done)} of {Fmt.Size(total)} · {Fmt.Size((long)speed)}/s", 100.0 * done / total);
    }

    static void LockVolumes(UsbDisk disk, List<SafeFileHandle> locks)
    {
        foreach (var v in disk.Volumes)
        {
            var h = Native.OpenDevice(v, false);
            locks.Add(h);
            bool ok = false;
            for (int i = 0; i < 20 && !(ok = Native.Control(h, Native.LockVolume)); i++) Thread.Sleep(250);
            if (!ok) throw new IOException("Another program is using the stick. Close any open files or Explorer windows on it and try again. Nothing was erased.");
            Native.Control(h, Native.DismountVolume);
        }
    }

    // ------------------------------------------------------------ Windows and other UEFI installers
    void CopyFiles(string image, UsbDisk want, bool allowVirtual)
    {
        report("Opening the image", -1);
        string img = Quote(Path.GetFullPath(image));
        try
        {
            var letter = Ps($"$i = Mount-DiskImage -ImagePath {img} -StorageType ISO -Access ReadOnly -PassThru; for($n=0;$n -lt 20;$n++){{ $v = $i | Get-Volume; if($v.DriveLetter){{ break }}; Start-Sleep -Milliseconds 250 }}; $v.DriveLetter").Trim();
            if (letter.Length != 1) throw new InvalidOperationException("Windows could not open this image. Nothing was erased.");
            var root = letter + @":\";
            bool windows = File.Exists(root + @"sources\boot.wim") && File.Exists(root + "bootmgr");
            bool uefi = Directory.Exists(root + @"efi\boot") && Directory.GetFiles(root + @"efi\boot", "boot*.efi").Length > 0;
            if (!windows && !uefi) throw new InvalidOperationException("This image cannot start from a USB stick. Nothing was erased.");

            var files = new DirectoryInfo(root).GetFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 });
            var wim = files.FirstOrDefault(f => f.Length > Fat32File && f.Name.Equals("install.wim", StringComparison.OrdinalIgnoreCase));
            if (files.FirstOrDefault(f => f.Length > Fat32File && f != wim) is { } big)
                throw new InvalidOperationException($"{big.Name} is larger than 4 GB and cannot be stored on a boot stick. Nothing was erased.");
            long total = files.Sum(f => f.Length), cap = Math.Min(want.Size, Fat32Max);
            if (total + (200L << 20) > cap) throw new InvalidOperationException($"This image needs a stick of at least {Fmt.Size(total + (200L << 20))}. Nothing was erased.");

            var disk = Recheck(image, want, allowVirtual);
            ct.ThrowIfCancellationRequested();
            report("Erasing and formatting the stick", -1);
            var target = Ps($$"""
                $n = {{disk.Number}}
                if ((Get-Disk -Number $n).PartitionStyle -ne 'RAW') { Clear-Disk -Number $n -RemoveData -RemoveOEM -Confirm:$false }
                if ((Get-Disk -Number $n).PartitionStyle -eq 'RAW') { Initialize-Disk -Number $n -PartitionStyle MBR } else { Set-Disk -Number $n -PartitionStyle MBR }
                $free = (Get-Disk -Number $n).LargestFreeExtent
                $p = New-Partition -DiskNumber $n -Size ([Math]::Min($free, {{Fat32Max - (4L << 20)}})) -IsActive -AssignDriveLetter
                $null = $p | Format-Volume -FileSystem FAT32 -NewFileSystemLabel '{{(windows ? "WINSETUP" : "BOOMSTICK")}}' -Force -Confirm:$false
                (Get-Partition -DiskNumber $n -PartitionNumber $p.PartitionNumber).DriveLetter
                """).Trim();
            if (target.Length != 1 || target[0] == Environment.SystemDirectory[0]) throw new IOException("Formatting the stick failed.");
            if (!Disks.List(allowVirtual).Any(d => d.Number == disk.Number && d.Letters.Contains(target))) throw new IOException("The formatted stick could not be found again.");
            var dst = target + @":\";

            long done = 0; var clock = Stopwatch.StartNew();
            var sums = new List<(string Path, long Len, byte[] Hash)>();
            foreach (var f in files.Where(f => f != wim))
            {
                var to = dst + f.FullName[root.Length..];
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                sums.Add((to, f.Length, Copy(f.FullName, to, ref done, total, clock)));
            }
            if (wim is not null) SplitWim(wim, dst, done, total);

            report("Finishing writes", -1);
            Ps($"Write-VolumeCache -DriveLetter {target}");
            long check = 0, all = sums.Sum(s => s.Len); clock.Restart();
            using var buf = new AlignedBuffer(Buf);
            foreach (var s in sums) VerifyFile(s, buf.Span, ref check, all, clock);

            if (windows) MakeBiosBootable(root, target);
        }
        finally { try { Ps($"Dismount-DiskImage -ImagePath {img} | Out-Null", false); } catch { } }
    }

    byte[] Copy(string from, string to, ref long done, long total, Stopwatch clock)
    {
        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        using var i = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan);
        using var o = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.WriteThrough);
        var buf = new byte[Buf];
        for (int n; (n = i.Read(buf)) > 0;)
        {
            ct.ThrowIfCancellationRequested();
            o.Write(buf, 0, n); hash.AppendData(buf, 0, n);
            done += n; Progress("Copying", done, total, clock);
        }
        return hash.GetHashAndReset();
    }

    void VerifyFile((string Path, long Len, byte[] Hash) s, Span<byte> buf, ref long done, long total, Stopwatch clock)
    {
        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        // 0x20000000 bypasses the Windows cache, so this reads the stick itself.
        using var h = File.OpenHandle(s.Path, FileMode.Open, FileAccess.Read, FileShare.Read, (FileOptions)0x20000000);
        long pos = 0;
        while (pos < s.Len)
        {
            ct.ThrowIfCancellationRequested();
            int n = RandomAccess.Read(h, buf, pos);
            if (n == 0) break;
            hash.AppendData(buf[..n]); pos += n; done += n;
            Progress("Verifying", done, total, clock);
        }
        if (pos != s.Len || !hash.GetHashAndReset().AsSpan().SequenceEqual(s.Hash)) throw new IOException($"Verification failed for {Path.GetFileName(s.Path)}. The stick may be faulty.");
    }

    /// <summary>FAT32 cannot hold files over 4 GB. Windows Setup accepts install.wim split into .swm parts.</summary>
    void SplitWim(FileInfo wim, string dst, long done, long total)
    {
        Directory.CreateDirectory(dst + "sources");
        report("Splitting the Windows image", 100.0 * done / total);
        var psi = Tool(Path.Combine(Environment.SystemDirectory, "dism.exe"), "/English", "/Split-Image", $"/ImageFile:{wim.FullName}", $@"/SWMFile:{dst}sources\install.swm", "/FileSize:3800", "/CheckIntegrity");
        using var p = Process.Start(psi)!;
        using var reg = ct.Register(() => { try { p.Kill(true); } catch { } });
        var err = p.StandardError.ReadToEndAsync();
        var log = new System.Text.StringBuilder(); var line = new System.Text.StringBuilder();
        for (int c; (c = p.StandardOutput.Read()) >= 0;)
        {
            log.Append((char)c);
            if (c is not ('\r' or '\n')) { line.Append((char)c); continue; }
            if (Regex.Match(line.ToString(), @"(\d+\.\d)%") is { Success: true } m)
                report("Copying the Windows image", 100.0 * (done + wim.Length * double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) / 100) / total);
            line.Clear();
        }
        p.WaitForExit();
        ct.ThrowIfCancellationRequested();
        if (p.ExitCode != 0) throw new IOException("Splitting install.wim failed: " + (log + err.Result).Trim());
    }

    /// <summary>UEFI PCs start from the FAT32 files alone. Older BIOS PCs also need Microsoft's boot sector.</summary>
    void MakeBiosBootable(string root, string target)
    {
        var tool = root + @"boot\bootsect.exe";
        if (!File.Exists(tool)) return;
        // The tool comes from the image, so run it only if Microsoft signed it.
        var signer = Ps($"$s = Get-AuthenticodeSignature -LiteralPath {Quote(tool)}; if ($s.Status -eq 'Valid') {{ $s.SignerCertificate.Subject }}", false);
        if (!signer.Contains("O=Microsoft Corporation")) { Warning = "The stick starts on UEFI PCs. Older BIOS-only PCs may not start from it."; return; }
        try
        {
            using var p = Process.Start(Tool(tool, "/nt60", target + ":", "/mbr", "/force"))!;
            var e = p.StandardError.ReadToEndAsync(); p.StandardOutput.ReadToEnd(); p.WaitForExit(); _ = e.Result;
            if (p.ExitCode != 0) Warning = "The stick starts on UEFI PCs. Adding support for older BIOS PCs failed.";
        }
        catch (System.ComponentModel.Win32Exception) { Warning = "The stick starts on UEFI PCs only, because this image is for another processor type."; }
    }
    public string? Warning { get; private set; }

    static string Quote(string s) => "'" + s.Replace("'", "''").Replace("\u2019", "\u2019\u2019").Replace("\u2018", "\u2018\u2018") + "'";
    static ProcessStartInfo Tool(string exe, params string[] args)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        return psi;
    }
    static string Ps(string script, bool check = true)
    {
        script = "$ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue'; [Console]::OutputEncoding=[Text.Encoding]::UTF8\ntry {\n" + script + "\n} catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }";
        using var p = Process.Start(Tool(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand",
            Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script))))!;
        var err = p.StandardError.ReadToEndAsync(); var o = p.StandardOutput.ReadToEnd(); p.WaitForExit();
        if (check && p.ExitCode != 0) throw new IOException(err.Result.Trim());
        return o;
    }
}

using System.IO;
using System.IO.Compression;
using SharpCompress.Archives;
using SharpCompress.Common;

namespace BoomStick;

/// <summary>A problem the user can solve. Steps say how.</summary>
public class StepsException(string message, params string[] steps) : Exception(message)
{
    public string[] Steps { get; } = steps;
}

/// <summary>A disk image inside an archive.</summary>
public record ArchiveImage(string Key, long Size)
{
    public override string ToString() => $"{Path.GetFileName(Key.Replace('\\', '/'))}  ({Fmt.Size(Size)})";
}

/// <summary>Gets disk images out of 7z, RAR, ZIP, TAR, gz, xz, bz2, zst and lzma files.</summary>
public static class Unpacker
{
    enum Kind { None, SevenZip, Rar, Zip, Tar, Gz, Xz, Bz2, Zst, Lzma }
    static readonly string[] ImageExt = [".iso", ".img", ".bin", ".raw", ".usb", ".usb-dd"];
    static readonly string[] PackedExt = [".7z", ".rar", ".zip", ".tar", ".gz", ".xz", ".bz2", ".zst", ".lzma"];

    static Kind Detect(string file)
    {
        var b = new byte[262];
        using (var f = File.OpenRead(file)) f.ReadAtLeast(b, b.Length, false);
        bool Is(params byte[] m) => b.AsSpan().StartsWith(m);
        return Is(0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C) ? Kind.SevenZip : Is(0x52, 0x61, 0x72, 0x21, 0x1A, 0x07) ? Kind.Rar : Is(0x50, 0x4B, 3, 4) ? Kind.Zip
            : Is(0x1F, 0x8B) ? Kind.Gz : Is(0xFD, 0x37, 0x7A, 0x58, 0x5A) ? Kind.Xz : Is(0x42, 0x5A, 0x68) ? Kind.Bz2 : Is(0x28, 0xB5, 0x2F, 0xFD) ? Kind.Zst
            : b.AsSpan(257, 5).SequenceEqual("ustar"u8) ? Kind.Tar : file.EndsWith(".lzma", StringComparison.OrdinalIgnoreCase) ? Kind.Lzma : Kind.None;
    }
    static bool IsArchive(Kind k) => k is Kind.SevenZip or Kind.Rar or Kind.Zip or Kind.Tar;
    static string NameOf(Kind k) => k switch { Kind.SevenZip => "7z", Kind.Rar => "RAR", Kind.Tar => "TAR", _ => k.ToString().ToUpperInvariant() };

    /// <summary>Lists the images in an archive. Returns null if the file is not an archive. Throws StepsException if it cannot be used.</summary>
    public static (string Type, List<ArchiveImage> Images)? Inspect(string file)
    {
        var kind = Detect(file);
        if (kind == Kind.None) { CheckPlainFile(file); return null; }
        if (!IsArchive(kind)) return (NameOf(kind), []);
        using var a = Open(file, kind);
        return (NameOf(kind), Find(a, kind).Select(e => new ArchiveImage(e.Key!, e.Size)).ToList());
    }

    static void CheckPlainFile(string file)
    {
        switch (Path.GetExtension(file).ToLowerInvariant())
        {
            case ".dmg":
                throw new StepsException("This is a Mac disk image. Windows PCs cannot start from it.", "Look on the download page for an ISO or IMG version for PCs.", "If you want a macOS installer, create it on a Mac with Apple's createinstallmedia command.");
            case ".qcow2" or ".vmdk" or ".vdi" or ".vhd" or ".vhdx" or ".ova" or ".ovf":
                throw new StepsException("This is a virtual machine disk, not an installer.", "To try the system, open this file in VirtualBox, VMware or Hyper-V.", "For a USB stick, look on the download page for an ISO or IMG version.");
            case ".exe" or ".msi":
                throw new StepsException("This is a Windows program, not a disk image.", "It may be a self-extracting archive. If you trust where it came from, open it with 7-Zip and look for an ISO or IMG file.", "Otherwise, look on the download page for an ISO or IMG version.", "Then choose that file here.");
            case ".torrent":
                throw new StepsException("This is a torrent file. It only points to the download.", "Open it in a torrent program and wait for the download to finish.", "Choose the downloaded ISO or IMG file here.");
            case ".r00" or ".r01" or ".z01" or ".002" or ".003":
                throw new StepsException("This is a later part of a split archive.", "Put all parts in the same folder.", "Choose the first part here. It usually ends in .001, .part1.rar, .rar or .zip.");
        }
    }

    static IArchive Open(string file, Kind kind)
    {
        try
        {
            if (kind == Kind.Zip)
            {
                // The library reports an encrypted ZIP as unreadable, so look at the flag in its first header.
                var h = new byte[7];
                using var f = File.OpenRead(file);
                if (f.ReadAtLeast(h, 7, false) == 7 && (h[6] & 1) != 0) throw Locked();
            }
            var first = new FileInfo(file);
            var parts = ArchiveFactory.GetFileParts(first).ToList();
            var a = parts.Count > 1 ? ArchiveFactory.Open(parts, new()) : ArchiveFactory.Open(first, new());
            if (a.Entries.Any(e => e.IsEncrypted)) { a.Dispose(); throw Locked(); }
            return a;
        }
        catch (StepsException) { throw; }
        catch (Exception e) when (e is System.Security.Cryptography.CryptographicException || e.GetType().Name.Contains("Crypto") || e.Message.Contains("password", StringComparison.OrdinalIgnoreCase) || e.Message.Contains("encrypt", StringComparison.OrdinalIgnoreCase)) { throw Locked(); }
        catch (Exception e) when (e is not (OutOfMemoryException or UnauthorizedAccessException)) { throw Damaged(kind, e); }
    }

    static StepsException Locked() => new("This archive is protected with a password.",
        "Find the password. It is often on the download page.",
        "Install 7-Zip from 7-zip.org if you don't have it.",
        "Right-click the archive, choose 7-Zip, then Extract Here, and enter the password.",
        "Click \"Use my own ISO\" and choose the extracted ISO or IMG file.");

    static StepsException Damaged(Kind k, Exception? e = null) => new($"This {NameOf(k)} file could not be read" + (e is null ? "." : $" ({e.Message.TrimEnd('.')})."),
        "If it is one part of a split archive, put all parts in the same folder and choose the first part.",
        "Otherwise the download is probably incomplete. Download it again.",
        "If it still fails, extract it with 7-Zip (7-zip.org) and choose the ISO or IMG file here.");

    /// <summary>Images first, largest on top. Packed images such as os.iso.xz count if there is no plain one.</summary>
    static List<IArchiveEntry> Find(IArchive a, Kind kind)
    {
        var files = a.Entries.Where(e => !e.IsDirectory && !string.IsNullOrEmpty(e.Key)).ToList();
        List<IArchiveEntry> With(string[] ext) => files.Where(e => ext.Contains(Path.GetExtension(e.Key!).ToLowerInvariant()) && e.Size >= 64 * 1024).OrderByDescending(e => e.Size).ToList();
        var hits = With(ImageExt);
        // Small .bin and .img files are usually firmware or parts of a system, not the system itself.
        if (hits.Count > 1) hits = hits.Where(e => e.Size >= hits[0].Size / 50).ToList();
        if (hits.Count == 0) hits = With(PackedExt);
        if (hits.Count > 0) return hits;

        bool Has(string end) => files.Any(e => e.Key!.Replace('\\', '/').EndsWith(end, StringComparison.OrdinalIgnoreCase));
        if (Has("sources/boot.wim") || Has("efi/boot/bootx64.efi"))
            throw new StepsException($"This {NameOf(kind)} file holds the loose files of a boot disk instead of an ISO.",
                "Format your stick as FAT32 in File Explorer.", "Extract everything from the archive straight onto the stick, not into a subfolder.",
                "The stick will start on PCs with UEFI. If a file is over 4 GB, look for an ISO version instead.");
        var names = string.Join(", ", files.OrderByDescending(e => e.Size).Take(3).Select(e => Path.GetFileName(e.Key!.Replace('\\', '/'))));
        throw new StepsException($"There is no ISO or IMG file in this {NameOf(kind)} file." + (names.Length > 0 ? $" It contains {names}{(files.Count > 3 ? $" and {files.Count - 3} more" : "")}." : " It is empty."),
            "Extract the archive (right-click, then Extract All, or use 7-Zip).", "Look for a README or install guide inside and follow it. Some systems have their own way to make a stick.",
            "Or look on the download page for an ISO or IMG version, and choose that file here.");
    }

    /// <summary>Returns a plain disk image. The file itself is returned if nothing needs unpacking.</summary>
    public static async Task<string> UnpackAsync(string file, string? key, long maxSize, IProgress<Update> progress, CancellationToken ct)
    {
        var current = file;
        try
        {
            for (int depth = 0; ; depth++)
            {
                var kind = Detect(current);
                if (kind == Kind.None) { CheckPlainFile(current); return current; }
                if (depth == 3) throw new StepsException("This file contains archives inside archives.", "Extract it with 7-Zip until you see an ISO or IMG file.", "Choose that file here.");
                var from = current; var k = depth == 0 ? key : null;
                var next = await Task.Run(() => IsArchive(kind) ? FromArchive(from, kind, k, maxSize, progress, ct) : FromStream(from, kind, maxSize, progress, ct), ct);
                if (current != file) File.Delete(current);
                current = next;
            }
        }
        catch { if (current != file) try { File.Delete(current); } catch { } throw; }
    }

    static string Target(string name) => Path.Combine(Downloader.Folder, $"unpacked-{Guid.NewGuid().ToString("N")[..6]}-" + string.Concat(Path.GetFileName(name.Replace('\\', '/')).Split(Path.GetInvalidFileNameChars())));

    static string FromArchive(string file, Kind kind, string? key, long maxSize, IProgress<Update> progress, CancellationToken ct)
    {
        using var a = Open(file, kind);
        var found = Find(a, kind);
        var entry = found.FirstOrDefault(e => e.Key == key) ?? found[0];
        if (entry.Size > maxSize) throw TooBig(entry.Size, maxSize);
        try
        {
            using var src = entry.OpenEntryStream();
            // The library does not reject a wrong CRC-32 in every format, so check it here.
            return Save(src, Target(entry.Key!), entry.Size, kind != Kind.Tar && entry.Crc != 0 ? (uint)entry.Crc : null, kind, maxSize, progress, null, ct);
        }
        catch (Exception e) when (e is SharpCompressException or InvalidDataException or EndOfStreamException or IndexOutOfRangeException) { throw Damaged(kind, e); }
    }

    static string FromStream(string file, Kind kind, long maxSize, IProgress<Update> progress, CancellationToken ct)
    {
        using var raw = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);
        try
        {
            using Stream src = kind switch
            {
                Kind.Gz => new GZipStream(raw, CompressionMode.Decompress),
                Kind.Xz => new SharpCompress.Compressors.Xz.XZStream(raw),
                Kind.Bz2 => new SharpCompress.Compressors.BZip2.BZip2Stream(raw, SharpCompress.Compressors.CompressionMode.Decompress, true),
                Kind.Zst => new SharpCompress.Compressors.ZStandard.DecompressionStream(raw, 0, true, false),
                _ => Lzma(raw)
            };
            return Save(src, Target(Path.GetFileNameWithoutExtension(file)), 0, null, kind, maxSize, progress, raw, ct);
        }
        catch (Exception e) when (e is SharpCompressException or InvalidDataException or EndOfStreamException or SharpCompress.Compressors.ZStandard.ZstdException) { throw Damaged(kind, e); }
    }

    static string Save(Stream src, string target, long size, uint? crc, Kind kind, long maxSize, IProgress<Update> progress, FileStream? raw, CancellationToken ct)
    {
        var drive = new DriveInfo(target);
        if (size + (300L << 20) > drive.AvailableFreeSpace) throw NoSpace(size, drive);
        try
        {
            using (var o = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 20))
            {
                var buf = new byte[1 << 20]; long done = 0; int k = 0; uint c = uint.MaxValue;
                for (int n; (n = src.Read(buf, 0, buf.Length)) > 0;)
                {
                    ct.ThrowIfCancellationRequested();
                    if ((done += n) > maxSize) throw TooBig(done, maxSize);
                    if (crc is not null) c = Crc32(c, buf.AsSpan(0, n));
                    o.Write(buf, 0, n);
                    if (k++ % 32 != 0) continue;
                    if (drive.AvailableFreeSpace < 300L << 20) throw NoSpace(size, drive);
                    progress.Report(new($"Unpacking {NameOf(kind)} · {Fmt.Size(done)}", size > 0 ? 100.0 * done / size : raw is not null ? 100.0 * raw.Position / raw.Length : -1));
                }
                if (done == 0 || (size > 0 && done != size) || (crc is { } want && ~c != want)) throw Damaged(kind);
            }
            return target;
        }
        catch { try { File.Delete(target); } catch { } throw; }
    }

    static StepsException TooBig(long need, long have) => new($"The unpacked image needs more than {Fmt.Size(Math.Min(need, have))}, so it does not fit on this stick.", "Use a larger USB stick.");
    static StepsException NoSpace(long need, DriveInfo d) => new($"There is not enough free space on {d.Name[..2]} to unpack the image" + (need > 0 ? $" ({Fmt.Size(need)})." : "."), $"Free up space on {d.Name[..2]}, for example by emptying the Recycle Bin.", "Try again.");

    static readonly uint[] Table = [.. Enumerable.Range(0, 256).Select(i => { uint c = (uint)i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; return c; })];
    static uint Crc32(uint c, ReadOnlySpan<byte> d) { foreach (var b in d) c = Table[(byte)(c ^ b)] ^ (c >> 8); return c; }

    static Stream Lzma(Stream raw)
    {
        var props = new byte[5]; raw.ReadExactly(props);
        var len = new byte[8]; raw.ReadExactly(len);
        return new SharpCompress.Compressors.LZMA.LzmaStream(props, raw, raw.Length - 13, BitConverter.ToInt64(len));
    }
}

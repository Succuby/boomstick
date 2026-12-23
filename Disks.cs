using System.Management;

namespace BoomStick;

/// <summary>Bus is the Windows storage bus type: 7 = USB, 15 = virtual disk file (only accepted by the self-test).</summary>
public record UsbDisk(int Number, string Name, long Size, string Id, string Serial, int Bus, int SectorSize, bool Removable, string[] Letters, string[] Volumes, string? Blocked)
{
    public string Drives => Letters.Length == 0 ? "no drive letter" : string.Join(" ", Letters.Select(l => l + ":"));
    public override string ToString() => $"{Name}  ·  {Fmt.Size(Size)}  ·  {Drives}" + (Removable ? "" : "  ·  external drive");
    public bool SameAs(UsbDisk o) => Number == o.Number && Size == o.Size && Id == o.Id && Serial == o.Serial && Name == o.Name && Bus == o.Bus;
}

public static class Disks
{
    const string Ns = @"root\Microsoft\Windows\Storage";

    /// <summary>Lists USB disks. System, boot, read-only and offline disks carry a reason in Blocked.</summary>
    public static List<UsbDisk> List(bool includeVirtual = false)
    {
        var removable = new HashSet<int>();
        using (var q = new ManagementObjectSearcher(@"root\cimv2", "SELECT Index, MediaType FROM Win32_DiskDrive"))
            foreach (ManagementObject d in q.Get()) using (d)
                    if ((d["MediaType"] as string)?.Contains("Removable", StringComparison.OrdinalIgnoreCase) == true) removable.Add(Convert.ToInt32(d["Index"]));

        var parts = new List<(int Disk, char Letter, string[] Paths)>();
        using (var q = new ManagementObjectSearcher(Ns, "SELECT DiskNumber, DriveLetter, AccessPaths FROM MSFT_Partition"))
            foreach (ManagementObject p in q.Get()) using (p)
                    parts.Add((Convert.ToInt32(p["DiskNumber"]), Convert.ToChar(p["DriveLetter"] ?? '\0'), p["AccessPaths"] as string[] ?? []));

        char sys = Environment.SystemDirectory[0];
        var res = new List<UsbDisk>();
        using (var q = new ManagementObjectSearcher(Ns, "SELECT * FROM MSFT_Disk"))
            foreach (ManagementObject d in q.Get()) using (d)
                {
                    int bus = Convert.ToInt32(d["BusType"]);
                    if (bus != 7 && !(includeVirtual && bus == 15)) continue;
                    int n = Convert.ToInt32(d["Number"]);
                    long size = Convert.ToInt64(d["Size"]);
                    if (size <= 0) continue; // empty card reader slot
                    var mine = parts.Where(p => p.Disk == n).ToList();
                    var letters = mine.Select(p => p.Letter).Where(char.IsLetter).Select(c => c.ToString()).ToArray();
                    string? blocked =
                        Convert.ToBoolean(d["IsBoot"]) || Convert.ToBoolean(d["IsSystem"]) || letters.Contains(sys.ToString()) ? "Windows is running from this disk."
                        : Convert.ToBoolean(d["IsReadOnly"]) ? "This disk is write-protected."
                        : Convert.ToBoolean(d["IsOffline"]) ? "This disk is offline." : null;
                    res.Add(new UsbDisk(n, (d["FriendlyName"] as string ?? "USB disk").Trim(), size, d["UniqueId"] as string ?? "", (d["SerialNumber"] as string ?? "").Trim(), bus,
                        Convert.ToInt32(d["LogicalSectorSize"]), removable.Contains(n), letters,
                        mine.SelectMany(p => p.Paths).Where(p => p.StartsWith(@"\\?\Volume{")).Select(p => p.TrimEnd('\\')).Distinct().ToArray(), blocked));
                }
        return [.. res.OrderBy(d => d.Number)];
    }
}

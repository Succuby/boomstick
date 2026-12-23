using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BoomStick;

static unsafe partial class Native
{
    public const uint LockVolume = 0x90018, DismountVolume = 0x90020, DeleteLayout = 0x7C100, UpdateProperties = 0x70140;
    const uint ReadWrite = 0xC0000000, NoBuffering = 0x20000000, WriteThrough = 0x80000000;

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint sec, uint disp, uint flags, nint template);
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(SafeFileHandle h, uint code, void* inBuf, uint inLen, void* outBuf, uint outLen, out uint ret, nint ov);
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetFilePointerEx(SafeFileHandle h, long dist, nint newPos, uint method);
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WriteFile(SafeFileHandle h, byte* buf, uint len, out uint done, nint ov);
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReadFile(SafeFileHandle h, byte* buf, uint len, out uint done, nint ov);
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FlushFileBuffers(SafeFileHandle h);

    public static SafeFileHandle OpenDevice(string path, bool raw)
    {
        var h = CreateFile(path, ReadWrite, 3, 0, 3, raw ? NoBuffering | WriteThrough : 0, 0);
        if (h.IsInvalid) throw Fail("Cannot open " + path);
        return h;
    }
    public static bool Control(SafeFileHandle h, uint code) => DeviceIoControl(h, code, null, 0, null, 0, out _, 0);

    public static void WriteAt(SafeFileHandle h, long pos, ReadOnlySpan<byte> data)
    {
        if (!SetFilePointerEx(h, pos, 0, 0)) throw Fail("Seek failed");
        fixed (byte* p = data)
            if (!WriteFile(h, p, (uint)data.Length, out var n, 0) || n != data.Length) throw Fail($"Writing to the stick failed at {Fmt.Size(pos)}");
    }
    public static void ReadAt(SafeFileHandle h, long pos, Span<byte> data)
    {
        if (!SetFilePointerEx(h, pos, 0, 0)) throw Fail("Seek failed");
        fixed (byte* p = data)
            if (!ReadFile(h, p, (uint)data.Length, out var n, 0) || n != data.Length) throw Fail($"Reading back from the stick failed at {Fmt.Size(pos)}");
    }
    public static void Flush(SafeFileHandle h) => FlushFileBuffers(h);
    static Exception Fail(string what) { int e = Marshal.GetLastPInvokeError(); return new System.IO.IOException($"{what}: {new Win32Exception(e).Message}"); }
}

/// <summary>Page-aligned memory, required for unbuffered disk access.</summary>
sealed unsafe class AlignedBuffer(int size) : IDisposable
{
    byte* p = (byte*)NativeMemory.AlignedAlloc((nuint)size, 4096);
    public Span<byte> Span => new(p, size);
    public void Dispose() { if (p != null) NativeMemory.AlignedFree(p); p = null; }
}

using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace BootStick;

public record Job(string Image, UsbDisk Disk, string Pipe, bool AllowVirtual = false);
public record Update(string Stage, double Percent, bool Done = false, string? Error = null, string? Warning = null);

/// <summary>The window runs unprivileged and starts this elevated worker only for the write itself.</summary>
public static class Worker
{
    public static async Task<string?> RunElevatedAsync(string image, UsbDisk disk, IProgress<Update> progress, CancellationToken ct, bool allowVirtual = false)
    {
        var name = "bootstick-" + Guid.NewGuid().ToString("N");
        using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var arg = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new Job(Path.GetFullPath(image), disk, name, allowVirtual)));
        progress.Report(new("Waiting for administrator approval", -1));
        Process proc;
        try { proc = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--worker " + arg) { UseShellExecute = true, Verb = "runas" })!; }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { throw new OperationCanceledException("Administrator approval was declined. Nothing was erased."); }
        using (proc)
        {
            using (var wait = CancellationTokenSource.CreateLinkedTokenSource(ct)) { wait.CancelAfter(30000); await pipe.WaitForConnectionAsync(wait.Token); }
            using var cancel = ct.Register(() => { try { pipe.WriteByte((byte)'C'); } catch { } });
            using var r = new StreamReader(pipe, Encoding.UTF8, false, 4096, true);
            while (await r.ReadLineAsync(CancellationToken.None) is { } line)
            {
                var u = JsonSerializer.Deserialize<Update>(line)!;
                if (u.Error is not null) { ct.ThrowIfCancellationRequested(); throw new IOException(u.Error); }
                if (u.Done) return u.Warning;
                progress.Report(u);
            }
            throw new IOException("The writing process stopped unexpectedly. The stick is probably not usable; flash it again.");
        }
    }

    public static int Run(string arg)
    {
        var job = JsonSerializer.Deserialize<Job>(Convert.FromBase64String(arg))!;
        using var pipe = new NamedPipeClientStream(".", job.Pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
        pipe.Connect(15000);
        using var cts = new CancellationTokenSource();
        // One byte means cancel. A closed pipe means the window is gone, so stop as well.
        _ = Task.Run(async () => { try { _ = await pipe.ReadAtLeastAsync(new byte[1], 1, false); } catch { } cts.Cancel(); });
        var gate = new object(); var last = Stopwatch.StartNew(); string lastStage = "";
        void Send(Update u) { lock (gate) { pipe.Write(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(u) + "\n")); } }
        try
        {
            var f = new Flasher((s, p) =>
            {
                var stage = s.Split('·')[0];
                if (stage == lastStage && last.ElapsedMilliseconds < 150) return;
                lastStage = stage; last.Restart(); Send(new(s, p));
            }, cts.Token);
            f.Flash(job.Image, job.Disk, job.AllowVirtual);
            Send(new("Done", 100, true, null, f.Warning));
            pipe.WaitForPipeDrain();
            return 0;
        }
        catch (Exception e)
        {
            try { Send(new("Failed", 0, false, e is OperationCanceledException ? "Cancelled. The stick may be blank or incomplete." : e.Message)); pipe.WaitForPipeDrain(); } catch { }
            return 1;
        }
    }
}

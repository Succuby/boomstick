using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace BoomStick;

static class Net
{
    /// <summary>
    /// Connects to whichever address of a server answers first. .NET tries them one after another, so a single
    /// dead IPv6 route would otherwise use up the whole connect timeout.
    /// </summary>
    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext c, CancellationToken ct)
    {
        var all = await Dns.GetHostAddressesAsync(c.DnsEndPoint.Host, ct);
        if (all.Length == 0) throw new SocketException((int)SocketError.HostNotFound);
        // Alternate between IPv6 and IPv4, starting with the kind Windows prefers.
        var order = all.GroupBy(a => a.AddressFamily).SelectMany(g => g.Select((a, i) => (a, i))).OrderBy(x => x.i).Select(x => x.a).Take(6).ToList();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var open = new List<Task<Socket>>(); Exception? last = null; int next = 0;
        try
        {
            while (true)
            {
                if (next < order.Count) open.Add(OpenAsync(order[next++], c.DnsEndPoint.Port, stop.Token));
                if (open.Count == 0) throw last!;
                Task ready = Task.WhenAny(open);
                // Give each address a short head start before trying the next one as well.
                if (next < order.Count) await Task.WhenAny(ready, Task.Delay(300, ct)); else await ready;
                ct.ThrowIfCancellationRequested();
                foreach (var t in open.Where(t => t.IsCompleted).ToList())
                {
                    open.Remove(t);
                    if (t.IsCompletedSuccessfully) return new NetworkStream(t.Result, true);
                    last = t.Exception?.InnerException ?? new OperationCanceledException(ct);
                }
            }
        }
        finally
        {
            stop.Cancel();
            foreach (var t in open) _ = t.ContinueWith(x => { if (x.IsCompletedSuccessfully) x.Result.Dispose(); else _ = x.Exception; }, TaskScheduler.Default);
        }
    }

    static async Task<Socket> OpenAsync(IPAddress a, int port, CancellationToken ct)
    {
        var s = new Socket(a.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try { await s.ConnectAsync(a, port, ct); return s; } catch { s.Dispose(); throw; }
    }
}

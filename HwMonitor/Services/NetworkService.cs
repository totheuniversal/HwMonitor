using System.Diagnostics;
using System.Net.NetworkInformation;

namespace HwMonitor.Services;

/// <summary>Total download / upload speed across physical network adapters, in MB/s.</summary>
public sealed class NetworkService
{
    private static readonly string[] SkipWords =
        ["virtual", "hyper-v", "vmware", "virtualbox", "vpn", "tap-", "wan miniport", "loopback", "pseudo", "filter"];

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private long _lastRx, _lastTx;
    private double _lastSeconds;
    private bool _primed;

    public (double DownMBps, double UpMBps) Read()
    {
        long rx = 0, tx = 0;
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up) continue;
            if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            var desc = (ni.Description + " " + ni.Name).ToLowerInvariant();
            if (SkipWords.Any(w => desc.Contains(w))) continue;

            try
            {
                var s = ni.GetIPStatistics();
                rx += s.BytesReceived;
                tx += s.BytesSent;
            }
            catch { /* adapter vanished between calls */ }
        }

        double now = _clock.Elapsed.TotalSeconds;
        double dt = now - _lastSeconds;
        (double, double) result = (0, 0);

        if (_primed && dt > 0)
        {
            const double MB = 1024 * 1024;
            result = (Math.Max(0, rx - _lastRx) / dt / MB, Math.Max(0, tx - _lastTx) / dt / MB);
        }

        _lastRx = rx; _lastTx = tx; _lastSeconds = now; _primed = true;
        return result;
    }
}

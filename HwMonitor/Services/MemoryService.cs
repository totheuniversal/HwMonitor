using System.Runtime.InteropServices;

namespace HwMonitor.Services;

/// <summary>Physical memory (RAM) in GB, the same numbers Task Manager shows.</summary>
public readonly record struct MemoryInfo(double UsedGb, double TotalGb, double AvailableGb, double Load);

public static class MemoryService
{
    private const double GB = 1024.0 * 1024 * 1024;

    public static MemoryInfo Read()
    {
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref m) || m.ullTotalPhys == 0) return default;

        double total = m.ullTotalPhys / GB;
        double avail = m.ullAvailPhys / GB;
        double used = total - avail;
        return new MemoryInfo(used, total, avail, used / total * 100.0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
}

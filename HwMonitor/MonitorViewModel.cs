using System.ComponentModel;
using System.Runtime.CompilerServices;
using HwMonitor.Services;

namespace HwMonitor;

/// <summary>Shared by the dashboard and the mini widget.</summary>
public sealed class MonitorViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private string _cpuName = "Loading…", _gpuName = "Loading…";
    private string _cpuTemp = "—", _cpuClock = "—", _cpuLoadText = "—";
    private string _gpuTemp = "—", _gpuClock = "—", _gpuLoadText = "—";
    private string _netDown = "0.00", _netUp = "0.00";
    private double _cpuLoad, _gpuLoad, _cpuTempValue, _gpuTempValue;
    private string _status = "";

    public string CpuName { get => _cpuName; private set => Set(ref _cpuName, value); }
    public string CpuTemp { get => _cpuTemp; private set => Set(ref _cpuTemp, value); }
    public string CpuClock { get => _cpuClock; private set => Set(ref _cpuClock, value); }
    public string CpuLoadText { get => _cpuLoadText; private set => Set(ref _cpuLoadText, value); }
    public double CpuLoad { get => _cpuLoad; private set => Set(ref _cpuLoad, value); }
    public double CpuTempValue { get => _cpuTempValue; private set => Set(ref _cpuTempValue, value); }

    public string GpuName { get => _gpuName; private set => Set(ref _gpuName, value); }
    public string GpuTemp { get => _gpuTemp; private set => Set(ref _gpuTemp, value); }
    public string GpuClock { get => _gpuClock; private set => Set(ref _gpuClock, value); }
    public string GpuLoadText { get => _gpuLoadText; private set => Set(ref _gpuLoadText, value); }
    public double GpuLoad { get => _gpuLoad; private set => Set(ref _gpuLoad, value); }
    public double GpuTempValue { get => _gpuTempValue; private set => Set(ref _gpuTempValue, value); }

    public string NetDown { get => _netDown; private set => Set(ref _netDown, value); }
    public string NetUp { get => _netUp; private set => Set(ref _netUp, value); }

    public string Status { get => _status; set => Set(ref _status, value); }

    // ---- History for the dashboard charts (last 60 s, newest last) ----
    private const int HistoryLength = 60;
    private double[] _cpuHist = new double[HistoryLength], _gpuHist = new double[HistoryLength];
    private double[] _downHist = new double[HistoryLength], _upHist = new double[HistoryLength];
    private double _netDownValue, _netUpValue, _netScale = 1;
    private string _cpuTempMax = "—", _gpuTempMax = "—";
    private float _cpuMax, _gpuMax;

    public IReadOnlyList<double> CpuLoadHistory => _cpuHist;
    public IReadOnlyList<double> GpuLoadHistory => _gpuHist;
    public IReadOnlyList<double> NetDownHistory => _downHist;
    public IReadOnlyList<double> NetUpHistory => _upHist;
    public double NetDownValue { get => _netDownValue; private set => Set(ref _netDownValue, value); }
    public double NetUpValue { get => _netUpValue; private set => Set(ref _netUpValue, value); }
    /// <summary>Shared top of the network chart (MB/s).</summary>
    public double NetScale { get => _netScale; private set => Set(ref _netScale, value); }
    public string CpuTempMax { get => _cpuTempMax; private set => Set(ref _cpuTempMax, value); }
    public string GpuTempMax { get => _gpuTempMax; private set => Set(ref _gpuTempMax, value); }

    private static double[] Push(double[] a, double v)
    {
        var n = new double[a.Length];
        Array.Copy(a, 1, n, 0, a.Length - 1);
        n[^1] = v;
        return n;
    }

    private void UpdateHistory(HardwareSnapshot hw, (double Down, double Up) net)
    {
        _cpuHist = Push(_cpuHist, hw.CpuLoad ?? 0);
        _gpuHist = Push(_gpuHist, hw.GpuLoad ?? 0);
        _downHist = Push(_downHist, net.Down);
        _upHist = Push(_upHist, net.Up);
        Raise(nameof(CpuLoadHistory)); Raise(nameof(GpuLoadHistory));
        Raise(nameof(NetDownHistory)); Raise(nameof(NetUpHistory));

        NetDownValue = net.Down;
        NetUpValue = net.Up;
        double peak = Math.Max(_downHist.Max(), _upHist.Max());
        NetScale = NiceScale(Math.Max(peak, 0.5));

        if (hw.CpuTemp is float ct && ct > _cpuMax) { _cpuMax = ct; CpuTempMax = $"{ct:0}°C"; }
        if (hw.GpuTemp is float gt && gt > _gpuMax) { _gpuMax = gt; GpuTempMax = $"{gt:0}°C"; }
    }

    /// <summary>Rounds the chart scale up to 1, 2, 5 × 10ⁿ so it doesn't jump every second.</summary>
    private static double NiceScale(double v)
    {
        double p = Math.Pow(10, Math.Floor(Math.Log10(v)));
        foreach (var m in new[] { 1.0, 2.0, 5.0, 10.0 })
            if (v <= m * p) return m * p;
        return 10 * p;
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Raw values kept for the taskbar overlay.</summary>
    public HardwareSnapshot? Last { get; private set; }

    // ---- Memory (RAM) ----
    private string _ramUsed = "—", _ramTotal = "—", _ramAvailable = "—", _ramLoadText = "—", _ramName = "Memory";
    private double _ramLoad;
    private double[] _ramHist = new double[HistoryLength];

    public string RamUsed { get => _ramUsed; private set => Set(ref _ramUsed, value); }
    public string RamTotal { get => _ramTotal; private set => Set(ref _ramTotal, value); }
    public string RamAvailable { get => _ramAvailable; private set => Set(ref _ramAvailable, value); }
    public string RamLoadText { get => _ramLoadText; private set => Set(ref _ramLoadText, value); }
    public double RamLoad { get => _ramLoad; private set => Set(ref _ramLoad, value); }
    /// <summary>Sidebar label, e.g. "32 GB memory".</summary>
    public string RamName { get => _ramName; private set => Set(ref _ramName, value); }
    public IReadOnlyList<double> RamLoadHistory => _ramHist;

    private void UpdateMemory(MemoryInfo mem)
    {
        if (mem.TotalGb <= 0) return;
        RamUsed = $"{mem.UsedGb:0.0} GB";
        RamTotal = $"{mem.TotalGb:0} GB";
        RamAvailable = $"{mem.AvailableGb:0.0} GB";
        RamLoadText = $"{mem.Load:0}%";
        RamLoad = mem.Load;
        RamName = $"{mem.TotalGb:0} GB memory";
        _ramHist = Push(_ramHist, mem.Load);
        Raise(nameof(RamLoadHistory));
    }

    public void Update(HardwareSnapshot hw, (double Down, double Up) net, MemoryInfo mem)
    {
        UpdateMemory(mem);

        Last = hw;

        CpuName = hw.CpuName;
        CpuTemp = hw.CpuTempApprox ? "~" + Temp(hw.CpuTemp) : Temp(hw.CpuTemp);
        CpuClock = Ghz(hw.CpuClockMhz);
        CpuLoadText = Pct(hw.CpuLoad);
        CpuLoad = hw.CpuLoad ?? 0;
        CpuTempValue = hw.CpuTemp ?? 0;

        GpuName = hw.GpuName;
        GpuTemp = Temp(hw.GpuTemp);
        GpuClock = Ghz(hw.GpuClockMhz);
        GpuLoadText = Pct(hw.GpuLoad);
        GpuLoad = hw.GpuLoad ?? 0;
        GpuTempValue = hw.GpuTemp ?? 0;

        NetDown = net.Down.ToString("0.00");
        NetUp = net.Up.ToString("0.00");

        UpdateHistory(hw, net);

        Status = hw.CpuTemp is null
            ? "CPU temperature unavailable — install the PawnIO driver (winget install namazso.PawnIO) and restart the app."
            : hw.CpuTempApprox
                ? "CPU temperature is an ACPI estimate (~). Install PawnIO (winget install namazso.PawnIO) for real core temperature."
                : "";
    }

    private static string Temp(float? v) => v is null ? "—" : $"{v:0}°C";
    private static string Ghz(float? mhz) => mhz is null ? "—" : $"{mhz / 1000f:0.00} GHz";
    private static string Pct(float? v) => v is null ? "—" : $"{v:0}%";

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

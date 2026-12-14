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

    /// <summary>Raw values kept for the taskbar overlay.</summary>
    public HardwareSnapshot? Last { get; private set; }

    public void Update(HardwareSnapshot hw, (double Down, double Up) net)
    {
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

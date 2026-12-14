using System.Diagnostics;
using Microsoft.Win32;

namespace HwMonitor.Services;

/// <summary>
/// Windows-native CPU readings, used when LibreHardwareMonitor can't reach the CPU
/// sensors (PawnIO driver not installed).
///  - Clock: base clock × "% Processor Performance" (same method Task Manager uses).
///  - Temperature: ACPI thermal zone (approximate, not the real core temperature).
/// </summary>
internal sealed class CpuFallback : IDisposable
{
    private readonly PerformanceCounter? _perf;
    private readonly List<PerformanceCounter> _zones = [];
    private readonly float _baseMhz;

    public CpuFallback()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            _baseMhz = Convert.ToSingle(key?.GetValue("~MHz") ?? 0);
        }
        catch { }

        try
        {
            _perf = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total", true);
            _perf.NextValue(); // first sample is always 0
        }
        catch { _perf = null; }

        try
        {
            const string cat = "Thermal Zone Information";
            if (PerformanceCounterCategory.Exists(cat))
            {
                foreach (var inst in new PerformanceCounterCategory(cat).GetInstanceNames())
                {
                    var c = new PerformanceCounter(cat, "Temperature", inst, true);
                    c.NextValue();
                    _zones.Add(c);
                }
            }
        }
        catch { }
    }

    public float? ClockMhz()
    {
        if (_perf is null || _baseMhz <= 0) return null;
        try
        {
            float pct = _perf.NextValue();
            return pct > 0 ? _baseMhz * pct / 100f : null;
        }
        catch { return null; }
    }

    /// <summary>Hottest ACPI thermal zone in °C (counter reports Kelvin).</summary>
    public float? AcpiTemp()
    {
        float? max = null;
        foreach (var z in _zones)
        {
            try
            {
                float c = z.NextValue() - 273.15f;
                if (c > 0 && c < 125 && (max is null || c > max)) max = c;
            }
            catch { }
        }
        return max;
    }

    public void Dispose()
    {
        _perf?.Dispose();
        foreach (var z in _zones) z.Dispose();
    }
}

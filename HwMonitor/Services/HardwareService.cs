using LibreHardwareMonitor.Hardware;

namespace HwMonitor.Services;

public sealed record HardwareSnapshot(
    string CpuName, float? CpuTemp, float? CpuClockMhz, float? CpuLoad,
    string GpuName, float? GpuTemp, float? GpuClockMhz, float? GpuLoad,
    bool CpuTempApprox = false);

/// <summary>Reads CPU / GPU sensors through LibreHardwareMonitorLib.</summary>
public sealed class HardwareService : IDisposable
{
    private readonly Computer _computer;
    private readonly UpdateVisitor _visitor = new();
    private readonly CpuFallback _fallback = new();

    public HardwareService()
    {
        _computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
        _computer.Open();
    }

    public HardwareSnapshot Read()
    {
        _computer.Accept(_visitor);

        var cpu = _computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
        var gpus = _computer.Hardware
            .Where(h => h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
            .ToList();
        // Prefer the discrete GPU over Intel integrated graphics
        var gpu = gpus.FirstOrDefault(g => g.HardwareType != HardwareType.GpuIntel) ?? gpus.FirstOrDefault();

        // Without the PawnIO driver LHM can't read CPU temp/clock -> use Windows counters
        float? cpuTemp = CpuTemp(cpu);
        bool approx = false;
        if (cpuTemp is null)
        {
            cpuTemp = _fallback.AcpiTemp();
            approx = cpuTemp is not null;
        }
        float? cpuClock = CpuClock(cpu) ?? _fallback.ClockMhz();

        return new HardwareSnapshot(
            cpu?.Name ?? "CPU not found", cpuTemp, cpuClock, CpuLoad(cpu),
            gpu?.Name ?? "GPU not found", GpuTemp(gpu), GpuClock(gpu), GpuLoad(gpu),
            approx);
    }

    // ---------- CPU ----------
    private static float? CpuTemp(IHardware? cpu)
    {
        if (cpu is null) return null;
        var temps = Sensors(cpu, SensorType.Temperature)
            .Where(s => !s.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase))
            .ToList();
        string[] preferred = ["Core (Tctl/Tdie)", "CPU Package", "Package", "Core (Tctl)", "Tdie", "Core Max", "Core Average"];
        foreach (var name in preferred)
        {
            var s = temps.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (s is not null) return s.Value;
        }
        return temps.Count > 0 ? temps.Max(t => t.Value) : null;
    }

    private static float? CpuClock(IHardware? cpu)
    {
        if (cpu is null) return null;
        var clocks = Sensors(cpu, SensorType.Clock)
            .Where(s => s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)
                     && !s.Name.Contains("Bus", StringComparison.OrdinalIgnoreCase)
                     && !s.Name.Contains("Effective", StringComparison.OrdinalIgnoreCase))
            .ToList();
        return clocks.Count > 0 ? clocks.Average(s => s.Value!.Value) : null;
    }

    private static float? CpuLoad(IHardware? cpu)
    {
        if (cpu is null) return null;
        var loads = Sensors(cpu, SensorType.Load).ToList();
        return (loads.FirstOrDefault(s => s.Name.Equals("CPU Total", StringComparison.OrdinalIgnoreCase))
             ?? loads.FirstOrDefault(s => s.Name.Contains("Total", StringComparison.OrdinalIgnoreCase)))?.Value;
    }

    // ---------- GPU ----------
    private static float? GpuTemp(IHardware? gpu)
    {
        if (gpu is null) return null;
        var temps = Sensors(gpu, SensorType.Temperature).ToList();
        return (temps.FirstOrDefault(s => s.Name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase))
             ?? temps.FirstOrDefault())?.Value;
    }

    private static float? GpuClock(IHardware? gpu)
    {
        if (gpu is null) return null;
        var clocks = Sensors(gpu, SensorType.Clock).ToList();
        return (clocks.FirstOrDefault(s => s.Name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase))
             ?? clocks.FirstOrDefault())?.Value;
    }

    private static float? GpuLoad(IHardware? gpu)
    {
        if (gpu is null) return null;
        var loads = Sensors(gpu, SensorType.Load).ToList();
        var core = loads.FirstOrDefault(s => s.Name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase));
        if (core is not null) return core.Value;
        // Intel iGPU exposes D3D engine loads instead of "GPU Core"
        var d3d = loads.Where(s => s.Name.Contains("3D", StringComparison.OrdinalIgnoreCase)).ToList();
        return d3d.Count > 0 ? d3d.Max(s => s.Value) : loads.FirstOrDefault()?.Value;
    }

    // ---------- helpers ----------
    private static IEnumerable<ISensor> Sensors(IHardware hw, SensorType type) =>
        hw.Sensors.Concat(hw.SubHardware.SelectMany(s => s.Sensors))
          .Where(s => s.SensorType == type && s.Value.HasValue && s.Value.Value > 0);

    public void Dispose()
    {
        _computer.Close();
        _fallback.Dispose();
    }

    private sealed class UpdateVisitor : IVisitor
    {
        public void VisitComputer(IComputer computer) => computer.Traverse(this);
        public void VisitHardware(IHardware hardware)
        {
            hardware.Update();
            foreach (var sub in hardware.SubHardware) sub.Accept(this);
        }
        public void VisitSensor(ISensor sensor) { }
        public void VisitParameter(IParameter parameter) { }
    }
}

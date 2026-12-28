using System.Collections.Concurrent;
using DashBridge.Core;
using LibreHardwareMonitor.Hardware;

namespace DashBridge.Providers;

public class PcMonitorProvider : ITelemetryProvider
{
    private readonly ConcurrentDictionary<string, float> _metrics = new();
    private CancellationTokenSource? _cts;
    private Computer? _computer;

    public string ProfileKey => "PC";
    public bool IsGameInMenu => false;
    public IReadOnlyDictionary<string, float> Metrics => _metrics;
    public DashLights ActiveLights { get; private set; } = DashLights.None;

    public void Start()
    {
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => PollLoopAsync(_cts.Token));
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        try
        {
            _computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMemoryEnabled = true
            };
            _computer.Open();

            while (!token.IsCancellationRequested)
            {
                UpdateSensors();
                await Task.Delay(500, token);
            }
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    private void UpdateSensors()
    {
        if (_computer == null) return;

        float cpuLoad = 0, cpuTemp = 40;
        float gpuLoad = 0, gpuTemp = 40;
        float ramLoad = 0;

        foreach (var hw in _computer.Hardware)
        {
            hw.Update();

            if (hw.HardwareType == HardwareType.Cpu)
            {
                foreach (var s in hw.Sensors)
                {
                    if (!s.Value.HasValue) continue;
                    if (s.SensorType == SensorType.Load && s.Name == "CPU Total")
                        cpuLoad = s.Value.Value;
                    else if (s.SensorType == SensorType.Temperature && (s.Name.Contains("Package") || s.Name.Contains("Tctl") || cpuTemp == 40))
                        cpuTemp = s.Value.Value;
                }
            }
            else if (hw.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
            {
                foreach (var s in hw.Sensors)
                {
                    if (!s.Value.HasValue) continue;
                    if (s.SensorType == SensorType.Load && s.Name == "GPU Core")
                        gpuLoad = s.Value.Value;
                    else if (s.SensorType == SensorType.Temperature && s.Name == "GPU Core")
                        gpuTemp = s.Value.Value;
                }
            }
            else if (hw.HardwareType == HardwareType.Memory)
            {
                foreach (var s in hw.Sensors)
                {
                    if (s.Value.HasValue && s.SensorType == SensorType.Load && s.Name == "Memory")
                        ramLoad = s.Value.Value;
                }
            }
        }

        _metrics["cpu.load"] = cpuLoad;
        _metrics["cpu.temp"] = cpuTemp;
        _metrics["gpu.load"] = gpuLoad;
        _metrics["gpu.temp"] = gpuTemp;
        _metrics["ram.load"] = ramLoad;

        // Предупреждающие лампы для режима мониторинга ПК
        var lights = DashLights.None;
        if (cpuTemp >= 85f || gpuTemp >= 85f) lights |= DashLights.Overheat | DashLights.CheckEngine;
        if (ramLoad >= 85f) lights |= DashLights.LowFuel;

        ActiveLights = lights;
    }

    public void Dispose()
    {
        _cts?.Cancel();
        try { _computer?.Close(); } catch { }
    }
}

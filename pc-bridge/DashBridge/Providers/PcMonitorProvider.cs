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
                IsMemoryEnabled = true,
                IsMotherboardEnabled = true // На случай, если датчик CPU висит на материнке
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

        float cpuLoad = 0;
        float? cpuPackageTemp = null;
        float maxCoreTemp = 0;
        float motherboardCpuTemp = 0;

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
                    {
                        cpuLoad = s.Value.Value;
                    }
                    else if (s.SensorType == SensorType.Temperature && s.Value.Value > 0)
                    {
                        // Приоритет: общий датчик пакета / кристалла
                        if (s.Name.Contains("Package") || s.Name.Contains("Tctl") || s.Name.Contains("Core Max") || s.Name.Contains("Average"))
                            cpuPackageTemp = s.Value.Value;

                        // Запасной вариант: запоминаем самое горячее ядро
                        if (s.Value.Value > maxCoreTemp)
                            maxCoreTemp = s.Value.Value;
                    }
                }
            }
            else if (hw.HardwareType == HardwareType.Motherboard)
            {
                // На случай старых процессоров, где температуру отдаёт SuperIO материнской платы
                foreach (var sub in hw.SubHardware)
                {
                    sub.Update();
                    foreach (var s in sub.Sensors)
                    {
                        if (s.Value.HasValue && s.SensorType == SensorType.Temperature && s.Name.Contains("CPU") && s.Value.Value > 0)
                            motherboardCpuTemp = s.Value.Value;
                    }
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

        // Выбираем лучший доступный датчик температуры CPU
        float finalCpuTemp = cpuPackageTemp ?? (maxCoreTemp > 0 ? maxCoreTemp : (motherboardCpuTemp > 0 ? motherboardCpuTemp : 40f));

        _metrics["cpu.load"] = cpuLoad;
        _metrics["cpu.temp"] = finalCpuTemp;
        _metrics["gpu.load"] = gpuLoad;
        _metrics["gpu.temp"] = gpuTemp;
        _metrics["ram.load"] = ramLoad;

        var lights = DashLights.None;
        if (finalCpuTemp >= 85f || gpuTemp >= 85f) lights |= DashLights.Overheat | DashLights.CheckEngine;
        if (ramLoad >= 85f) lights |= DashLights.LowFuel;

        ActiveLights = lights;
    }

    public void Dispose()
    {
        _cts?.Cancel();
        try { _computer?.Close(); } catch { }
    }
}

using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using DashBridge.Core;

namespace DashBridge.Providers;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct OutGaugeRawPacket
{
    public uint Time;
    public uint Car;
    public ushort Flags;
    public byte Gear;
    public byte PLID;
    public float Speed;       // м/с
    public float RPM;         // об/мин
    public float Turbo;
    public float EngTemp;     // °C
    public float Fuel;        // 0.0 .. 1.0
    public float OilPressure;
    public float OilTemp;
    public uint DashLights;
    public uint ShowLights;   // Битовая маска ламп
    public float Throttle;
    public float Brake;
    public float Clutch;
    public ulong Display1_A;
    public ulong Display1_B;
    public ulong Display2_A;
    public ulong Display2_B;
}

public class BeamNgProvider : ITelemetryProvider
{
    private readonly ConcurrentDictionary<string, float> _metrics = new();
    private CancellationTokenSource? _cts;
    private UdpClient? _udp;

    public string ProfileKey => "BEAMNG";
    public bool IsGameInMenu => false;
    public IReadOnlyDictionary<string, float> Metrics => _metrics;
    public DashLights ActiveLights { get; private set; } = DashLights.None;

    public void Start()
    {
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => ListenLoopAsync(_cts.Token));
    }

    private async Task ListenLoopAsync(CancellationToken token)
    {
        try
        {
            _udp = new UdpClient(4444);
            while (!token.IsCancellationRequested)
            {
                var result = await _udp.ReceiveAsync(token);
                if (result.Buffer.Length < 92) continue;

                var raw = MemoryMarshal.Read<OutGaugeRawPacket>(result.Buffer);

                _metrics["rpm"] = raw.RPM;
                _metrics["speed"] = raw.Speed * 3.6f;
                _metrics["eng.temp"] = raw.EngTemp;
                _metrics["fuel"] = raw.Fuel * 100f;

                ActiveLights = MapOutGaugeLights(raw.ShowLights);
            }
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    private static DashLights MapOutGaugeLights(uint sl)
    {
        var lights = DashLights.None;

        // Штатные биты OutGauge (LFS / BeamNG)
        if ((sl & (1u << 1)) != 0) lights |= DashLights.HighBeam;
        if ((sl & (1u << 2)) != 0) lights |= DashLights.Handbrake;
        if ((sl & (1u << 5)) != 0) lights |= DashLights.TurnLeft;
        if ((sl & (1u << 6)) != 0) lights |= DashLights.TurnRight;
        if ((sl & (1u << 8)) != 0) lights |= DashLights.OilPressure;
        if ((sl & (1u << 9)) != 0) lights |= DashLights.Battery;
        if ((sl & (1u << 10)) != 0) lights |= DashLights.Abs;

        // Наши расширенные биты из модифицированного outgauge.lua
        if ((sl & (1u << 3)) != 0) lights |= DashLights.LowBeam;
        if ((sl & (1u << 4)) != 0) lights |= DashLights.FogFront;
        if ((sl & (1u << 11)) != 0) lights |= DashLights.LowFuel;
        if ((sl & (1u << 12)) != 0) lights |= DashLights.Overheat;

        // Check Engine в outgauge.lua висит на 10-м бите (в штатном OutGauge на 10-м бите ABS)
        // Если в вашем outgauge.lua CheckEngine назначен на 10-й бит, он зажжёт CheckEngine:
        if ((sl & (1u << 10)) != 0) lights |= DashLights.CheckEngine;

        return lights;
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _udp?.Dispose();
    }
}

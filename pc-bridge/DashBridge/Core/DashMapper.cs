namespace DashBridge.Core;

public static class DashMapper
{
    public static float MapRange(float value, float inMin, float inMax, float outMin, float outMax)
    {
        if (Math.Abs(inMax - inMin) < 0.0001f) return outMin;
        float clamped = Math.Clamp(value, inMin, inMax);
        float normalized = (clamped - inMin) / (inMax - inMin);
        return outMin + normalized * (outMax - outMin);
    }

    public static DashPacket BuildPacket(
        IReadOnlyDictionary<string, float> metrics,
        DashLights lights,
        ModeProfileConfig profile,
        DashFlags activeFlags)
    {
        var packet = DashPacket.CreateDefault();
        packet.Lights = (ushort)lights;
        packet.Flags = (byte)activeFlags;

        if (metrics.TryGetValue(profile.Tachometer.Metric, out float tachoVal))
            packet.Rpm = (ushort)Math.Round(MapRange(tachoVal, profile.Tachometer.InMin, profile.Tachometer.InMax, 0, 8000));

        if (metrics.TryGetValue(profile.Speedometer.Metric, out float speedVal))
            packet.Speed = (ushort)Math.Round(MapRange(speedVal, profile.Speedometer.InMin, profile.Speedometer.InMax, 0, 200));

        if (metrics.TryGetValue(profile.Temp.Metric, out float tempVal))
            packet.Temp = (byte)Math.Round(MapRange(tempVal, profile.Temp.InMin, profile.Temp.InMax, 40, 130));

        if (metrics.TryGetValue(profile.Fuel.Metric, out float fuelVal))
            packet.Fuel = (byte)Math.Round(MapRange(fuelVal, profile.Fuel.InMin, profile.Fuel.InMax, 0, 100));

        return packet;
    }
}

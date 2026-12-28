using System.Runtime.InteropServices;

namespace DashBridge.Core;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct DashPacket
{
    public byte Header1;    // 0xAA
    public byte Header2;    // 0x55
    public ushort Rpm;      // 0..8000
    public ushort Speed;    // 0..200
    public byte Temp;       // 40..130
    public byte Fuel;       // 0..100
    public ushort Lights;   // DashLights
    public byte Flags;      // DashFlags

    public static DashPacket CreateDefault() => new()
    {
        Header1 = 0xAA,
        Header2 = 0x55,
        Rpm = 0,
        Speed = 0,
        Temp = 40,
        Fuel = 0,
        Lights = 0,
        Flags = (byte)(DashFlags.IgnitionOn | DashFlags.BacklightOn)
    };

    public byte[] ToBytes()
    {
        byte[] buffer = new byte[Marshal.SizeOf<DashPacket>()];
        MemoryMarshal.Write(buffer, in this);
        return buffer;
    }
}

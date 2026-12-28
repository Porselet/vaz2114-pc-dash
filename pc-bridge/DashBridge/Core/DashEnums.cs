namespace DashBridge.Core;

[Flags]
public enum DashLights : ushort
{
    None = 0,
    TurnLeft = 1 << 0,   // Левый поворотник
    TurnRight = 1 << 1,   // Правый поворотник
    HighBeam = 1 << 2,   // Дальний свет
    LowBeam = 1 << 3,   // Габариты / ближний
    FogFront = 1 << 4,   // Передние ПТФ
    FogRear = 1 << 5,   // Задняя ПТФ
    Handbrake = 1 << 6,   // Ручник (!)
    BrakeFluid = 1 << 7,   // Уровень тормозной жидкости
    OilPressure = 1 << 8,   // Давление масла
    Battery = 1 << 9,   // Аккумулятор / зарядка
    CheckEngine = 1 << 10,  // Check Engine
    LowFuel = 1 << 11,  // Резерв топлива
    Overheat = 1 << 12,  // Перегрев ОЖ
    Seatbelt = 1 << 13,  // Непристёгнутый ремень
    DoorOpen = 1 << 14,  // Открыта дверь
    Abs = 1 << 15   // ABS / ESP
}

[Flags]
public enum DashFlags : byte
{
    None = 0,
    BacklightOn = 1 << 0,  // Подсветка шкал и экрана
    IgnitionOn = 1 << 1,  // Зажигание (+12В на клемму 15)
    ModeBeamNG = 1 << 2,  // Режим BeamNG.drive
    ModeCS2 = 1 << 3,  // Режим CS2
    ModePC = 1 << 4,  // Режим Мониторинг ПК
    DemoTest = 1 << 5   // Тест стрелок при запуске
}

public enum DashMode
{
    Auto,
    BeamNG,
    CS2,
    PC
}

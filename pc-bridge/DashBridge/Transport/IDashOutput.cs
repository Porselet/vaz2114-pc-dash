using DashBridge.Core;

namespace DashBridge.Transport;

public interface IDashOutput : IDisposable
{
    string Name { get; }
    string PortName { get; }
    bool IsConnected { get; }

    void Start();
    void Send(DashPacket packet);

    /// <summary>
    /// Событие прихода команды от кнопки приборки (0x01 - короткое, 0x02 - длинное)
    /// </summary>
    event Action<byte>? OnButtonCommand;
}

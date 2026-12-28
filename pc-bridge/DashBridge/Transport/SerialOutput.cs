using System.IO.Ports;
using DashBridge.Core;

namespace DashBridge.Transport;

public class SerialOutput : IDashOutput
{
    private readonly OutputDeviceConfig _config;
    private SerialPort? _port;
    private CancellationTokenSource? _cts;
    private readonly object _lock = new();
    private DateTime _connectedAt = DateTime.MinValue;

    public string Name => _config.Name;
    public string PortName => _config.Port;
    public bool IsConnected => _port is { IsOpen: true };

    public event Action<byte>? OnButtonCommand;

    public SerialOutput(OutputDeviceConfig config)
    {
        _config = config;
    }

    public void Start()
    {
        if (!_config.Enabled) return;

        _cts = new CancellationTokenSource();
        _ = Task.Run(() => ConnectionLoopAsync(_cts.Token));
    }

    private async Task ConnectionLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (!IsConnected)
            {
                TryConnect();
            }
            else
            {
                ReadIncomingBytes();
            }

            await Task.Delay(IsConnected ? 50 : 2000, token);
        }
    }

    private void TryConnect()
    {
        try
        {
            // Проверяем, существует ли порт в системе, чтобы не ловить лишние исключения
            if (!SerialPort.GetPortNames().Contains(_config.Port, StringComparer.OrdinalIgnoreCase))
                return;

            lock (_lock)
            {
                _port?.Dispose();
                _port = new SerialPort(_config.Port, _config.BaudRate, Parity.None, 8, StopBits.One)
                {
                    WriteTimeout = 200,
                    ReadTimeout = 50,
                    DtrEnable = true // Нужно для корректной работы USB CDC на STM32 и сброса ESP
                };
                _port.Open();
                _connectedAt = DateTime.UtcNow;
            }
        }
        catch
        {
            ClosePort();
        }
    }

    private void ReadIncomingBytes()
    {
        try
        {
            lock (_lock)
            {
                if (_port is not { IsOpen: true }) return;

                while (_port.BytesToRead > 0)
                {
                    int b = _port.ReadByte();
                    if (b == 0x01 || b == 0x02)
                    {
                        OnButtonCommand?.Invoke((byte)b);
                    }
                }
            }
        }
        catch
        {
            ClosePort();
        }
    }

    public void Send(DashPacket packet)
    {
        if (!_config.Enabled || !IsConnected) return;

        // Пауза 1.5 сек после открытия порта, чтобы Wemos/ESP успел загрузиться после DTR-сброса
        if ((DateTime.UtcNow - _connectedAt).TotalMilliseconds < 1500)
            return;

        try
        {
            byte[] data = packet.ToBytes();
            lock (_lock)
            {
                if (_port is { IsOpen: true })
                {
                    _port.Write(data, 0, data.Length);
                }
            }
        }
        catch
        {
            ClosePort();
        }
    }

    private void ClosePort()
    {
        lock (_lock)
        {
            try { _port?.Close(); } catch { }
            try { _port?.Dispose(); } catch { }
            _port = null;
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        ClosePort();
    }
}

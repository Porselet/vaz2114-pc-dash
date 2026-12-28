using System.Diagnostics;
using DashBridge.Core;
using DashBridge.Providers;
using DashBridge.Transport;

namespace DashBridge;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new DashTrayContext());
    }
}

public class DashTrayContext : ApplicationContext
{
    private readonly AppConfig _config;
    private readonly NotifyIcon _trayIcon;
    private readonly List<IDashOutput> _outputs = new();

    private readonly BeamNgProvider _beamNg = new();
    private readonly Cs2Provider _cs2 = new();
    private readonly PcMonitorProvider _pcMon = new();

    private DashMode _selectedMode = DashMode.Auto;
    private string _detectedModeKey = "PC";
    private bool _backlightOn;
    private bool _demoTestActive;
    private readonly CancellationTokenSource _cts = new();

    public DashTrayContext()
    {
        _config = AppConfig.LoadOrCreate();
        _backlightOn = _config.BacklightEnabled;

        // 1. Инициализируем выходы (Wemos, STM32 и т.д.)
        foreach (var outCfg in _config.Outputs)
        {
            var serialOut = new SerialOutput(outCfg);
            serialOut.OnButtonCommand += HandleHardwareButton;
            serialOut.Start();
            _outputs.Add(serialOut);
        }

        // 2. Запускаем провайдеры данных
        _beamNg.Start();
        _cs2.Start();
        _pcMon.Start();

        // 3. Создаём иконку в трее и меню
        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "VAZ-2114 DashBridge",
            Visible = true,
            ContextMenuStrip = BuildContextMenu()
        };

        // 4. Запускаем фоновый детектор процессов и главный цикл отправки
        _ = Task.Run(() => ProcessDetectorLoopAsync(_cts.Token));
        _ = Task.Run(() => SendLoopAsync(_cts.Token));
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip();

        // Статус портов (обновляется при каждом открытии меню)
        var statusItem = new ToolStripMenuItem("Порты: проверка...") { Enabled = false };
        menu.Opening += (_, _) =>
        {
            var statuses = _outputs.Select(o => $"{o.PortName}: {(o.IsConnected ? "OK" : "ждём")}");
            statusItem.Text = "Выходы: " + (statuses.Any() ? string.Join(" | ", statuses) : "нет");
        };
        menu.Items.Add(statusItem);
        menu.Items.Add(new ToolStripSeparator());

        // Выбор режима
        menu.Items.Add(CreateModeItem("Режим: Авто", DashMode.Auto));
        menu.Items.Add(CreateModeItem("Режим: BeamNG.drive", DashMode.BeamNG));
        menu.Items.Add(CreateModeItem("Режим: Counter-Strike 2", DashMode.CS2));
        menu.Items.Add(CreateModeItem("Режим: Мониторинг ПК", DashMode.PC));
        menu.Items.Add(new ToolStripSeparator());

        // Подсветка и тест стрелок
        var blItem = new ToolStripMenuItem("Подсветка приборки") { Checked = _backlightOn, CheckOnClick = true };
        blItem.CheckedChanged += (_, _) => _backlightOn = blItem.Checked;
        menu.Items.Add(blItem);

        var testItem = new ToolStripMenuItem("Тест стрелок (3 сек)");
        testItem.Click += async (_, _) =>
        {
            _demoTestActive = true;
            await Task.Delay(3000);
            _demoTestActive = false;
        };
        menu.Items.Add(testItem);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выход", null, (_, _) => ExitApplication());

        return menu;
    }

    private ToolStripMenuItem CreateModeItem(string title, DashMode mode)
    {
        var item = new ToolStripMenuItem(title) { Checked = _selectedMode == mode };
        item.Click += (sender, _) =>
        {
            _selectedMode = mode;
            if (sender is ToolStripMenuItem clicked && clicked.Owner != null)
            {
                foreach (ToolStripItem sibling in clicked.Owner.Items)
                {
                    if (sibling is ToolStripMenuItem m && m.Text!.StartsWith("Режим:"))
                        m.Checked = (m == clicked);
                }
            }
        };
        return item;
    }

    private void HandleHardwareButton(byte cmd)
    {
        if (cmd == 0x01) // Короткое нажатие — листаем режимы по кругу
        {
            _selectedMode = _selectedMode switch
            {
                DashMode.Auto => DashMode.BeamNG,
                DashMode.BeamNG => DashMode.CS2,
                DashMode.CS2 => DashMode.PC,
                _ => DashMode.Auto
            };
        }
        else if (cmd == 0x02) // Длинное нажатие — сброс в Авто
        {
            _selectedMode = DashMode.Auto;
        }
    }

    private async Task ProcessDetectorLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (Process.GetProcessesByName("BeamNG.drive.x64").Length > 0)
                _detectedModeKey = "BEAMNG";
            else if (Process.GetProcessesByName("cs2").Length > 0 && !_cs2.IsGameInMenu)
                _detectedModeKey = "CS2";
            else
                _detectedModeKey = "PC";

            await Task.Delay(1500, token);
        }
    }

    private async Task SendLoopAsync(CancellationToken token)
    {
        int delayMs = Math.Max(10, 1000 / _config.UpdateRateHz);

        while (!token.IsCancellationRequested)
        {
            string activeKey = _selectedMode switch
            {
                DashMode.BeamNG => "BEAMNG",
                DashMode.CS2 => "CS2",
                DashMode.PC => "PC",
                _ => _detectedModeKey
            };

            ITelemetryProvider provider = activeKey switch
            {
                "BEAMNG" => _beamNg,
                "CS2" => _cs2,
                _ => _pcMon
            };

            // Собираем служебные флаги
            var flags = DashFlags.IgnitionOn;
            if (_backlightOn) flags |= DashFlags.BacklightOn;
            if (_demoTestActive) flags |= DashFlags.DemoTest;

            flags |= activeKey switch
            {
                "BEAMNG" => DashFlags.ModeBeamNG,
                "CS2" => DashFlags.ModeCS2,
                _ => DashFlags.ModePC
            };

            // Строим 11-байтовый пакет по активному профилю из config.json
            var profile = _config.Profiles.TryGetValue(activeKey, out var p) ? p : _config.Profiles["PC"];
            var packet = DashMapper.BuildPacket(provider.Metrics, provider.ActiveLights, profile, flags);

            if (_demoTestActive)
            {
                packet.Rpm = 8000;
                packet.Speed = 200;
                packet.Temp = 130;
                packet.Fuel = 100;
                packet.Lights = 0xFFFF;
            }

            // Рассылаем во все активные COM-порты
            foreach (var output in _outputs)
                output.Send(packet);

            await Task.Delay(delayMs, token);
        }
    }

    private void ExitApplication()
    {
        _cts.Cancel();
        _trayIcon.Visible = false;
        _beamNg.Dispose();
        _cs2.Dispose();
        _pcMon.Dispose();
        foreach (var o in _outputs) o.Dispose();
        Application.Exit();
    }
}

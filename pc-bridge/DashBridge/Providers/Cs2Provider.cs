using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using DashBridge.Core;

namespace DashBridge.Providers;

public class Cs2Provider : ITelemetryProvider
{
    private readonly ConcurrentDictionary<string, float> _metrics = new();
    private CancellationTokenSource? _cts;
    private HttpListener? _listener;
    private DateTime? _bombPlantedAt;

    public string ProfileKey => "CS2";
    public bool IsGameInMenu { get; private set; } = true;
    public IReadOnlyDictionary<string, float> Metrics => _metrics;
    public DashLights ActiveLights { get; private set; } = DashLights.None;

    public void Start()
    {
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => HttpLoopAsync(_cts.Token));
    }

    private async Task HttpLoopAsync(CancellationToken token)
    {
        try
        {
            _listener = new HttpListener();
            _listener.Prefixes.Add("http://127.0.0.1");
            _listener.Start();

            while (!token.IsCancellationRequested)
            {
                var ctx = await _listener.GetContextAsync();
                if (ctx.Request.HttpMethod != "POST")
                {
                    ctx.Response.StatusCode = 405;
                    ctx.Response.Close();
                    continue;
                }

                try
                {
                    using var doc = await JsonDocument.ParseAsync(ctx.Request.InputStream, cancellationToken: token);
                    ParsePayload(doc.RootElement);
                }
                catch { }
                finally
                {
                    ctx.Response.StatusCode = 200;
                    ctx.Response.Close();
                }
            }
        }
        catch { }
    }

    private void ParsePayload(JsonElement root)
    {
        var lights = DashLights.None;

        // 1. Проверка: в игре или в главном меню
        if (root.TryGetProperty("player", out var player))
        {
            if (player.TryGetProperty("activity", out var act))
                IsGameInMenu = act.GetString() != "playing";

            // 2. Здоровье, броня, ослепление, огонь
            if (player.TryGetProperty("state", out var st))
            {
                int hp = st.TryGetProperty("health", out var h) ? h.GetInt32() : 0;
                int armor = st.TryGetProperty("armor", out var a) ? a.GetInt32() : 0;
                int flashed = st.TryGetProperty("flashed", out var fl) ? fl.GetInt32() : 0;
                int burning = st.TryGetProperty("burning", out var br) ? br.GetInt32() : 0;
                int money = st.TryGetProperty("money", out var mn) ? mn.GetInt32() : 0;

                _metrics["health"] = hp;
                _metrics["armor"] = armor;
                _metrics["money"] = money;

                if (flashed > 50) lights |= DashLights.HighBeam;
                if (burning > 0) lights |= DashLights.Overheat;
                if (hp > 0 && hp <= 20) lights |= DashLights.OilPressure;
            }

            // 3. Патроны в активном оружии
            float ammoPercent = 0;
            bool lowAmmo = false;
            if (player.TryGetProperty("weapons", out var weapons))
            {
                foreach (var w in weapons.EnumerateObject())
                {
                    if (w.Value.TryGetProperty("state", out var wState) && wState.GetString() == "active" &&
                        w.Value.TryGetProperty("ammo_clip", out var clipProp))
                    {
                        int clip = clipProp.GetInt32();
                        int maxClip = w.Value.TryGetProperty("ammo_clip_max", out var maxProp)
                            ? Math.Max(maxProp.GetInt32(), 1)
                            : 30;

                        ammoPercent = (clip / (float)maxClip) * 100f;
                        if (clip <= Math.Max(3, maxClip / 5)) lowAmmo = true;
                        break;
                    }
                }
            }
            _metrics["ammo.percent"] = ammoPercent;
            if (lowAmmo) lights |= DashLights.LowFuel;
        }

        // 4. Состояние бомбы C4 (40-секундный обратный отсчёт)
        bool bombPlanted = false;
        if (root.TryGetProperty("round", out var round) && round.TryGetProperty("bomb", out var bombProp))
        {
            bombPlanted = bombProp.GetString() == "planted";
        }

        if (bombPlanted)
        {
            _bombPlantedAt ??= DateTime.UtcNow;
            double elapsed = (DateTime.UtcNow - _bombPlantedAt.Value).TotalSeconds;
            float timeLeft = (float)Math.Max(0, 40.0 - elapsed);
            _metrics["bomb.timer"] = timeLeft;

            // Мигаем Check Engine в такт писку бомбы (ускоряется к взрыву)
            int blinkPeriodMs = timeLeft > 10 ? 800 : 250;
            if ((Environment.TickCount64 / (blinkPeriodMs / 2)) % 2 == 0)
                lights |= DashLights.CheckEngine;
        }
        else
        {
            _bombPlantedAt = null;
            _metrics["bomb.timer"] = 40f;
        }

        ActiveLights = lights;
    }

    public void Dispose()
    {
        _cts?.Cancel();
        try { _listener?.Stop(); _listener?.Close(); } catch { }
    }
}

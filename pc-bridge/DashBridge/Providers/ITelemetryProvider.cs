using DashBridge.Core;

namespace DashBridge.Providers;

public interface ITelemetryProvider : IDisposable
{
    string ProfileKey { get; }
    bool IsGameInMenu { get; }
    IReadOnlyDictionary<string, float> Metrics { get; }
    DashLights ActiveLights { get; }

    void Start();
}

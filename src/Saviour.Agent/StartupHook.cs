using System;
using System.IO;
using System.Text.Json;
using Saviour.Core.Monitoring;

namespace Saviour.Agent;

/// <summary>
/// Entry point used by the .NET runtime startup hook mechanism.
/// When the target application is launched with DOTNET_STARTUP_HOOKS
/// pointing to this assembly, the runtime will call Initialize() before
/// the application's entry point runs. We start the CrashMonitor here and
/// write crash reports to a well-known temp folder so the Saviour UI can
/// discover and analyze them.
/// </summary>
public static class StartupHook
{
    private static CrashMonitor? _monitor;
    private static readonly string _outDir = Path.Combine(Path.GetTempPath(), "Saviour", "crashes");

    public static void Initialize()
    {
        try
        {
            // Ensure output directory exists
            Directory.CreateDirectory(_outDir);

            _monitor = new CrashMonitor();
            _monitor.CrashDetected += OnCrashDetected;
            _monitor.StartMonitoring();

            // Optionally write a small ready marker so Saviour UI knows agent loaded
            File.WriteAllText(Path.Combine(_outDir, $"agent_ready_{Environment.ProcessId}.txt"), DateTime.UtcNow.ToString("o"));
        }
        catch
        {
            // Swallow exceptions – avoid breaking host application startup
        }
    }

    private static void OnCrashDetected(object? sender, Saviour.Core.Monitoring.Events.CrashDetectedEventArgs e)
    {
        try
        {
            var fileName = $"crash_{e.CrashInfo.ProcessId}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.json";
            var filePath = Path.Combine(_outDir, fileName);

            var options = new JsonSerializerOptions { WriteIndented = true };
            var json = JsonSerializer.Serialize(e.CrashInfo, options);
            File.WriteAllText(filePath, json);
        }
        catch
        {
            // Best-effort only
        }
    }
}

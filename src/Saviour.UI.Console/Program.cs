/// <summary>
/// Main console application for the Saviour crash analyzer.
/// This application demonstrates how to use the monitoring and analysis engines
/// to detect and report crashes in a real application.
/// </summary>
namespace Saviour.UI.Console;

using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Collections.Generic;
using Saviour.Core.Monitoring;
using Saviour.Core.Monitoring.Events;
using Saviour.Core.Assembly;
using Saviour.UI.Console.Formatting;

// New: app discovery + agent-based monitoring
using System.Threading.Tasks;


class Program
{
    private static CrashMonitor? _monitor;
    private static int _crashCount = 0;
    private static readonly object _crashLock = new();

    /// <summary>
    /// Entry point for the Saviour crash analyzer
    /// </summary>
    static void Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        PrintWelcomeMessage();
        // Initialize and start the crash monitor for Saviour process itself
        _monitor = new CrashMonitor();
        _monitor.CrashDetected += OnCrashDetected;
        _monitor.StartMonitoring();

        Console.WriteLine("\n[Saviour] Ready. You can discover installed .NET apps and monitor them.\n");

        // Discover installed apps
        var discovered = AppDiscoveryService.DiscoverDefaultPaths();

        // Show interactive menu
        while (true)
        {
            Console.WriteLine("Detected .NET applications:");
            for (int i = 0; i < discovered.Count; i++)
            {
                Console.WriteLine($"[{i}] {discovered[i]}");
            }
            Console.WriteLine("\nOptions:");
            Console.WriteLine("  [L] - Refresh list");
            Console.WriteLine("  [S] - Select apps to monitor (comma-separated indices)");
            Console.WriteLine("  [A] - Add custom folder to scan");
            Console.WriteLine("  [Q] - Quit");
            Console.Write("Choice: ");
            var choice = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(choice)) continue;

            switch (choice.Trim().ToUpperInvariant())
            {
                case "L":
                    discovered = AppDiscoveryService.DiscoverDefaultPaths();
                    break;
                case "A":
                    Console.Write("Enter folder path to scan: ");
                    var folder = Console.ReadLine();
                    if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
                    {
                        var found = AppDiscoveryService.DiscoverFolder(folder);
                        discovered.AddRange(found.Except(discovered));
                        Console.WriteLine($"Found {found.Count} apps in {folder}");
                    }
                    else
                    {
                        Console.WriteLine("Invalid folder path");
                    }
                    break;
                case "S":
                    Console.Write("Enter indices (e.g. 0,2) or range (e.g. 0-2): ");
                    var idxs = Console.ReadLine();
                    var selected = ParseSelection(idxs, discovered.Count);
                    if (selected.Count == 0)
                    {
                        Console.WriteLine("No valid selection made.");
                        break;
                    }

                    Console.WriteLine("Preparing agent and launching selected applications...");
                    var agentPath = PrepareAgent().GetAwaiter().GetResult();
                    if (agentPath == null)
                    {
                        Console.WriteLine("Failed to build agent. Aborting launch.");
                        break;
                    }

                    // If running on .NET 7 SDK, warn about using .NET 6 for monitoring
                    var sdkVersion = GetDotnetSdkVersion();
                    if (sdkVersion?.StartsWith("7.") ?? false)
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("Warning: Current system .NET SDK appears to be 7.x. For compatibility you may choose to target .NET 6 for monitoring.");
                        Console.ResetColor();
                        Console.Write("Create project global.json to prefer .NET 6 SDK? (Y/N): ");
                        var useNet6 = Console.ReadLine();
                        if (useNet6?.Equals("Y", StringComparison.OrdinalIgnoreCase) ?? false)
                        {
                            ConfigureGlobalJson("6.0.100");
                            Console.WriteLine("Created global.json preferring .NET 6.0 SDK. You may rebuild agent if needed.");
                        }
                    }

                    // Launch each selected app with DOTNET_STARTUP_HOOKS set to the agent
                    foreach (var i in selected)
                    {
                        var path = discovered[i];
                        LaunchTargetWithAgent(path, agentPath);
                    }

                    // Start watching temp crash folder for reports
                    StartCrashReportWatcher();
                    break;
                case "Q":
                    Environment.Exit(0);
                    break;
                default:
                    Console.WriteLine("Unknown option");
                    break;
            }
        }
    }

    private static List<int> ParseSelection(string? input, int max)
    {
        var res = new List<int>();
        if (string.IsNullOrWhiteSpace(input)) return res;
        var parts = input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var p in parts)
        {
            if (p.Contains('-'))
            {
                var r = p.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (r.Length == 2 && int.TryParse(r[0], out int a) && int.TryParse(r[1], out int b))
                {
                    for (int k = Math.Max(0, a); k <= Math.Min(b, max - 1); k++) res.Add(k);
                }
            }
            else if (int.TryParse(p, out int x))
            {
                if (x >= 0 && x < max) res.Add(x);
            }
        }
        return res.Distinct().ToList();
    }

    private static string? GetDotnetSdkVersion()
    {
        try
        {
            var p = new ProcessStartInfo("dotnet", "--version") { RedirectStandardOutput = true, UseShellExecute = false };
            var proc = Process.Start(p);
            var outp = proc?.StandardOutput.ReadToEnd()?.Trim();
            proc?.WaitForExit(2000);
            return outp;
        }
        catch
        {
            return null;
        }
    }

    private static void ConfigureGlobalJson(string sdkVersion)
    {
        try
        {
            var json = $"{\n  \"sdk\": {{\n    \"version\": \"{sdkVersion}\"\n  }}\n}}";
            File.WriteAllText("global.json", json);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to create global.json: {ex.Message}");
        }
    }

    private static async Task<string?> PrepareAgent()
    {
        try
        {
            // Build the Agent project and return path to its DLL
            var agentProj = Path.Combine(Environment.CurrentDirectory, "src", "Saviour.Agent", "Saviour.Agent.csproj");
            if (!File.Exists(agentProj))
            {
                Console.WriteLine("Agent project not found: " + agentProj);
                return null;
            }

            var psi = new ProcessStartInfo("dotnet", $"build \"{agentProj}\" -c Release")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };

            var p = Process.Start(psi)!;
            var output = await p.StandardOutput.ReadToEndAsync();
            var err = await p.StandardError.ReadToEndAsync();
            p.WaitForExit();

            if (p.ExitCode != 0)
            {
                Console.WriteLine("Agent build failed:\n" + output + err);
                return null;
            }

            var dllPath = Path.Combine(Environment.CurrentDirectory, "src", "Saviour.Agent", "bin", "Release", "net7.0", "Saviour.Agent.dll");
            if (!File.Exists(dllPath))
            {
                Console.WriteLine("Agent build succeeded but DLL not found: " + dllPath);
                return null;
            }

            return dllPath;
        }
        catch (Exception ex)
        {
            Console.WriteLine("Failed to prepare agent: " + ex.Message);
            return null;
        }
    }

    private static void LaunchTargetWithAgent(string targetPath, string agentDllPath)
    {
        if (!File.Exists(targetPath))
        {
            Console.WriteLine("Target not found: " + targetPath);
            return;
        }

        var psi = new ProcessStartInfo(targetPath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        // Set DOTNET_STARTUP_HOOKS environment variable so the target process loads our agent
        psi.Environment["DOTNET_STARTUP_HOOKS"] = agentDllPath;

        try
        {
            var proc = Process.Start(psi);
            if (proc != null)
            {
                Console.WriteLine($"Launched {targetPath} (PID: {proc.Id}) with agent attached.");
                // Optionally read output asynchronously
                _ = Task.Run(() => StreamOutput(proc));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Failed to launch target: " + ex.Message);
        }
    }

    private static void StreamOutput(Process proc)
    {
        try
        {
            var outReader = proc.StandardOutput;
            var errReader = proc.StandardError;
            while (!proc.HasExited)
            {
                var line = outReader.ReadLine();
                if (line != null) Console.WriteLine($"[Target:{proc.Id}] {line}");
                var el = errReader.ReadLine();
                if (el != null) Console.WriteLine($"[Target:{proc.Id} ERR] {el}");
                System.Threading.Thread.Sleep(50);
            }
        }
        catch { }
    }

    private static FileSystemWatcher? _watcher;
    private static void StartCrashReportWatcher()
    {
        var crashDir = Path.Combine(Path.GetTempPath(), "Saviour", "crashes");
        Directory.CreateDirectory(crashDir);
        if (_watcher != null) return;

        _watcher = new FileSystemWatcher(crashDir, "*.json")
        {
            EnableRaisingEvents = true,
            IncludeSubdirectories = false
        };
        _watcher.Created += (s, e) =>
        {
            try
            {
                var json = File.ReadAllText(e.FullPath);
                var crash = System.Text.Json.JsonSerializer.Deserialize<Saviour.Core.Monitoring.Models.CrashInfo>(json);
                if (crash != null)
                {
                    OnCrashDetected(_monitor, new Saviour.Core.Monitoring.Events.CrashDetectedEventArgs(crash));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Failed to read crash report: " + ex.Message);
            }
        };

        Console.WriteLine($"Watching crash reports in: {crashDir}");
    }

    /// <summary>
    /// Handles crash detection events
    /// </summary>
    private static void OnCrashDetected(object sender, CrashDetectedEventArgs e)
    {
        lock (_crashLock)
        {
            _crashCount++;

            Console.Clear();
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine(CrashFormatter.FormatCrashReport(e.CrashInfo));
            Console.ResetColor();

            // Attempt to decompile and find source
            Console.WriteLine("\n[Saviour] Attempting to load and decompile source code...\n");
            TryDecompileAndHighlight(e.CrashInfo);

            // Offer to export
            Console.WriteLine("\nExport crash report? (Y/N): ");
            var response = Console.ReadLine();
            if (response?.Equals("Y", StringComparison.OrdinalIgnoreCase) ?? false)
            {
                ExportCrashReport(e.CrashInfo, _crashCount);
            }

            Console.WriteLine("\n[Saviour] Ready to detect more crashes. Press Ctrl+C to exit.\n");
        }
    }

    /// <summary>
    /// Attempts to load and decompile the assembly where the crash occurred
    /// </summary>
    private static void TryDecompileAndHighlight(Saviour.Core.Monitoring.Models.CrashInfo crash)
    {
        if (string.IsNullOrEmpty(crash.AssemblyPath) || !File.Exists(crash.AssemblyPath))
        {
            Console.WriteLine("[Saviour] Assembly path not found or unavailable: " + crash.AssemblyPath);
            return;
        }

        try
        {
            var decompiler = new AssemblyDecompiler();
            var sourceLine = decompiler.FindSourceLine(
                crash.AssemblyPath,
                crash.ClassName,
                crash.MethodName,
                crash.ILOffset
            );

            if (sourceLine != null)
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine($"┌─ Decompiled Source Code ({sourceLine.ClassName}.{sourceLine.MethodName}) ─────┐");
                Console.ResetColor();

                Console.WriteLine(sourceLine.GetCodeSnippet(5));

                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine("└─ End of Source Code ─────────────────────────────────────────────────────┘");
                Console.ResetColor();
            }
            else
            {
                Console.WriteLine("[Saviour] Could not find source code for: " + crash.ClassName);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Saviour] Decompilation error: {ex.Message}");
        }
    }

    /// <summary>
    /// Exports the crash report to a file
    /// </summary>
    private static void ExportCrashReport(Saviour.Core.Monitoring.Models.CrashInfo crash, int crashNumber)
    {
        try
        {
            var fileName = $"crash_report_{crash.CrashTime:yyyyMMdd_HHmmss}_{crashNumber}.html";
            var filePath = Path.Combine(Directory.GetCurrentDirectory(), fileName);

            CrashFormatter.ExportCrashReportHtml(crash, filePath);
            Console.WriteLine($"\n[Saviour] Report exported to: {filePath}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Saviour] Export failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Launches a target application to monitor
    /// </summary>
    private static void LaunchTargetApplication(string appPath)
    {
        if (!File.Exists(appPath))
        {
            Console.WriteLine($"[Saviour] Error: Application not found: {appPath}");
            return;
        }

        Console.WriteLine($"[Saviour] Launching target application: {appPath}");

        try
        {
            var processInfo = new System.Diagnostics.ProcessStartInfo(appPath)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            var process = System.Diagnostics.Process.Start(processInfo);
            if (process != null)
            {
                process.WaitForExit();
                Console.WriteLine("[Saviour] Target application exited.");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Saviour] Failed to launch application: {ex.Message}");
        }
    }

    /// <summary>
    /// Prints welcome message with ASCII art
    /// </summary>
    private static void PrintWelcomeMessage()
    {
        Console.Clear();
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine(@"
  ███████╗ █████╗ ██╗   ██╗██╗ ██████╗ ██╗   ██╗██████╗ 
  ██╔════╝██╔══██╗██║   ██║██║██╔═══██╗██║   ██║██╔══██╗
  ███████╗███████║██║   ██║██║██║   ██║██║   ██║██████╔╝
  ╚════██║██╔══██║╚██╗ ██╔╝██║██║   ██║██║   ██║██╔══██╗
  ███████║██║  ██║ ╚████╔╝ ██║╚██████╔╝╚██████╔╝██║  ██║
  ╚══════╝╚═╝  ╚═╝  ╚═══╝  ╚═╝ ╚═════╝  ╚═════╝ ╚═╝  ╚═╝
");
        Console.ResetColor();
        Console.WriteLine("  .NET Runtime Crash Analyzer & Debugger");
        Console.WriteLine("  Version 1.0.0 | Built with .NET 7+");
        Console.WriteLine();
    }
}

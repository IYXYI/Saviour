/// <summary>
/// Main console application for the Saviour crash analyzer.
/// This application demonstrates how to use the monitoring and analysis engines
/// to detect and report crashes in a real application.
/// </summary>
namespace Saviour.UI.Console;

using System;
using System.IO;
using Saviour.Core.Monitoring;
using Saviour.Core.Monitoring.Events;
using Saviour.Core.Assembly;
using Saviour.UI.Console.Formatting;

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

        // Initialize and start the crash monitor
        _monitor = new CrashMonitor();
        _monitor.CrashDetected += OnCrashDetected;
        _monitor.StartMonitoring();

        Console.WriteLine("\n[Saviour] Ready to detect crashes. Press Ctrl+C to exit.\n");

        // If command line arguments provided, launch target application
        if (args.Length > 0)
        {
            LaunchTargetApplication(args[0]);
        }
        else
        {
            // Keep the console alive
            Console.WriteLine("No target application specified. Monitoring current domain...");
            Console.WriteLine("To monitor an application, run: Saviour.exe <path-to-app.exe>");
            while (true)
            {
                System.Threading.Thread.Sleep(1000);
            }
        }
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

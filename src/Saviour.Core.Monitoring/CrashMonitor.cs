/// <summary>
/// Main crash monitoring engine that detects and captures unhandled exceptions
/// in .NET applications.
/// 
/// This engine:
/// 1. Hooks into AppDomain exception events
/// 2. Extracts crash information from exceptions
/// 3. Parses stack traces to identify the exact location
/// 4. Notifies subscribers of detected crashes via events
/// </summary>
namespace Saviour.Core.Monitoring;

using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;
using Saviour.Core.Monitoring.Events;
using Saviour.Core.Monitoring.Models;

/// <summary>
/// Monitors a .NET application for unhandled exceptions and crashes
/// </summary>
public class CrashMonitor : IDisposable
{
    // Event for crash detection notification
    public event CrashDetectedEventHandler? CrashDetected;

    private bool _isMonitoring = false;
    private readonly object _lockObject = new();
    private bool _disposed = false;
    private UnhandledExceptionEventHandler? _unhandledExceptionHandler;

    /// <summary>
    /// Initializes a new instance of the CrashMonitor class
    /// </summary>
    public CrashMonitor()
    {
        _unhandledExceptionHandler = new UnhandledExceptionEventHandler(OnUnhandledException);
    }

    /// <summary>
    /// Starts monitoring the current application domain for unhandled exceptions
    /// </summary>
    public void StartMonitoring()
    {
        lock (_lockObject)
        {
            if (_isMonitoring)
                return;

            try
            {
                AppDomain.CurrentDomain.UnhandledException += _unhandledExceptionHandler;
                _isMonitoring = true;
                Console.WriteLine("[Saviour] Crash monitoring started.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Saviour] Failed to start monitoring: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Stops monitoring for unhandled exceptions
    /// </summary>
    public void StopMonitoring()
    {
        lock (_lockObject)
        {
            if (!_isMonitoring)
                return;

            try
            {
                AppDomain.CurrentDomain.UnhandledException -= _unhandledExceptionHandler;
                _isMonitoring = false;
                Console.WriteLine("[Saviour] Crash monitoring stopped.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Saviour] Failed to stop monitoring: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Gets whether the monitor is currently active
    /// </summary>
    public bool IsMonitoring => _isMonitoring;

    /// <summary>
    /// Manually captures crash information from an exception
    /// Useful for testing or manual integration without event monitoring
    /// </summary>
    /// <param name="exception">The exception to analyze</param>
    /// <param name="processId">The process ID (defaults to current process)</param>
    /// <returns>CrashInfo object containing detailed crash information</returns>
    public CrashInfo CaptureCrash(Exception exception, int? processId = null)
    {
        if (exception == null)
            throw new ArgumentNullException(nameof(exception));

        var currentProcess = Process.GetCurrentProcess();
        processId ??= currentProcess.Id;

        var crashInfo = new CrashInfo
        {
            ExceptionType = exception.GetType().Name,
            Message = exception.Message,
            StackTrace = exception.StackTrace ?? string.Empty,
            ProcessId = processId.Value,
            ProcessName = currentProcess.ProcessName,
            CrashTime = DateTime.Now
        };

        // Parse the stack trace to extract method, class, and assembly information
        ParseStackTrace(exception, crashInfo);

        // Check for inner exceptions
        if (exception.InnerException != null)
        {
            crashInfo.InnerException = CaptureCrash(exception.InnerException, processId);
        }

        return crashInfo;
    }

    /// <summary>
    /// Parses a .NET exception stack trace to extract method, class, and assembly information.
    /// 
    /// Stack trace format example:
    ///   at Namespace.ClassName.MethodName(Parameters) in C:\path\to\file.cs:line 42
    ///   at Namespace.ClassName.MethodName(Parameters)
    /// </summary>
    private void ParseStackTrace(Exception exception, CrashInfo crashInfo)
    {
        if (string.IsNullOrEmpty(exception.StackTrace))
            return;

        // Get the first (innermost) frame from the stack trace
        var stackFrames = exception.StackTrace.Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
        
        if (stackFrames.Length == 0)
            return;

        var firstFrame = stackFrames[0].Trim();

        // Pattern: "at Namespace.ClassName.MethodName(...)"
        // Match pattern: at <type>.<method>(...) [optional: in <file>:line <number>]
        var framePattern = @"at\s+(?<class>[\w.]+)\.(?<method>\w+)\s*\([^)]*\)(?:\s+in\s+(?<file>[^:]+):line\s+(?<line>\d+))?";
        var match = Regex.Match(firstFrame, framePattern);

        if (match.Success)
        {
            crashInfo.ClassName = match.Groups["class"].Value;
            crashInfo.MethodName = match.Groups["method"].Value;

            if (match.Groups["file"].Success)
            {
                crashInfo.SourceFilePath = match.Groups["file"].Value;
            }

            if (match.Groups["line"].Success && int.TryParse(match.Groups["line"].Value, out int lineNum))
            {
                crashInfo.LineNumber = lineNum;
            }

            // Try to determine assembly from the class type
            try
            {
                var classType = Type.GetType(crashInfo.ClassName);
                if (classType != null)
                {
                    var assembly = classType.Assembly;
                    crashInfo.AssemblyName = assembly.GetName().Name ?? "Unknown";
                    crashInfo.AssemblyPath = assembly.Location;
                }
            }
            catch
            {
                // If we can't resolve the type, use assembly information from the exception
                if (exception.TargetSite?.DeclaringType?.Assembly != null)
                {
                    var assembly = exception.TargetSite.DeclaringType.Assembly;
                    crashInfo.AssemblyName = assembly.GetName().Name ?? "Unknown";
                    crashInfo.AssemblyPath = assembly.Location;
                }
            }
        }

        // Fallback: Use exception's TargetSite if available
        if (exception.TargetSite != null)
        {
            crashInfo.MethodName = exception.TargetSite.Name;
            crashInfo.ClassName = exception.TargetSite.DeclaringType?.FullName ?? "Unknown";
            
            var assembly = exception.TargetSite.DeclaringType?.Assembly;
            if (assembly != null)
            {
                crashInfo.AssemblyName = assembly.GetName().Name ?? "Unknown";
                crashInfo.AssemblyPath = assembly.Location;
            }
        }
    }

    /// <summary>
    /// Internal handler called when an unhandled exception occurs
    /// </summary>
    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is not Exception exception)
            return;

        // Capture crash information
        var crashInfo = CaptureCrash(exception);

        // Notify all subscribers
        CrashDetected?.Invoke(this, new CrashDetectedEventArgs(crashInfo));
    }

    /// <summary>
    /// Disposes resources and stops monitoring
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        StopMonitoring();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    /// <summary>Destructor to ensure cleanup</summary>
    ~CrashMonitor()
    {
        Dispose();
    }
}

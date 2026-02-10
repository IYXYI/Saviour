# Saviour Implementation Guide

This guide explains how each component of Saviour works and how to implement similar functionality.

## Table of Contents

1. [Crash Detection](#crash-detection)
2. [Stack Trace Parsing](#stack-trace-parsing)
3. [Assembly Decompilation](#assembly-decompilation)
4. [Report Generation](#report-generation)
5. [Event System](#event-system)
6. [Extending the System](#extending-the-system)

---

## Crash Detection

### How the Crash Monitor Works

The `CrashMonitor` class hooks into the .NET runtime's exception reporting system:

```csharp
public class CrashMonitor
{
    private UnhandledExceptionEventHandler? _unhandledExceptionHandler;
    
    public void StartMonitoring()
    {
        _unhandledExceptionHandler = new UnhandledExceptionEventHandler(OnUnhandledException);
        AppDomain.CurrentDomain.UnhandledException += _unhandledExceptionHandler;
    }
    
    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            var crashInfo = CaptureCrash(exception);
            CrashDetected?.Invoke(this, new CrashDetectedEventArgs(crashInfo));
        }
    }
}
```

### Key Points

- **AppDomain.UnhandledException** is the only way to catch truly unhandled exceptions
- Does NOT catch exceptions handled by try-catch blocks
- Fires for all unhandled exceptions in the domain
- Event is synchronous - runs before application termination

### Limitations & Workarounds

```csharp
// UnhandledException doesn't catch:
// 1. Exceptions in async void methods
// 2. Exceptions in task continuations
// 3. Exceptions in background threads without proper synchronization

// Workaround: Also hook these events
TaskScheduler.UnobservedTaskException += (sender, args) =>
{
    var crashInfo = CaptureCrash(args.Exception);
    CrashDetected?.Invoke(this, new CrashDetectedEventArgs(crashInfo));
};

AppDomain.CurrentDomain.FirstChanceException += (sender, args) =>
{
    // FirstChanceException fires for ALL exceptions, even caught ones
    // Useful for more comprehensive monitoring
};
```

---

## Stack Trace Parsing

### The Stack Trace Format

A typical .NET stack trace looks like:

```
at Namespace.ClassName.MethodName(parameter types) [in SourceFile.cs:line 123]
at System.Collections.Generic.List`1.Add(T item)
at MyApp.Services.UserService.GetUser(int userId) in Program.cs:line 45
```

### Parsing Implementation

```csharp
private void ParseStackTrace(Exception exception, CrashInfo crashInfo)
{
    // Regex pattern explanation:
    // ^at\s+              - Match "at" followed by whitespace
    // (?<class>[\w.]+)    - Capture class name (may include namespace)
    // \.(?<method>\w+)    - Capture method name
    // \s*\([^)]*\)        - Match method parameters (not captured)
    // (?:\s+in\s+(?<file>[^:]+):line\s+(?<line>\d+))? - Optional: file and line
    
    var framePattern = @"at\s+(?<class>[\w.]+)\.(?<method>\w+)\s*\([^)]*\)" +
                      @"(?:\s+in\s+(?<file>[^:]+):line\s+(?<line>\d+))?";
    
    var match = Regex.Match(exception.StackTrace, framePattern);
    
    if (match.Success)
    {
        crashInfo.ClassName = match.Groups["class"].Value;
        crashInfo.MethodName = match.Groups["method"].Value;
        
        if (match.Groups["file"].Success)
            crashInfo.SourceFilePath = match.Groups["file"].Value;
            
        if (int.TryParse(match.Groups["line"].Value, out var lineNum))
            crashInfo.LineNumber = lineNum;
    }
}
```

### Fallback Strategy

If stack trace parsing fails, use reflection:

```csharp
// Fallback: Use TargetSite property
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
```

---

## Assembly Decompilation

### Why Decompilation?

When PDB files are unavailable, we can decompile the IL (Intermediate Language) to readable C#:

**Without decompilation:**
```
Method: UserService.FetchData
Line: 0 (IL offset unknown)
```

**With decompilation:**
```csharp
public void FetchData()
{
    string? userData = null;
    var length = userData.Length;  // <- Crash here!
}
```

### Using ICSharpCode.Decompiler

```csharp
public class AssemblyDecompiler
{
    public DecompiledAssembly LoadAssembly(string assemblyPath)
    {
        // Create decompiler instance
        var resolveSettings = new DecompilerSettings();
        var decompiler = new CSharpDecompiler(assemblyPath, resolveSettings);
        
        // Get all types
        var allTypes = decompiler.TypeSystem.GetAllTypeDefinitions();
        
        // Decompile each type
        foreach (var type in allTypes)
        {
            try
            {
                // CSharpDecompiler.DecompileType returns C# source code
                var sourceCode = decompiler.DecompileType(type.FullTypeName);
                methodSources[type.FullTypeName] = sourceCode;
            }
            catch
            {
                // Skip types that can't be decompiled
            }
        }
    }
}
```

### Finding the Crash Location

```csharp
public CrashSourceLine? FindSourceLine(string assemblyPath, string className, 
                                       string methodName, int ilOffset = 0)
{
    var classSource = GetClassSource(assemblyPath, className);
    if (string.IsNullOrEmpty(classSource))
        return null;
    
    // Simple pattern matching for the method
    var lines = classSource.Split(Environment.NewLine);
    
    for (int i = 0; i < lines.Length; i++)
    {
        if (Regex.IsMatch(lines[i], $@"\b{methodName}\s*\("))
        {
            return new CrashSourceLine
            {
                LineNumber = i + 1,
                SourceCode = classSource,
                MethodName = methodName,
                ClassName = className
            };
        }
    }
    
    return null;
}
```

### Code Snippets with Context

```csharp
public string GetCodeSnippet(int contextLines = 3)
{
    var lines = SourceCode.Split(Environment.NewLine);
    var startLine = Math.Max(0, LineNumber - contextLines - 1);
    var endLine = Math.Min(lines.Length, LineNumber + contextLines);
    
    var snippet = new StringBuilder();
    for (int i = startLine; i < endLine; i++)
    {
        // Mark the crash line with >>>
        var prefix = (i + 1 == LineNumber) ? ">>> " : "    ";
        snippet.AppendLine($"{prefix}{i + 1:D4}: {lines[i]}");
    }
    
    return snippet.ToString();
}
```

---

## Report Generation

### Console Formatting

```csharp
public static string FormatCrashReport(CrashInfo crash)
{
    var sb = new StringBuilder();
    
    sb.AppendLine("╔════════════════════════════════════════╗");
    sb.AppendLine($"║ CRASH DETECTED {crash.CrashTime:g}  ║");
    sb.AppendLine("╚════════════════════════════════════════╝");
    sb.AppendLine();
    
    sb.AppendLine("┌─ Exception Information ──────────────┐");
    sb.AppendLine($"│ Type:    {crash.ExceptionType}");
    sb.AppendLine($"│ Message: {crash.Message}");
    sb.AppendLine("└──────────────────────────────────────┘");
    
    return sb.ToString();
}
```

### HTML Formatting

```csharp
public static string FormatCrashReportHtml(CrashInfo crash)
{
    var sb = new StringBuilder();
    
    sb.AppendLine("<!DOCTYPE html>");
    sb.AppendLine("<html>");
    sb.AppendLine("<head>");
    sb.AppendLine("    <title>Crash Report</title>");
    sb.AppendLine("    <style>");
    sb.AppendLine("        body { font-family: monospace; }");
    sb.AppendLine("        .header { background: #c41e3a; color: white; }");
    sb.AppendLine("        .section { border-left: 4px solid #c41e3a; }");
    sb.AppendLine("    </style>");
    sb.AppendLine("</head>");
    sb.AppendLine("<body>");
    
    sb.AppendLine($"<div class='header'>");
    sb.AppendLine($"<h1>Crash Report - {crash.CrashTime:yyyy-MM-dd HH:mm:ss}</h1>");
    sb.AppendLine($"</div>");
    
    sb.AppendLine($"<div class='section'>");
    sb.AppendLine($"<h3>Exception</h3>");
    sb.AppendLine($"<p><strong>Type:</strong> {HtmlEncode(crash.ExceptionType)}</p>");
    sb.AppendLine($"<p><strong>Message:</strong> {HtmlEncode(crash.Message)}</p>");
    sb.AppendLine($"</div>");
    
    sb.AppendLine("</body>");
    sb.AppendLine("</html>");
    
    return sb.ToString();
}
```

### Export to File

```csharp
public static void ExportCrashReportHtml(CrashInfo crash, string filePath)
{
    var html = FormatCrashReportHtml(crash);
    File.WriteAllText(filePath, html);
}
```

---

## Event System

### Event Declaration

```csharp
namespace Saviour.Core.Monitoring.Events;

// Define the delegate
public delegate void CrashDetectedEventHandler(object sender, CrashDetectedEventArgs e);

// Define event arguments
public class CrashDetectedEventArgs : EventArgs
{
    public CrashInfo CrashInfo { get; }
    
    public CrashDetectedEventArgs(CrashInfo crashInfo)
    {
        CrashInfo = crashInfo ?? throw new ArgumentNullException(nameof(crashInfo));
    }
}
```

### Publishing Events

```csharp
public class CrashMonitor
{
    public event CrashDetectedEventHandler? CrashDetected;
    
    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            var crashInfo = CaptureCrash(exception);
            
            // Fire the event
            CrashDetected?.Invoke(this, new CrashDetectedEventArgs(crashInfo));
        }
    }
}
```

### Subscribing to Events

```csharp
var monitor = new CrashMonitor();

// Subscribe with lambda
monitor.CrashDetected += (sender, args) =>
{
    Console.WriteLine($"Crash detected: {args.CrashInfo.ExceptionType}");
};

// Or with named method
monitor.CrashDetected += OnCrashDetected;

private void OnCrashDetected(object sender, CrashDetectedEventArgs args)
{
    // Handle crash
}
```

---

## Extending the System

### Adding Custom Log Handlers

```csharp
public class CrashLogger
{
    private readonly CrashMonitor _monitor;
    
    public CrashLogger(CrashMonitor monitor)
    {
        _monitor = monitor ?? throw new ArgumentNullException(nameof(monitor));
        _monitor.CrashDetected += OnCrashDetected;
    }
    
    private void OnCrashDetected(object sender, CrashDetectedEventArgs e)
    {
        var crash = e.CrashInfo;
        
        // Log to console
        Console.WriteLine($"[ERROR] {crash.ExceptionType} in {crash.MethodName}");
        
        // Log to file
        File.AppendAllText("crashes.log", 
            $"{DateTime.Now:O} | {crash.ExceptionType} | {crash.Message}\n");
        
        // Log to database
        LogToDatabase(crash);
    }
    
    private void LogToDatabase(CrashInfo crash)
    {
        // Implementation here
    }
}

// Use it
var monitor = new CrashMonitor();
var logger = new CrashLogger(monitor);
monitor.StartMonitoring();
```

### Adding Remote Reporting

```csharp
public class RemoteCrashReporter
{
    private readonly CrashMonitor _monitor;
    private readonly string _apiUrl;
    
    public RemoteCrashReporter(CrashMonitor monitor, string apiUrl)
    {
        _monitor = monitor;
        _apiUrl = apiUrl;
        _monitor.CrashDetected += OnCrashDetected;
    }
    
    private async void OnCrashDetected(object sender, CrashDetectedEventArgs e)
    {
        try
        {
            var crash = e.CrashInfo;
            var json = JsonSerializer.Serialize(crash);
            
            using var client = new HttpClient();
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await client.PostAsync($"{_apiUrl}/crashes", content);
            
            if (response.IsSuccessStatusCode)
                Console.WriteLine("[Saviour] Crash reported to server");
            else
                Console.WriteLine($"[Saviour] Failed to report: {response.StatusCode}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Saviour] Reporting error: {ex.Message}");
        }
    }
}
```

### Adding Custom Report Formats

```csharp
public static class CrashFormatter
{
    public static string FormatCrashReportJson(CrashInfo crash)
    {
        return JsonSerializer.Serialize(crash, new JsonSerializerOptions 
        { 
            WriteIndented = true 
        });
    }
    
    public static string FormatCrashReportXml(CrashInfo crash)
    {
        var xml = new XDocument(
            new XElement("CrashReport",
                new XElement("TimeStamp", crash.CrashTime),
                new XElement("ExceptionType", crash.ExceptionType),
                new XElement("Message", crash.Message),
                new XElement("Location",
                    new XElement("Class", crash.ClassName),
                    new XElement("Method", crash.MethodName),
                    new XElement("Assembly", crash.AssemblyName),
                    new XElement("Line", crash.LineNumber)
                )
            )
        );
        
        return xml.ToString();
    }
}
```

---

## Advanced Techniques

### Thread-Safe Crash Capture

```csharp
public class ThreadSafeCrashMonitor : CrashMonitor
{
    private readonly Queue<CrashInfo> _crashQueue = new();
    private readonly object _queueLock = new();
    
    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is not Exception exception)
            return;
        
        lock (_queueLock)
        {
            var crashInfo = CaptureCrash(exception);
            _crashQueue.Enqueue(crashInfo);
        }
        
        CrashDetected?.Invoke(this, new CrashDetectedEventArgs(crashInfo));
    }
    
    public CrashInfo[] GetPendingCrashes()
    {
        lock (_queueLock)
        {
            var crashes = _crashQueue.ToArray();
            _crashQueue.Clear();
            return crashes;
        }
    }
}
```

### Async Crash Handling

```csharp
public class AsyncCrashFormatter
{
    public static async Task<string> FormatCrashReportAsync(CrashInfo crash)
    {
        // Simulate async work (like decompilation)
        var decompiler = new AssemblyDecompiler();
        
        var sourceLine = await Task.Run(() =>
            decompiler.FindSourceLine(crash.AssemblyPath, crash.ClassName, 
                                     crash.MethodName)
        );
        
        var report = new StringBuilder();
        report.AppendLine($"Exception: {crash.ExceptionType}");
        report.AppendLine($"Message: {crash.Message}");
        
        if (sourceLine != null)
        {
            report.AppendLine("\nDecompiled Source:");
            report.AppendLine(sourceLine.GetCodeSnippet());
        }
        
        return report.ToString();
    }
}
```

---

## Performance Optimization Tips

### 1. Decompilation Caching
```csharp
// The AssemblyDecompiler already implements caching:
private Dictionary<string, DecompiledAssembly> _cache = new();

// Decompilation results are cached by assembly path
// This prevents re-decompiling the same assembly multiple times
```

### 2. Lazy Loading
```csharp
private Lazy<AssemblyDecompiler> _decompiler = new(() => new AssemblyDecompiler());

public AssemblyDecompiler Decompiler => _decompiler.Value;
// Decompiler is only created when first accessed
```

### 3. Async Exception Processing
```csharp
private async void OnCrashDetected(object sender, CrashDetectedEventArgs e)
{
    // Don't block the crash handler
    await Task.Run(() => ProcessCrash(e.CrashInfo));
}

private void ProcessCrash(CrashInfo crash)
{
    // Time-consuming operations here
    var source = _decompiler.FindSourceLine(...);
    ExportReport(crash);
}
```

---

## Testing Strategy

### Unit Testing Crash Capture

```csharp
[TestClass]
public class CrashMonitorTests
{
    [TestMethod]
    public void CaptureCrash_WithNullReferenceException_ExtractsInfo()
    {
        var monitor = new CrashMonitor();
        var ex = new NullReferenceException("Test message");
        
        var crashInfo = monitor.CaptureCrash(ex);
        
        Assert.AreEqual("NullReferenceException", crashInfo.ExceptionType);
        Assert.AreEqual("Test message", crashInfo.Message);
        Assert.IsNotNull(crashInfo.StackTrace);
    }
}
```

### Integration Testing

```csharp
[TestMethod]
public void Monitor_DetectsCrash_RaisesEvent()
{
    var monitor = new CrashMonitor();
    var crashDetected = false;
    
    monitor.CrashDetected += (s, e) =>
    {
        crashDetected = true;
        Assert.IsNotNull(e.CrashInfo);
    };
    
    monitor.StartMonitoring();
    
    try
    {
        throw new InvalidOperationException("Test crash");
    }
    catch
    {
        // Can't test unhandled exception easily in unit test
    }
}
```

---

## Troubleshooting Common Issues

### Issue: Decompilation Produces Unreadable Code

**Cause:** Obfuscated assembly

**Solution:**
```csharp
try
{
    var sourceLine = decompiler.FindSourceLine(assemblyPath, className, methodName);
}
catch (Exception ex)
{
    // Log error and continue with limited info
    Console.WriteLine($"Decompilation failed: {ex.Message}");
    // Fall back to showing just the crash info without source
}
```

### Issue: Stack Trace Not Parsed Correctly

**Cause:** Unusual stack trace format

**Solution:** Add more comprehensive regex patterns

```csharp
var patterns = new[]
{
    @"at\s+(?<class>[\w.]+)\.(?<method>\w+)\s*\((?<file>[^:]+):(?<line>\d+)\)",
    @"at\s+(?<class>[\w.]+)\.(?<method>\w+)",
    @"at\s+(?<method>\w+)\(.*\)"
};

foreach (var pattern in patterns)
{
    var match = Regex.Match(stackTrace, pattern);
    if (match.Success) break;
}
```

---

## Summary

The Saviour crash analyzer works by:

1. **Hooking** into AppDomain.UnhandledException
2. **Capturing** exception data and parsing stack traces
3. **Analyzing** assemblies and decompiling code
4. **Reporting** results through formatted reports
5. **Exporting** in multiple formats for analysis

Each component is designed to be extensible and can be modified or extended based on your needs.

---

**Happy crash hunting!**

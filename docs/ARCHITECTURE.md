# Saviour Architecture & Design

This document provides an in-depth explanation of Saviour's architecture and design decisions.

## High-Level Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                  Monitored Application                       │
│  (Runs with Saviour.Core.Monitoring dll reference)         │
└────────────────┬────────────────────────────────────────────┘
                 │ (Exception thrown)
                 ▼
┌─────────────────────────────────────────────────────────────┐
│            Saviour.Core.Monitoring.CrashMonitor             │
│  ┌─────────────────────────────────────────────────────┐   │
│  │ • Hooks AppDomain.UnhandledException               │   │
│  │ • Extracts exception data                          │   │
│  │ • Parses stack traces                              │   │
│  │ • Raises CrashDetected event                       │   │
│  └─────────────────────────────────────────────────────┘   │
└────────────────┬────────────────────────────────────────────┘
                 │ (CrashInfo object)
                 ▼
┌─────────────────────────────────────────────────────────────┐
│         Saviour.Core.Assembly.AssemblyDecompiler            │
│  ┌─────────────────────────────────────────────────────┐   │
│  │ • Loads assembly via ICSharpCode.Decompiler        │   │
│  │ • Decompiles methods to C#                         │   │
│  │ • Maps crash location to source lines              │   │
│  │ • Provides code snippets                           │   │
│  └─────────────────────────────────────────────────────┘   │
└────────────────┬────────────────────────────────────────────┘
                 │ (SourceCode + CrashSourceLine)
                 ▼
┌─────────────────────────────────────────────────────────────┐
│          Saviour.UI.Console (User Interface)                │
│  ┌─────────────────────────────────────────────────────┐   │
│  │ • Displays formatted crash reports                 │   │
│  │ • Shows decompiled source with highlighting        │   │
│  │ • Handles user interaction                         │   │
│  │ • Exports reports (HTML/text)                      │   │
│  └─────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────┘
```

## Component Details

### 1. Saviour.Core.Monitoring

**Responsibility:** Detect and capture crash information

**Key Classes:**
- `CrashMonitor` - Main monitoring service
- `CrashInfo` - Data transfer object
- `CrashDetectedEventArgs` - Event arguments

**How It Works:**

```csharp
// 1. Hook phase
AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

// 2. When exception occurs in target app
// 3. Capture phase - ParseStackTrace extracts:
//    - Method name (regex from stack trace)
//    - Class name (fully qualified)
//    - Assembly (via reflection)
//    - Line number (if PDB available)

// 4. Fire event to subscribers
CrashDetected?.Invoke(this, new CrashDetectedEventArgs(crashInfo));
```

**Stack Trace Parsing:**

The monitor parses stack traces using this regex pattern:

```
at Namespace.ClassName.MethodName(...) [in file.cs:line 42]
├─ "at" keyword
├─ ClassName (fully qualified)
├─ MethodName
├─ Parameters (ignored)
└─ Optional: file path and line number
```

**Example Parsing:**
```
Input:  "at Saviour.Sample.TestApp.UserService.FetchUserData() in Program.cs:line 35"
Output: ClassName = "Saviour.Sample.TestApp.UserService"
        MethodName = "FetchUserData"
        LineNumber = 35
        SourceFilePath = "Program.cs"
```

### 2. Saviour.Core.Assembly

**Responsibility:** Decompile assemblies and locate crash points in source

**Key Classes:**
- `AssemblyDecompiler` - Main decompilation engine
- `DecompiledAssembly` - Loaded assembly cache
- `CrashSourceLine` - Source location info

**How It Works:**

```csharp
// 1. Load phase - reads .NET metadata
var decompiler = new CSharpDecompiler(assemblyPath);

// 2. Analyze phase - get all types
var allTypes = decompiler.TypeSystem.GetAllTypeDefinitions();

// 3. Decompile phase - convert IL to C#
foreach (var type in allTypes)
{
    var sourceCode = decompiler.DecompileType(type.FullTypeName);
    cache[type.FullTypeName] = sourceCode;
}

// 4. Find phase - search for method in decompiled code
var sourceLine = FindSourceLine(assemblyPath, className, methodName);
```

**Why ICSharpCode.Decompiler?**
- Industry standard (used in ILSpy)
- Handles all .NET IL features
- Produces readable C# code
- Well-maintained open source project
- No licensing restrictions

**Caching Strategy:**
- Decompiled assemblies are cached in memory
- Prevents redundant decompilation
- Improves performance for multiple crashes in same assembly
- Can be cleared with `ClearCache()`

### 3. Saviour.UI.Console

**Responsibility:** Display reports and interact with user

**Key Classes:**
- `Program` - Console application entry point
- `CrashFormatter` - Report formatting

**Report Formats:**

**Console Format:**
```
╔════════════════════════════════════════╗
║ CRASH DETECTED at 2024-01-15 14:32:45 ║
╚════════════════════════════════════════╝

┌─ Exception Information ──────────────┐
│ Type:    NullReferenceException      │
│ Message: Object reference not set... │
└──────────────────────────────────────┘
```

**HTML Format:**
- Structured semantic HTML5
- Inline CSS styling
- Mobile-friendly responsive design
- Easy to email or archive

## Data Flow Example

### Scenario: NullReferenceException in UserService.FetchUserData

```
1. USER ACTION
   └─ Calls UserService.FetchUserData()
   
2. EXCEPTION THROWN
   string? userData = null;
   var length = userData.Length;  // <- HERE
   
3. APPDOMAIN CATCHES (Saviour hooked)
   UnhandledException event fires
   Exception: "Object reference not set to instance"
   
4. CRASHMONITOR CAPTURES
   ✓ ExceptionType: "NullReferenceException"
   ✓ Message: "Object reference not set to instance"
   ✓ StackTrace: "at Saviour.Sample.TestApp.UserService.FetchUserData()..."
   ✓ ClassName: "Saviour.Sample.TestApp.UserService"
   ✓ MethodName: "FetchUserData"
   └─ Creates CrashInfo object
   
5. EVENT FIRES
   CrashDetected event → UI Console handler
   
6. ASSEMBLY DECOMPILER
   ✓ Loads "Saviour.Sample.TestApp.dll"
   ✓ Finds "UserService" class
   ✓ Decompiles to C#
   ✓ Finds "FetchUserData" method
   ✓ Identifies line 35 as crash point
   └─ Creates CrashSourceLine with context
   
7. UI DISPLAY
   ✓ Shows formatted crash info
   ✓ Shows decompiled code snippet:
      31:     public void FetchUserData()
      32:     {
      33:         Console.WriteLine("[TestApp] Fetching...");
      34:         string? userData = null;
   >>> 35:         var length = userData.Length;
      36:     }
   ✓ Prompts to export report
```

## Design Patterns Used

### 1. Observer Pattern (Events)

```csharp
// CrashMonitor publishes
public event CrashDetectedEventHandler? CrashDetected;

// Subscribers listen
monitor.CrashDetected += (sender, args) => { /* handle */ };
```

**Benefit:** Loose coupling between crash detection and reporting

### 2. Strategy Pattern (Multiple Report Formats)

```csharp
public static string FormatCrashReport(CrashInfo crash)        // Console
public static string FormatCrashReportHtml(CrashInfo crash)   // HTML
```

**Benefit:** Easy to add more formats without changing core logic

### 3. Factory Pattern (Decompiler)

```csharp
public DecompiledAssembly LoadAssembly(string path)
{
    // Creates and configures DecompiledAssembly instance
}
```

**Benefit:** Hides decompilation complexity behind clean interface

### 4. Repository/Cache Pattern

```csharp
private Dictionary<string, DecompiledAssembly> _cache = new();
// Prevents redundant decompilation
```

**Benefit:** Performance improvement through caching

## Error Handling Strategy

```
Exception Scenarios:
├─ PDB Not Available
│  └─ Fall back to IL offset + decompilation
├─ Decompilation Fails
│  └─ Show raw IL offset, skip source display
├─ Assembly Not Found
│  └─ Log error, show what we have
├─ Stack Trace Unparseable
│  └─ Use TargetSite property as fallback
└─ Async Exceptions
   └─ Also hook TaskScheduler.UnobservedTaskException
```

## Performance Considerations

### Memory
- Decompilation is memory-intensive
- Cache prevents redundant work
- Consider `ClearCache()` for long-running monitors

### Speed
- First decompilation: ~1-2 seconds per assembly
- Cached lookups: <1ms
- Console display: immediate

### Scalability
- One CrashMonitor per AppDomain (lightweight)
- Multiple assemblies can be monitored
- Event handlers are synchronous (consider async for I/O)

## Thread Safety

```csharp
// CrashMonitor
private readonly object _lockObject = new();
lock (_lockObject) { /* critical section */ }

// AssemblyDecompiler
private readonly object _cacheLock = new();
lock (_cacheLock) { /* cache access */ }
// Thread-safe cache operations
```

## Extension Points

### Adding Custom Handlers

```csharp
public class LoggingHandler
{
    public void OnCrashDetected(object sender, CrashDetectedEventArgs e)
    {
        // Custom logging logic
        _logger.LogCrash(e.CrashInfo);
    }
}

// Register
monitor.CrashDetected += new LoggingHandler().OnCrashDetected;
```

### Adding New Report Formats

```csharp
public static string FormatCrashReportJson(CrashInfo crash)
{
    return JsonSerializer.Serialize(crash);
}

// Add to CrashFormatter class
```

### Adding Async Exception Handling

```csharp
TaskScheduler.UnobservedTaskException += (sender, args) =>
{
    if (args.Exception is Exception ex)
    {
        var crashInfo = monitor.CaptureCrash(ex);
        CrashDetected?.Invoke(this, new CrashDetectedEventArgs(crashInfo));
    }
};
```

## Future Enhancements

1. **WPF UI** - Rich graphical interface with crash history
2. **Remote Telemetry** - Send crashes to cloud service
3. **Performance Profiling** - Include CPU/memory metrics
4. **Source Code Mapping** - Integration with source servers
5. **Real-time Debugging** - Launch debugger on crash
6. **Machine Learning** - Crash prediction and patterns
7. **VS Extension** - Integrated IDE experience

## Testing Strategy

### Unit Tests (Add to project)

```csharp
[TestMethod]
public void CrashMonitor_CaptureCrash_ExtractsExceptionInfo()
{
    var monitor = new CrashMonitor();
    var ex = new NullReferenceException("Test message");
    var crash = monitor.CaptureCrash(ex);
    
    Assert.AreEqual("NullReferenceException", crash.ExceptionType);
    Assert.AreEqual("Test message", crash.Message);
}
```

### Integration Tests

```csharp
[TestMethod]
public void Decompiler_LoadAssembly_Succeeds()
{
    var decompiler = new AssemblyDecompiler();
    var result = decompiler.LoadAssembly("SampleApp.dll");
    
    Assert.IsNotNull(result);
    Assert.IsTrue(result.MethodSources.Count > 0);
}
```

---

**Saviour is built on solid design principles and modern C# practices for maintainability and extensibility.**

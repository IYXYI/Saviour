# Saviour - .NET Runtime Crash Analyzer

A modern, portable Windows desktop application that monitors .NET applications in real-time, detects unhandled exceptions, and provides detailed crash analysis with source code decompilation.

## Features

✅ **Real-time Crash Monitoring** - Detects unhandled exceptions as they occur  
✅ **Detailed Crash Information** - Captures stack traces, method names, class names, and DLL information  
✅ **PDB Symbol Support** - Uses debugging symbols when available for exact line numbers  
✅ **Assembly Decompilation** - Automatically decompiles assemblies using ILSpy engine to show source code  
✅ **Source Code Highlighting** - Highlights the exact line where the crash occurred  
✅ **Export Reports** - Export crash reports as HTML or text files for analysis  
✅ **Portable** - No additional installation required beyond .NET 7+  
✅ **Modern C# Code** - Built with .NET 7+ conventions and best practices  

## Quick Start

```bash
# Build the solution
dotnet build

# Run Saviour
dotnet run --project src/Saviour.UI.Console

# In another terminal, run the test app
dotnet run --project src/Saviour.Sample.TestApp
```

## Project Structure

```
Saviour/
├── src/
│   ├── Saviour.Core.Monitoring/      # Core crash detection engine
│   ├── Saviour.Core.Assembly/        # Assembly decompilation
│   ├── Saviour.UI.Console/           # Console UI & reporting
│   └── Saviour.Sample.TestApp/       # Sample test application
├── docs/
│   ├── QUICKSTART.md                 # Quick start guide
│   └── ARCHITECTURE.md               # Architecture & design
└── Saviour.sln
```

## Core Components

### CrashMonitor
Detects and captures unhandled exceptions in real-time.

### AssemblyDecompiler
Loads assemblies and decompiles them to C# using ILSpy engine.

### CrashFormatter
Formats and exports crash reports as HTML or text.

## Integration

Add to your .NET application:

```csharp
using Saviour.Core.Monitoring;

var monitor = new CrashMonitor();
monitor.CrashDetected += (s, e) => Console.WriteLine($"Crash: {e.CrashInfo}");
monitor.StartMonitoring();
```

## Documentation

- **QUICKSTART.md** - Get started in 5 minutes
- **ARCHITECTURE.md** - Deep dive into design and architecture

## Requirements

- .NET 7.0 SDK or later
- Windows OS
- Visual Studio 2022 or VS Code (recommended)

## License

Provided as a starter template for learning and development purposes.

---

**Saviour - Building More Reliable .NET Applications**

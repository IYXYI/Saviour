# Saviour Quick Start Guide

Get up and running with the Saviour crash analyzer in 5 minutes.

## 1. Build the Solution

```bash
cd Saviour
dotnet restore
dotnet build
```

## 2. Run Saviour

```bash
# Option A: Run with dotnet
dotnet run --project src/Saviour.UI.Console

# Option B: Run the compiled executable (if built in Release mode)
src/Saviour.UI.Console/bin/Release/net7.0/Saviour.exe
```

You should see the Saviour banner and a ready message.

## 3. Test with the Sample App

In a **separate terminal**:

```bash
dotnet run --project src/Saviour.Sample.TestApp
```

This will show a menu with test scenarios. Select one to trigger a crash that Saviour will detect.

## Expected Output

When a crash is detected, you'll see:

```
╔════════════════════════════════════════════════════════════════════╗
║ CRASH DETECTED at 2024-01-15 14:32:45                            ║
╚════════════════════════════════════════════════════════════════════╝

┌─ Exception Information ─────────────────────────────────────────┐
│ Type:    NullReferenceException                                │
│ Message: Object reference not set to an instance of an object.│
└─────────────────────────────────────────────────────────────────┘

[... detailed crash information ...]

[Saviour] Attempting to load and decompile source code...

[... decompiled source code with context ...]
```

## Key Features to Try

1. **Multiple Crash Types** - The sample app has 5 different exception types
2. **Export Reports** - When prompted, press 'Y' to export crash reports as HTML
3. **Source Code Display** - Watch as Saviour decompiles and displays the exact crash location
4. **Stack Trace Analysis** - See detailed stack trace parsing

## Integration into Your App

To use Saviour in your own .NET application:

```csharp
using Saviour.Core.Monitoring;

// In Program.cs
var monitor = new CrashMonitor();
monitor.StartMonitoring();

// Your application code here...
```

## File Structure

```
Saviour/
├── README.md                                    # This file
├── QUICKSTART.md                               # Quick start guide
├── docs/                                       # Additional documentation
│   └── ARCHITECTURE.md                         # Detailed architecture
└── src/
    ├── Saviour.Core.Monitoring/               # Core monitoring engine
    ├── Saviour.Core.Assembly/                 # Decompilation engine
    ├── Saviour.UI.Console/                    # Console application
    └── Saviour.Sample.TestApp/                # Sample app with crashes
```

## Next Steps

### For Learning
- Examine `CrashMonitor.cs` to understand crash detection
- Look at `AssemblyDecompiler.cs` to see decompilation logic
- Review `CrashFormatter.cs` for report generation

### For Customization
- Add custom event handlers in `Program.cs`
- Implement database logging
- Create WPF UI instead of console
- Add remote telemetry

### For Production
- Build in Release mode: `dotnet build -c Release`
- Distribute the console executable
- Include .NET 7 runtime if not on target machines
- Add error handling for edge cases

## Troubleshooting

**Q: "Project not found" error**  
A: Make sure you're in the Saviour root directory when running dotnet commands.

**Q: Nothing displays when app crashes**  
A: Ensure the sample test app is running in a Saviour-monitored context.

**Q: "Decompilation failed" message**  
A: This is OK - not all assemblies can be decompiled. The crash info is still captured.

**Q: "Assembly not found"**  
A: Make sure the assembly is in a location Saviour can access. Check the AssemblyPath in the crash report.

## What Happens Next?

Once you're comfortable with the basics:

1. **Advanced Crash Handling** - Implement custom handlers for different exception types
2. **Remote Reporting** - Send crashes to a server for analysis
3. **Performance Analysis** - Add profiling data to crash reports
4. **UI Enhancement** - Create a rich user interface with WPF
5. **IDE Integration** - Build a Visual Studio extension

---

**Ready to dive deeper?** Check out the ARCHITECTURE.md file for detailed technical information.

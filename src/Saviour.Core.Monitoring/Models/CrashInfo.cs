/// <summary>
/// Represents information about a crash or unhandled exception.
/// This model captures all essential data for crash analysis and reporting.
/// </summary>
namespace Saviour.Core.Monitoring.Models;

public class CrashInfo
{
    /// <summary>Gets or sets the exception type name (e.g., "NullReferenceException")</summary>
    public string ExceptionType { get; set; } = string.Empty;

    /// <summary>Gets or sets the exception message provided by the .NET runtime</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets the full stack trace from the exception</summary>
    public string StackTrace { get; set; } = string.Empty;

    /// <summary>Gets or sets the name of the method where the crash occurred</summary>
    public string MethodName { get; set; } = string.Empty;

    /// <summary>Gets or sets the fully qualified class name (namespace.ClassName)</summary>
    public string ClassName { get; set; } = string.Empty;

    /// <summary>Gets or sets the name of the assembly (.dll or .exe) containing the crashed code</summary>
    public string AssemblyName { get; set; } = string.Empty;

    /// <summary>Gets or sets the full path to the assembly file</summary>
    public string AssemblyPath { get; set; } = string.Empty;

    /// <summary>Gets or sets the line number in the source file (if PDB symbols are available)</summary>
    public int LineNumber { get; set; }

    /// <summary>Gets or sets the source file path (if PDB symbols are available)</summary>
    public string? SourceFilePath { get; set; }

    /// <summary>Gets or sets the IL offset within the method</summary>
    public int ILOffset { get; set; }

    /// <summary>Gets or sets when the crash was detected</summary>
    public DateTime CrashTime { get; set; } = DateTime.Now;

    /// <summary>Gets or sets the process ID of the crashed application</summary>
    public int ProcessId { get; set; }

    /// <summary>Gets or sets the process name</summary>
    public string ProcessName { get; set; } = string.Empty;

    /// <summary>Gets or sets any inner exception information (for nested exceptions)</summary>
    public CrashInfo? InnerException { get; set; }

    /// <summary>
    /// Generates a human-readable summary of the crash
    /// </summary>
    public override string ToString()
    {
        return $"{ExceptionType}: {Message} at {ClassName}.{MethodName} " +
               $"(Assembly: {AssemblyName}, Line: {LineNumber})";
    }
}

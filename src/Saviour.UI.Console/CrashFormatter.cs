/// <summary>
/// Formats crash information for console display with colors and structured layout
/// </summary>
namespace Saviour.UI.Console.Formatting;

using System;
using System.Text;
using Saviour.Core.Monitoring.Models;

/// <summary>
/// Provides methods to format and display crash information in a user-friendly way
/// </summary>
public class CrashFormatter
{
    /// <summary>
    /// Formats crash information as a detailed console report
    /// </summary>
    public static string FormatCrashReport(CrashInfo crash)
    {
        var sb = new StringBuilder();

        // Header with timestamp
        sb.AppendLine("╔════════════════════════════════════════════════════════════════════╗");
        sb.AppendLine($"║ CRASH DETECTED at {crash.CrashTime:yyyy-MM-dd HH:mm:ss}                      ║");
        sb.AppendLine("╚════════════════════════════════════════════════════════════════════╝");
        sb.AppendLine();

        // Exception Information
        sb.AppendLine("┌─ Exception Information ─────────────────────────────────────────────┐");
        sb.AppendLine($"│ Type:    {PadRight(crash.ExceptionType, 65)}│");
        sb.AppendLine($"│ Message: {PadRight(ProcessText(crash.Message, 65), 65)}│");
        sb.AppendLine("└─────────────────────────────────────────────────────────────────────┘");
        sb.AppendLine();

        // Location Information
        sb.AppendLine("┌─ Crash Location ────────────────────────────────────────────────────┐");
        sb.AppendLine($"│ Class:   {PadRight(crash.ClassName, 65)}│");
        sb.AppendLine($"│ Method:  {PadRight(crash.MethodName, 65)}│");
        sb.AppendLine($"│ Assembly: {PadRight(crash.AssemblyName, 64)}│");
        
        if (crash.LineNumber > 0)
        {
            sb.AppendLine($"│ Line:    {PadRight(crash.LineNumber.ToString(), 65)}│");
        }

        if (!string.IsNullOrEmpty(crash.SourceFilePath))
        {
            sb.AppendLine($"│ File:    {PadRight(crash.SourceFilePath, 65)}│");
        }

        sb.AppendLine("└─────────────────────────────────────────────────────────────────────┘");
        sb.AppendLine();

        // Process Information
        sb.AppendLine("┌─ Process Information ───────────────────────────────────────────────┐");
        sb.AppendLine($"│ Process: {PadRight(crash.ProcessName, 65)}│");
        sb.AppendLine($"│ PID:     {PadRight(crash.ProcessId.ToString(), 65)}│");
        sb.AppendLine("└─────────────────────────────────────────────────────────────────────┘");
        sb.AppendLine();

        // Stack Trace
        if (!string.IsNullOrEmpty(crash.StackTrace))
        {
            sb.AppendLine("┌─ Stack Trace ───────────────────────────────────────────────────────┐");
            var stackLines = crash.StackTrace.Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in stackLines.Take(10)) // Show first 10 stack frames
            {
                sb.AppendLine($"│ {PadRight(ProcessText(line, 67), 67)}│");
            }
            if (stackLines.Length > 10)
            {
                sb.AppendLine($"│ {PadRight($"... and {stackLines.Length - 10} more frames", 67)}│");
            }
            sb.AppendLine("└─────────────────────────────────────────────────────────────────────┘");
            sb.AppendLine();
        }

        // Inner Exception
        if (crash.InnerException != null)
        {
            sb.AppendLine("┌─ Inner Exception ───────────────────────────────────────────────────┐");
            sb.AppendLine($"│ Type:    {PadRight(crash.InnerException.ExceptionType, 65)}│");
            sb.AppendLine($"│ Message: {PadRight(ProcessText(crash.InnerException.Message, 65), 65)}│");
            sb.AppendLine("└─────────────────────────────────────────────────────────────────────┘");
            sb.AppendLine();
        }

        return sb.ToString();
    }

    /// <summary>
    /// Formats crash information as HTML for file export
    /// </summary>
    public static string FormatCrashReportHtml(CrashInfo crash)
    {
        var sb = new StringBuilder();

        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html>");
        sb.AppendLine("<head>");
        sb.AppendLine("    <meta charset=\"UTF-8\">");
        sb.AppendLine("    <title>Crash Report - Saviour</title>");
        sb.AppendLine("    <style>");
        sb.AppendLine("        body { font-family: 'Courier New', monospace; background: #f5f5f5; }");
        sb.AppendLine("        .container { max-width: 900px; margin: 20px auto; }");
        sb.AppendLine("        .header { background: #c41e3a; color: white; padding: 15px; border-radius: 5px; }");
        sb.AppendLine("        .section { background: white; margin-top: 10px; padding: 15px; border-left: 4px solid #c41e3a; }");
        sb.AppendLine("        .section h3 { margin-top: 0; color: #333; }");
        sb.AppendLine("        .field { margin: 8px 0; }");
        sb.AppendLine("        .label { font-weight: bold; color: #c41e3a; minimum-width: 100px; }");
        sb.AppendLine("        .stacktrace { background: #f9f9f9; padding: 10px; overflow-x: auto; }");
        sb.AppendLine("        code { color: #666; }");
        sb.AppendLine("    </style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine("    <div class=\"container\">");
        sb.AppendLine($"        <div class=\"header\"><h1>Crash Report - {crash.CrashTime:yyyy-MM-dd HH:mm:ss}</h1></div>");

        sb.AppendLine("        <div class=\"section\">");
        sb.AppendLine("            <h3>Exception Information</h3>");
        sb.AppendLine($"            <div class=\"field\"><span class=\"label\">Type:</span> {HtmlEncode(crash.ExceptionType)}</div>");
        sb.AppendLine($"            <div class=\"field\"><span class=\"label\">Message:</span> {HtmlEncode(crash.Message)}</div>");
        sb.AppendLine("        </div>");

        sb.AppendLine("        <div class=\"section\">");
        sb.AppendLine("            <h3>Crash Location</h3>");
        sb.AppendLine($"            <div class=\"field\"><span class=\"label\">Class:</span> {HtmlEncode(crash.ClassName)}</div>");
        sb.AppendLine($"            <div class=\"field\"><span class=\"label\">Method:</span> {HtmlEncode(crash.MethodName)}</div>");
        sb.AppendLine($"            <div class=\"field\"><span class=\"label\">Assembly:</span> {HtmlEncode(crash.AssemblyName)}</div>");
        if (crash.LineNumber > 0)
            sb.AppendLine($"            <div class=\"field\"><span class=\"label\">Line:</span> {crash.LineNumber}</div>");
        sb.AppendLine("        </div>");

        sb.AppendLine("        <div class=\"section\">");
        sb.AppendLine("            <h3>Process Information</h3>");
        sb.AppendLine($"            <div class=\"field\"><span class=\"label\">Process:</span> {HtmlEncode(crash.ProcessName)}</div>");
        sb.AppendLine($"            <div class=\"field\"><span class=\"label\">PID:</span> {crash.ProcessId}</div>");
        sb.AppendLine("        </div>");

        if (!string.IsNullOrEmpty(crash.StackTrace))
        {
            sb.AppendLine("        <div class=\"section\">");
            sb.AppendLine("            <h3>Stack Trace</h3>");
            sb.AppendLine("            <div class=\"stacktrace\">");
            sb.AppendLine($"                <code>{HtmlEncode(crash.StackTrace)}</code>");
            sb.AppendLine("            </div>");
            sb.AppendLine("        </div>");
        }

        sb.AppendLine("    </div>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");

        return sb.ToString();
    }

    /// <summary>
    /// Exports crash report to a text file
    /// </summary>
    public static void ExportCrashReportText(CrashInfo crash, string filePath)
    {
        File.WriteAllText(filePath, FormatCrashReport(crash));
    }

    /// <summary>
    /// Exports crash report to an HTML file
    /// </summary>
    public static void ExportCrashReportHtml(CrashInfo crash, string filePath)
    {
        File.WriteAllText(filePath, FormatCrashReportHtml(crash));
    }

    // Helper methods
    private static string PadRight(string text, int length) =>
        text.Length > length ? text.Substring(0, length - 3) + "..." : text.PadRight(length);

    private static string ProcessText(string text, int maxLength) =>
        text.Length > maxLength ? text.Substring(0, maxLength - 3) + "..." : text;

    private static string HtmlEncode(string text) =>
        System.Net.WebUtility.HtmlEncode(text);
}

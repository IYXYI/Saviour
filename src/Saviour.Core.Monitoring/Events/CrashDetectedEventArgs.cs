/// <summary>
/// Defines a contract for objects that handle crash events.
/// Implementations can log to files, databases, or UIs.
/// </summary>
namespace Saviour.Core.Monitoring.Events;

using Saviour.Core.Monitoring.Models;

/// <summary>EventHandler delegate for crash detection</summary>
public delegate void CrashDetectedEventHandler(object sender, CrashDetectedEventArgs e);

/// <summary>
/// Event arguments passed when a crash is detected
/// </summary>
public class CrashDetectedEventArgs : EventArgs
{
    /// <summary>Gets the crash information</summary>
    public CrashInfo CrashInfo { get; }

    /// <summary>Initializes a new instance of the CrashDetectedEventArgs class</summary>
    /// <param name="crashInfo">The crash information</param>
    public CrashDetectedEventArgs(CrashInfo crashInfo)
    {
        CrashInfo = crashInfo ?? throw new ArgumentNullException(nameof(crashInfo));
    }
}

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace SPlusWorkbench;

/// <summary>
/// Writes diagnostic messages without letting a logging failure take down the editor.
/// </summary>
internal static class CrashLog
{
    private static readonly object sync = new object();

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SPlusWorkbench", "diagnostics.log");

    /// <summary>
    /// Rotates an oversized log and records the current application and runtime versions.
    /// </summary>
    public static void Start(bool safeMode)
    {
        try
        {
            if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 1024 * 1024)
                File.Move(FilePath, FilePath + ".previous", true);
        }
        catch (Exception ex)
        {
            // We cannot use this same log to report why it failed.
            Trace.TraceError("Could not rotate the diagnostic log: " + ex.Message);
        }

        Write("Session started. Version " + typeof(CrashLog).Assembly.GetName().Version +
            "; OS " + RuntimeInformation.OSDescription +
            "; runtime " + RuntimeInformation.FrameworkDescription +
            "; safe mode " + safeMode);
    }

    /// <summary>
    /// Appends a timestamped message, serializing writes from worker threads.
    /// </summary>
    public static void Write(string message)
    {
        // A logging failure must not crash the editor or hide the original error.
        lock (sync)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.AppendAllText(FilePath, DateTimeOffset.Now.ToString("O") + " " +
                    message + Environment.NewLine);
            }
            catch (Exception ex)
            {
                // If the disk or folder is inaccessible, trying to log again
                // just gives us an endless loop. Report it to the debugger.
                Trace.TraceError("Could not write the diagnostic log: " + ex.Message);
            }
        }
    }

    /// <summary>
    /// Records the exception details along with the operation that failed.
    /// </summary>
    public static void Error(string location, Exception exception)
    {
        Write(location + ": " + exception);
    }
}

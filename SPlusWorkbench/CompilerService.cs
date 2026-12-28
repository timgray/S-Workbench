using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace SPlusWorkbench;

/// <summary>
/// Runs the installed Crestron cross compiler and interprets its diagnostics.
/// </summary>
internal static class CompilerService
{
    /// <summary>
    /// Runs SPlusCC with the selected processor target. Reports output through the callback and returns the process exit code.
    /// </summary>
    public static async Task<int> BuildAsync(string compiler, string module, string target,
        bool rebuild, Action<string> output)
    {
        ProcessStartInfo start = new ProcessStartInfo
        {
            FileName = compiler,
            WorkingDirectory = Path.GetDirectoryName(module)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        // ArgumentList handles spaces in file names without our own quoting rules.
        start.ArgumentList.Add(rebuild ? @"\rebuild" : @"\build");
        start.ArgumentList.Add(module);
        start.ArgumentList.Add(@"\target");
        start.ArgumentList.Add(target);

        using Process process = new Process { StartInfo = start };
        // The compiler can put diagnostics on either stream. Use the same
        // handler for both rather than guessing which stream has the errors.
        process.OutputDataReceived += ForwardCompilerOutput;
        process.ErrorDataReceived += ForwardCompilerOutput;

        void ForwardCompilerOutput(object sender, DataReceivedEventArgs e)
        {
            if (e.Data != null)
                output(e.Data);
        }

        if (!process.Start())
            throw new InvalidOperationException("The compiler did not start.");

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync();
        return process.ExitCode;
    }

    // The raw compiler output is always retained. These common formats are best-effort
    // location hints until the installed compiler's exact diagnostic format is tested.
    /// <summary>
    /// Returns the one-based source line from a recognized diagnostic, or zero if no location was reported.
    /// </summary>
    public static int GetLineNumber(string message)
    {
        // Try the explicit file and line forms first, then SPlusCC's
        // plain "Line 28" format. Each expression captures the line number.
        string[] patterns =
        {
            @"\.(?:usp|usl)""?\s*\(\s*(\d+)(?:\s*,\s*\d+)?\s*\)",
            @"\.(?:usp|usl)""?\s*:\s*(\d+)\b",
            @"\bline(?:\s+number)?\s*[:#]?\s*(\d+)\b"
        };

        foreach (string pattern in patterns)
        {
            Match match = Regex.Match(message, pattern, RegexOptions.IgnoreCase);
            if (match.Success && int.TryParse(match.Groups[1].Value, out int line) && line > 0)
                return line;
        }

        return 0;
    }

    /// <summary>
    /// Checks whether a compiler message names a SIMPL+ source file.
    /// </summary>
    public static bool MentionsSourceFile(string message)
    {
        return Regex.IsMatch(message, @"\.(?:usp|usl)\b", RegexOptions.IgnoreCase);
    }

    /// <summary>
    /// Identifies an error with a source location that can be marked in the editor.
    /// </summary>
    /// <summary>
    /// Checks whether the compiler reported a failed build or a nonzero error count.
    /// </summary>
    public static bool IsErrorDiagnostic(string message)
    {
        if (GetLineNumber(message) == 0)
            return false;

        // A warning may mention the word "error" in its explanation.
        Match severity = Regex.Match(message, @"\b(error|warning)\b", RegexOptions.IgnoreCase);
        return severity.Success &&
            severity.Value.Equals("error", StringComparison.OrdinalIgnoreCase) && IsError(message);
    }

    public static bool IsError(string message)
    {
        // SPlusCC emits "Total Error(s): 0" on successful builds.
        // Do not interpret the singular word Error in that summary as a diagnostic.
        Match total = Regex.Match(message, @"^\s*Total\s+Errors?\s*(?:\(s\))?\s*:\s*(\d+)\b",
            RegexOptions.IgnoreCase);
        if (total.Success && int.TryParse(total.Groups[1].Value, out int count))
            return count > 0;

        if (Regex.IsMatch(message, @"\b0\s+errors?\b|\berrors?\s*:\s*0\b",
            RegexOptions.IgnoreCase))
            return false;

        Match severity = Regex.Match(message, @"\b(error|warning)\b", RegexOptions.IgnoreCase);
        if (severity.Success && severity.Value.Equals("warning", StringComparison.OrdinalIgnoreCase) &&
            GetLineNumber(message) > 0)
            return false;

        return Regex.IsMatch(message, @"\berror\b|\bfailed\b|\b[1-9]\d*\s+errors\b",
            RegexOptions.IgnoreCase);
    }
}

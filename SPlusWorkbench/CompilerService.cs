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
    /// Runs SPlusCC with all selected processor targets in one invocation. Reports output through the callback and returns the process exit code.
    /// </summary>
    public static async Task<int> BuildAsync(string compiler, string module, CompileTargets targets,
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
        // A single target switch accepts multiple series arguments. Separate
        // invocations could overwrite the combined compatibility header.
        foreach (string target in CompilerTargets.Arguments(targets))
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
    public static bool IsErrorDiagnostic(string message)
    {
        return GetLineNumber(message) > 0 &&
            GetDiagnosticSeverity(message).Equals("error", StringComparison.OrdinalIgnoreCase) &&
            IsError(message);
    }

    /// <summary>
    /// Reads the summary count printed by SPlusCC, rather than counting a
    /// summary line as another diagnostic.
    /// </summary>
    public static bool TryGetTotalCount(string message, out bool warning, out int count)
    {
        Match total = Regex.Match(message, @"^\s*Total\s+(Error|Warning)(?:s|\s*\(s\))?\s*:\s*(\d+)\b",
            RegexOptions.IgnoreCase);
        warning = total.Success && total.Groups[1].Value.Equals("Warning", StringComparison.OrdinalIgnoreCase);
        count = 0;
        return total.Success && int.TryParse(total.Groups[2].Value, out count);
    }

    /// <summary>
    /// Checks whether the line reports a compiler warning.
    /// </summary>
    public static bool IsWarning(string message)
    {
        if (TryGetTotalCount(message, out bool warning, out int count))
            return warning && count > 0;

        if (Regex.IsMatch(message, @"\b0\s+warnings?\b|\bwarnings?\s*:\s*0\b", RegexOptions.IgnoreCase))
            return false;

        return GetDiagnosticSeverity(message).Equals("warning", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Checks whether the compiler reported an error or a failure.
    /// </summary>
    public static bool IsError(string message)
    {
        if (TryGetTotalCount(message, out bool warning, out int count))
            return !warning && count > 0;

        if (Regex.IsMatch(message, @"\b0\s+errors?\b|\berrors?\s*:\s*0\b", RegexOptions.IgnoreCase))
            return false;

        string severity = GetDiagnosticSeverity(message);
        if (severity.Equals("warning", StringComparison.OrdinalIgnoreCase))
            return false;

        return severity.Equals("error", StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(message, @"\bfailed\b|\b[1-9]\d*\s+errors\b", RegexOptions.IgnoreCase);
    }

    /// <summary>
    /// Returns the identity of a compiler diagnostic, excluding numeric totals
    /// and generic build-failure messages. The source prefix is case-insensitive
    /// on Windows; the diagnostic text itself stays intact.
    /// </summary>
    public static bool TryGetDiagnosticKey(string message, out bool warning, out string key)
    {
        warning = false;
        key = "";
        if (TryGetTotalCount(message, out _, out _))
            return false;

        // SPlusCC normally uses "[file.usp] Error 1002 (Line 28) - Missing ';'".
        // Also accept the common filename(line): warning/error form.
        Match diagnostic = Regex.Match(message.Trim(),
            @"^(?<source>\[[^\]]+\]\s*|.*?\.(?:usp|usl)""?(?:\s*\(\s*\d+(?:\s*,\s*\d+)?\s*\)|\s*:\s*\d+)?\s*:\s*)?(?<severity>error|warning)\b(?<detail>.*)$",
            RegexOptions.IgnoreCase);
        if (!diagnostic.Success)
            return false;

        string detail = diagnostic.Groups["detail"].Value.Trim();
        string source = diagnostic.Groups["source"].Value.Trim();
        // Messages without a source location need a diagnostic number or colon
        // so that "Error count ..." is not mistaken for a separate error.
        if (detail.Length == 0 || (source.Length == 0 &&
            !Regex.IsMatch(detail, @"^(?:\d+\b|:|\(\s*Line\b)", RegexOptions.IgnoreCase)))
            return false;

        string severity = diagnostic.Groups["severity"].Value.ToLowerInvariant();
        warning = severity == "warning";
        key = source.ToUpperInvariant() + "|" + severity + "|" + detail;
        return true;
    }

    private static string GetDiagnosticSeverity(string message)
    {
        // The normal SPlusCC diagnostic begins with a bracketed source path.
        // Ignore the path so a directory named Error or Warning is not a severity.
        string diagnostic = message.TrimStart();
        if (diagnostic.StartsWith("[", StringComparison.Ordinal))
        {
            int end = diagnostic.IndexOf(']');
            if (end >= 0)
                diagnostic = diagnostic.Substring(end + 1);
        }

        Match severity = Regex.Match(diagnostic, @"\b(error|warning)\b", RegexOptions.IgnoreCase);
        return severity.Success ? severity.Value : "";
    }
}

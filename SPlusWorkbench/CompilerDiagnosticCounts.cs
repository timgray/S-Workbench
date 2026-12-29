using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SPlusWorkbench;

/// <summary>
/// Counts unique source diagnostics across a build, retaining each target's results.
/// </summary>
internal sealed class CompilerDiagnosticCounts
{
    private static readonly CompileTargets[] Series =
    {
        CompileTargets.Series2, CompileTargets.Series3, CompileTargets.Series4
    };

    private sealed class TargetResult
    {
        public bool Started;
        public int? ReportedErrors;
        public int? ReportedWarnings;
        public bool Failed;
        public int ObservedErrorLines;
        public int ObservedWarningLines;
        public readonly HashSet<string> Errors = new HashSet<string>(StringComparer.Ordinal);
        public readonly HashSet<string> Warnings = new HashSet<string>(StringComparer.Ordinal);

        public int ErrorCount => Math.Max(ReportedErrors ?? 0, Errors.Count);
        public int WarningCount => Math.Max(ReportedWarnings ?? 0, Warnings.Count);
    }

    private readonly CompileTargets selectedTargets;
    private readonly Dictionary<CompileTargets, TargetResult> results =
        new Dictionary<CompileTargets, TargetResult>();
    private readonly HashSet<string> errors = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> warnings = new HashSet<string>(StringComparer.Ordinal);
    private CompileTargets currentTarget;
    private bool reportedFailure;

    public bool MultipleTargets => selectedTargets != CompileTargets.Series2 &&
        selectedTargets != CompileTargets.Series3 && selectedTargets != CompileTargets.Series4;

    public int Errors => MultipleTargets ? errors.Count : SingleTargetCount(errors.Count, false);
    public int Warnings => MultipleTargets ? warnings.Count : SingleTargetCount(warnings.Count, true);
    public bool HasErrors => reportedFailure || Errors > 0 || HasReportedErrors();
    public bool ErrorCountIncomplete => MultipleTargets && HasUnmatchedTotals(false);
    public bool WarningCountIncomplete => MultipleTargets && HasUnmatchedTotals(true);

    public CompilerDiagnosticCounts(CompileTargets targets)
    {
        selectedTargets = targets;
        // With a single target, diagnostics belong to it even if SPlusCC
        // does not print a series header. With multiple targets, wait for one.
        currentTarget = MultipleTargets ? CompileTargets.None : targets;
    }

    /// <summary>
    /// Records a native compiler line. A diagnostic's identity includes its
    /// severity, source file, line, error number and message, not its target.
    /// </summary>
    public void AddLine(string line)
    {
        CompileTargets section = ReadSeriesHeader(line);
        if (section != CompileTargets.None)
        {
            currentTarget = section;
            GetResult(section).Started = true;
            return;
        }

        if (CompilerService.TryGetTotalCount(line, out bool warning, out int count))
        {
            TargetResult result = GetResult(currentTarget);
            result.Started = true;
            // Totals describe diagnostics, not additional diagnostics.
            if (warning)
                result.ReportedWarnings = Math.Max(result.ReportedWarnings ?? 0, count);
            else
                result.ReportedErrors = Math.Max(result.ReportedErrors ?? 0, count);
            return;
        }

        if (CompilerService.TryGetDiagnosticKey(line, out bool isWarning, out string key))
        {
            TargetResult result = GetResult(currentTarget);
            result.Started = true;
            if (isWarning)
            {
                warnings.Add(key);
                result.Warnings.Add(key);
                result.ObservedWarningLines++;
            }
            else
            {
                errors.Add(key);
                result.Errors.Add(key);
                result.ObservedErrorLines++;
            }
            return;
        }

        if (CompilerService.IsError(line))
        {
            // A failure notice can be a build summary after the last target.
            // It makes the build fail, but is not another source diagnostic.
            reportedFailure = true;
            if (!MultipleTargets)
                GetResult(currentTarget).Failed = true;
        }
    }

    private TargetResult GetResult(CompileTargets target)
    {
        if (!results.TryGetValue(target, out TargetResult? result))
        {
            result = new TargetResult();
            results.Add(target, result);
        }
        return result;
    }

    private static CompileTargets ReadSeriesHeader(string line)
    {
        // Example from SPlusCC: "Compiling for 4-Series Output: ..."
        Match header = Regex.Match(line, @"^\s*Compiling for\s+([234])\s*[- ]?\s*Series\s+Output\b",
            RegexOptions.IgnoreCase);
        if (!header.Success)
            return CompileTargets.None;

        switch (header.Groups[1].Value)
        {
            case "2": return CompileTargets.Series2;
            case "3": return CompileTargets.Series3;
            case "4": return CompileTargets.Series4;
            default: return CompileTargets.None;
        }
    }

    private int SingleTargetCount(int uniqueCount, bool warning)
    {
        // A single target's numeric total does not include other generations.
        int count = uniqueCount;
        foreach (TargetResult result in results.Values)
            count = Math.Max(count, warning ? result.WarningCount : result.ErrorCount);
        return count;
    }

    private bool HasReportedErrors()
    {
        foreach (TargetResult result in results.Values)
            if (result.ReportedErrors > 0)
                return true;
        return false;
    }

    private bool HasUnmatchedTotals(bool warning)
    {
        foreach (TargetResult result in results.Values)
        {
            if (warning && result.ReportedWarnings > result.ObservedWarningLines)
                return true;
            if (!warning && result.ReportedErrors > result.ObservedErrorLines)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Describes the results for each selected series. Never infer that an
    /// unreported target compiled successfully from a different target's result.
    /// </summary>
    public List<string> DescribeTargets(int? exitCode)
    {
        List<string> lines = new List<string>();
        foreach (CompileTargets target in Series)
        {
            if (!selectedTargets.HasFlag(target))
                continue;

            string label = CompilerTargets.Describe(target) + ": ";
            if (!results.TryGetValue(target, out TargetResult? result) ||
                (!result.Started && !result.Failed))
            {
                lines.Add(label + "No individual result reported.");
                continue;
            }

            string status;
            if (result.Errors.Count > 0 || result.Failed)
                status = "Failed";
            else if (result.ReportedErrors > 0)
                status = "Errors reported, target attribution unconfirmed";
            else if (exitCode == 0 && !HasErrors)
                status = "Succeeded";
            else if (result.ReportedErrors == 0)
                status = "No errors reported";
            else
                status = "Completion not confirmed";

            // A final numeric total can cover the entire build rather than
            // just the last processor section. Do not assign those unseen
            // diagnostics to that processor as if we had identified them.
            string errorText = DescribeCount(result.Errors.Count, "error");
            if (result.ReportedErrors > result.ObservedErrorLines || (result.Failed && result.Errors.Count == 0))
                errorText = result.Errors.Count == 0 ? "error count unavailable" :
                    errorText + " identified";
            string warningText = DescribeCount(result.Warnings.Count, "warning");
            if (result.ReportedWarnings > result.ObservedWarningLines)
                warningText = result.Warnings.Count == 0 ? "warning count unavailable" :
                    warningText + " identified";
            lines.Add(label + status + " (" + errorText + ", " + warningText + ").");
        }
        return lines;
    }

    private static string DescribeCount(int count, string name)
    {
        return count + " " + name + (count == 1 ? "" : "s");
    }
}

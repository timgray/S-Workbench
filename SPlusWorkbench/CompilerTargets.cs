using System;
using System.Collections.Generic;
using System.IO;

namespace SPlusWorkbench;

/// <summary>
/// Processor generations selected for one compilation. Values can be combined.
/// </summary>
[Flags]
public enum CompileTargets
{
    None = 0,
    Series2 = 1,
    Series3 = 2,
    Series4 = 4,
    All = Series2 | Series3 | Series4
}

/// <summary>
/// Reads the compiler's target metadata and translates selections into command arguments.
/// </summary>
internal static class CompilerTargets
{
    public static bool IsValid(CompileTargets targets)
    {
        return targets != CompileTargets.None && (targets & ~CompileTargets.All) == CompileTargets.None;
    }

    /// <summary>
    /// Gets the arguments following the compiler's single target switch.
    /// </summary>
    public static string[] Arguments(CompileTargets targets)
    {
        if (!IsValid(targets))
            throw new ArgumentException("Select at least one supported processor generation.");

        List<string> names = new List<string>();
        if (targets.HasFlag(CompileTargets.Series2))
            names.Add("series2");
        if (targets.HasFlag(CompileTargets.Series3))
            names.Add("series3");
        if (targets.HasFlag(CompileTargets.Series4))
            names.Add("series4");
        return names.ToArray();
    }

    /// <summary>
    /// Returns a short label suitable for the toolbar and build log.
    /// </summary>
    public static string Describe(CompileTargets targets)
    {
        if (targets == CompileTargets.All)
            return "All Series";
        if (!IsValid(targets))
            return "No target";

        List<string> names = new List<string>();
        if (targets.HasFlag(CompileTargets.Series2))
            names.Add("2-Series");
        if (targets.HasFlag(CompileTargets.Series3))
            names.Add("3-Series");
        if (targets.HasFlag(CompileTargets.Series4))
            names.Add("4-Series");
        return string.Join(" + ", names);
    }

    /// <summary>
    /// Reads target generations from the generated USH beside an existing USP.
    /// A missing or unrecognized header uses the user's defaults.
    /// </summary>
    public static CompileTargets ForModule(string? modulePath, CompileTargets defaults)
    {
        if (modulePath == null ||
            !Path.GetExtension(modulePath).Equals(".usp", StringComparison.OrdinalIgnoreCase))
            return defaults;

        try
        {
            string header = Path.ChangeExtension(modulePath, ".ush");
            if (!File.Exists(header))
                return defaults;

            bool symbol = false;
            foreach (string line in File.ReadLines(header))
            {
                string entry = line.Trim();
                if (entry.Equals("[BEGIN]", StringComparison.OrdinalIgnoreCase) ||
                    entry.Equals("[END]", StringComparison.OrdinalIgnoreCase))
                    symbol = false;
                else if (entry.Equals("ObjTp=Symbol", StringComparison.OrdinalIgnoreCase))
                    symbol = true;
                else if (symbol && entry.StartsWith("Inclusions_CDS=", StringComparison.OrdinalIgnoreCase))
                {
                    CompileTargets targets = CompileTargets.None;
                    string value = entry.Substring("Inclusions_CDS=".Length);
                    foreach (string id in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                    {
                        // CDS IDs are Crestron's processor-family identifiers,
                        // not the series numbers passed on the command line.
                        switch (id)
                        {
                            case "5": targets |= CompileTargets.Series2; break;
                            case "6": targets |= CompileTargets.Series3; break;
                            case "7": targets |= CompileTargets.Series4; break;
                            default: return defaults;
                        }
                    }
                    return IsValid(targets) ? targets : defaults;
                }
            }
        }
        catch (IOException)
        {
            // A missing or unreadable generated header is not a source-open error.
        }
        catch (UnauthorizedAccessException)
        {
        }
        return defaults;
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace SPlusWorkbench;

/// <summary>
/// Locates the SIMPL# libraries declared by a module and the API files available for those libraries.
/// </summary>
internal static class LibraryApiFiles
{
    /// <summary>
    /// Returns distinct library names from actual compiler directives, not examples in comments.
    /// </summary>
    public static List<string> ReferencedNames(string source)
    {
        List<string> names = new List<string>();
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        BracketSyntax lexical = BracketSyntax.Analyze(source);

        // Look for a line starting with #USER_SIMPLSHARP_LIBRARY or
        // #CRESTRON_SIMPLSHARP_LIBRARY, followed by the quoted library name.
        // The lexical pass below rejects matches inside comments and help text.
        string pattern = @"^[ \t]*(?<directive>\#(?:USER|CRESTRON)_SIMPLSHARP_LIBRARY)[ \t]+""(?<name>[^""\r\n]+)""";
        foreach (Match match in Regex.Matches(source, pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline))
        {
            if (!lexical.IsCodeAt(match.Groups["directive"].Index))
                continue;

            // Support library paths as well as bare names without probing any
            // directory specified by the source code.
            string name = match.Groups["name"].Value.Trim().Replace('\\', '/');
            name = name.Substring(name.LastIndexOf('/') + 1);
            if (name.EndsWith(".clz", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);

            if (name.Length != 0 && name != "." && name != ".." &&
                name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && seen.Add(name))
                names.Add(name);
        }

        return names;
    }

    /// <summary>
    /// Finds API files for this module in its local compiler work directory.
    /// </summary>
    public static List<string> FindExisting(string? modulePath, string source)
    {
        List<string> result = new List<string>();
        if (string.IsNullOrWhiteSpace(modulePath))
            return result;

        List<string> names = ReferencedNames(source);
        if (names.Count == 0)
            return result;

        string? directory = Path.GetDirectoryName(modulePath);
        if (string.IsNullOrEmpty(directory))
            return result;

        // The working directory normally sits alongside the USP. Accept both
        // spellings of the commonly confused capital I and lowercase L.
        string[] workingFolders = { "SPlsWork", "SPIsWork" };
        HashSet<string> found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in workingFolders)
        {
            string work = Path.Combine(directory, folder);
            if (!Directory.Exists(work))
                continue;

            // Only inspect this module's compiler work directory, never the
            // full project or arbitrary library paths.
            foreach (string file in Directory.EnumerateFiles(work, "*", SearchOption.TopDirectoryOnly))
            {
                if (!Path.GetExtension(file).Equals(".api", StringComparison.OrdinalIgnoreCase))
                    continue;

                foreach (string name in names)
                {
                    if (string.Equals(Path.GetFileNameWithoutExtension(file), name, StringComparison.OrdinalIgnoreCase) &&
                        found.Add(file))
                        result.Add(file);
                }
            }
        }

        result.Sort(StringComparer.OrdinalIgnoreCase);
        return result;
    }
}

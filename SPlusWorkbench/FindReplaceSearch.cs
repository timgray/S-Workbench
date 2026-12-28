using System;
using System.Collections.Generic;

namespace SPlusWorkbench;

// Literal, non-overlapping matches within a fixed editor selection or document.
/// <summary>
/// Searches a fixed text range for literal, nonoverlapping matches.
/// </summary>
internal static class FindReplaceSearch
{
    /// <summary>
    /// Returns character offsets inside the requested range, honoring case and whole-word options.
    /// </summary>
    public static List<int> FindAll(string text, int start, int end, string find,
        bool matchCase, bool wholeWord)
    {
        List<int> matches = new List<int>();
        if (find.Length == 0 || start < 0 || end < start || end > text.Length)
            return matches;

        StringComparison comparison = matchCase
            ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        int position = start;

        while (find.Length <= end - position)
        {
            int match = text.IndexOf(find, position, end - position, comparison);
            if (match < 0)
                break;

            int after = match + find.Length;
            if (!wholeWord || (IsBoundary(text, match - 1) && IsBoundary(text, after)))
            {
                matches.Add(match);
                position = after;
            }
            else
            {
                // A rejected whole-word match may overlap a later valid match.
                position = match + 1;
            }
        }

        return matches;
    }

    private static bool IsBoundary(string text, int offset)
    {
        if (offset < 0 || offset >= text.Length)
            return true;
        char value = text[offset];
        return !char.IsLetterOrDigit(value) && value != '_';
    }
}

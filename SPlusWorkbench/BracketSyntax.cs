using System;
using System.Collections.Generic;

namespace SPlusWorkbench;

// Small lexical pass shared by bracket coloring and completion. This is not a
// compiler parser: it tracks nesting, comments, strings and SIMPL+ help text.
/// <summary>
/// Tracks bracket nesting and positions where SIMPL+ code is active.
/// </summary>
internal sealed class BracketSyntax
{
    public const int PaletteSize = 4;
    public const int UnmatchedClose = -1;

    private readonly Dictionary<int, int> colors = new Dictionary<int, int>();
    private readonly bool[] codePositions;

    private enum LexicalState
    {
        Code,
        LineComment,
        BlockComment,
        String,
        HelpText
    }

    private BracketSyntax(int length)
    {
        codePositions = new bool[length + 1];
    }

    /// <summary>
    /// Returns the palette index for a bracket at a document offset.
    /// </summary>
    public bool TryGetColor(int offset, out int color)
    {
        return colors.TryGetValue(offset, out color);
    }

    /// <summary>
    /// Checks whether the offset is outside a comment, string or help block.
    /// </summary>
    public bool IsCodeAt(int offset)
    {
        return offset >= 0 && offset < codePositions.Length && codePositions[offset];
    }

    /// <summary>
    /// Returns the matching closing bracket, or the null character for other input.
    /// </summary>
    public static char ClosingFor(char open)
    {
        switch (open)
        {
            case '(': return ')';
            case '[': return ']';
            case '{': return '}';
            default: return '\0';
        }
    }

    /// <summary>
    /// Checks whether the character closes a bracket pair.
    /// </summary>
    public static bool IsClosing(char value)
    {
        return value == ')' || value == ']' || value == '}';
    }

    // A help block is plain text, even when it contains unmatched brackets.
    private static bool IsDirectiveAtLineStart(string text, int offset, string directive)
    {
        if (!text.AsSpan(offset).StartsWith(directive.AsSpan(), StringComparison.OrdinalIgnoreCase))
            return false;

        int end = offset + directive.Length;
        if (end < text.Length && !char.IsWhiteSpace(text[end]))
            return false;

        for (int i = offset - 1; i >= 0 && text[i] != '\r' && text[i] != '\n'; i--)
            if (!char.IsWhiteSpace(text[i]))
                return false;
        return true;
    }

    /// <summary>
    /// Scans the complete document once, retaining nesting information across lines.
    /// </summary>
    public static BracketSyntax Analyze(string text)
    {
        BracketSyntax result = new BracketSyntax(text.Length);
        Stack<(char Close, int Color)> nesting = new Stack<(char, int)>();
        LexicalState state = LexicalState.Code;

        for (int i = 0; i < text.Length; i++)
        {
            char current = text[i];
            char next = i + 1 < text.Length ? text[i + 1] : '\0';
            result.codePositions[i] = state == LexicalState.Code;

            switch (state)
            {
                case LexicalState.LineComment:
                    if (current == '\r' || current == '\n')
                        state = LexicalState.Code;
                    continue;

                case LexicalState.BlockComment:
                    if (current == '*' && next == '/')
                    {
                        i++;
                        state = LexicalState.Code;
                    }
                    continue;

                case LexicalState.HelpText:
                    if (current == '#' && IsDirectiveAtLineStart(text, i, "#HELP_END"))
                        state = LexicalState.LineComment;
                    continue;

                case LexicalState.String:
                    if (current == '\r' || current == '\n')
                        state = LexicalState.Code;
                    else if (current == '\\' && next != '\0' && next != '\r' && next != '\n')
                        i++;
                    else if (current == '"')
                        state = LexicalState.Code;
                    continue;
            }

            if (current == '#' && IsDirectiveAtLineStart(text, i, "#HELP_BEGIN"))
            {
                state = LexicalState.HelpText;
                continue;
            }

            if (current == '/' && next == '/')
            {
                state = LexicalState.LineComment;
                i++;
                continue;
            }

            if (current == '/' && next == '*')
            {
                state = LexicalState.BlockComment;
                i++;
                continue;
            }

            if (current == '"')
            {
                state = LexicalState.String;
                continue;
            }

            // Each opening bracket owns its color until its matching closer
            // arrives. Modulo lets us reuse the palette for deeper nesting.
            char closing = ClosingFor(current);
            if (closing != '\0')
            {
                int color = nesting.Count % PaletteSize;
                result.colors.Add(i, color);
                nesting.Push((closing, color));
            }
            else if (IsClosing(current))
            {
                if (nesting.Count > 0 && nesting.Peek().Close == current)
                    result.colors.Add(i, nesting.Pop().Color);
                else
                    result.colors.Add(i, UnmatchedClose);
            }
        }

        result.codePositions[text.Length] = state == LexicalState.Code;
        return result;
    }
}

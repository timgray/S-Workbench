using System;
using System.Collections.Generic;

namespace SPlusWorkbench;

/// <summary>
/// Plans formatting and optional, conservative syntax edits for a SIMPL+ source document.
/// </summary>
internal static class CodeCleanup
{
    internal sealed class Edit
    {
        public int Offset { get; }
        public int Length { get; }
        public string Replacement { get; }
        public string Reason { get; }

        public Edit(int offset, int length, string replacement, string reason)
        {
            Offset = offset;
            Length = length;
            Replacement = replacement;
            Reason = reason;
        }
    }

    /// <summary>
    /// Normalizes code indentation and trims whitespace without changing line endings
    /// or the contents of strings, comments and module help.
    /// </summary>
    public static List<Edit> BuildEdits(string source, int tabSize, bool correctSyntax = false)
    {
        tabSize = Math.Clamp(tabSize, 1, 8);
        BracketSyntax syntax = BracketSyntax.Analyze(source);
        List<Edit> edits = new List<Edit>();
        int braceDepth = 0;
        int parenthesisDepth = 0;
        int squareDepth = 0;
        bool continued = false;
        bool inHelp = false;
        int? unbracedBodyIndent = null;
        int start = 0;

        while (start < source.Length)
        {
            int end = start;
            while (end < source.Length && source[end] != '\r' && source[end] != '\n')
                end++;

            int first = start;
            int existingIndent = 0;
            while (first < end && IsHorizontalSpace(source[first]))
            {
                if (source[first] == '\t')
                    existingIndent += tabSize - existingIndent % tabSize;
                else
                    existingIndent++;
                first++;
            }

            bool blank = first == end;
            bool protectedLine = !syntax.IsCodeAt(start);
            bool directive = !blank && source[first] == '#' && syntax.IsCodeAt(first);
            bool helpBegin = directive && IsWordAt(source, first, end, "#HELP_BEGIN");
            bool helpEnd = inHelp && !blank && IsWordAt(source, first, end, "#HELP_END");
            bool commentOnly = !blank && IsCommentStart(source, first, end);
            bool continuationLine = parenthesisDepth > 0 || squareDepth > 0 || continued;

            if (helpBegin || helpEnd)
            {
                // Only the two directives are source code. The body is verbatim
                // help text and may contain arbitrary whitespace or # characters.
                if (first > start)
                    edits.Add(new Edit(start, first - start, "", "Move help directive to left margin"));
                inHelp = helpBegin;
            }
            else if (inHelp)
            {
                // Do not reformat the module's help text.
            }
            else if (!protectedLine)
            {
                if (blank)
                {
                    // Remove whitespace on empty code lines, but retain the line itself.
                    if (end > start)
                        edits.Add(new Edit(start, end - start, "", "Remove whitespace from empty line"));
                }
                else if (!commentOnly)
                {
                    int wantedIndent;
                    bool structure = braceDepth == 0 && parenthesisDepth == 0 && squareDepth == 0 &&
                        IsWordAt(source, first, end, "STRUCTURE");
                    bool globalDeclaration = IsSignalOrParameter(source, first, end) ||
                        (braceDepth == 0 && parenthesisDepth == 0 && squareDepth == 0 &&
                            IsGlobalDeclaration(source, first, end));
                    string indentationReason = "Correct indentation";
                    if (directive || globalDeclaration || structure)
                    {
                        wantedIndent = 0;
                        indentationReason = directive ? "Move compiler directive to left margin" :
                            "Move declaration to left margin";
                    }
                    else if (continuationLine)
                    {
                        // Continuations may be aligned with a declaration or argument.
                        // Expand their tabs but preserve the existing visual alignment.
                        wantedIndent = existingIndent;
                    }
                    else
                    {
                        int leadingClosers = CountLeadingClosers(source, syntax, first, end);
                        int lineDepth = Math.Max(0, braceDepth - leadingClosers);
                        wantedIndent = lineDepth * tabSize;

                        // An unbraced control statement still owns its following statement.
                        if (unbracedBodyIndent.HasValue && source[first] != '{' && source[first] != '}')
                            wantedIndent = Math.Max(wantedIndent, unbracedBodyIndent.Value);
                    }

                    string indentation = new string(' ', wantedIndent);
                    if (!source.AsSpan(start, first - start).SequenceEqual(indentation.AsSpan()))
                        edits.Add(new Edit(start, first - start, indentation, indentationReason));

                    int trailing = end;
                    while (trailing > first && IsHorizontalSpace(source[trailing - 1]) &&
                        syntax.IsCodeAt(trailing - 1))
                        trailing--;
                    if (trailing != end)
                        edits.Add(new Edit(trailing, end - trailing, "", "Remove trailing whitespace"));

                    if (correctSyntax && structure)
                        AddStructureTerminator(source, syntax, first, edits);
                    else if (correctSyntax && braceDepth == 0 && parenthesisDepth == 0 &&
                        squareDepth == 0 && IsSignalOrParameter(source, first, end))
                        AddSignalTerminator(source, syntax, first, end, edits);

                    if (!directive)
                    {
                        char lastCode = UpdateNesting(source, syntax, first, end,
                            ref braceDepth, ref parenthesisDepth, ref squareDepth, out bool hasBrace);
                        if (lastCode != '\0')
                        {
                            continued = IsContinuation(lastCode);
                            bool controlHeader = IsControlHeader(source, first, end);
                            unbracedBodyIndent = controlHeader && !hasBrace && lastCode != ';' &&
                                parenthesisDepth == 0 ? wantedIndent + tabSize : null;
                        }
                    }
                }
                else if (!directive)
                {
                    // Preserve standalone comments, including their alignment. A
                    // block comment can end before actual code on the same line.
                    UpdateNesting(source, syntax, first, end,
                        ref braceDepth, ref parenthesisDepth, ref squareDepth, out _);
                }
            }
            else
            {
                // The line starts inside protected text. A block comment may
                // close partway through the line, followed by real code.
                UpdateNesting(source, syntax, first, end,
                    ref braceDepth, ref parenthesisDepth, ref squareDepth, out _);
            }

            start = end;
            if (start < source.Length && source[start] == '\r')
                start++;
            if (start < source.Length && source[start] == '\n')
                start++;
        }

        // An insertion at the start of a trailing-whitespace removal must
        // come first in this list. Applying edits backward removes the
        // whitespace before inserting the semicolon at that original offset.
        edits.Sort(CompareEdits);
        return edits;
    }

    private static int CompareEdits(Edit first, Edit second)
    {
        int byOffset = first.Offset.CompareTo(second.Offset);
        return byOffset != 0 ? byOffset : first.Length.CompareTo(second.Length);
    }

    private static readonly string[] SignalAndParameterTypes =
    {
        "DIGITAL_INPUT", "DIGITAL_OUTPUT", "ANALOG_INPUT", "ANALOG_OUTPUT",
        "STRING_INPUT", "STRING_OUTPUT", "BUFFER_INPUT", "INTEGER_PARAMETER",
        "SIGNED_INTEGER_PARAMETER", "LONG_INTEGER_PARAMETER",
        "SIGNED_LONG_INTEGER_PARAMETER", "STRING_PARAMETER"
    };

    private static readonly string[] GlobalTypes =
    {
        "INTEGER", "SIGNED_INTEGER", "LONG_INTEGER", "SIGNED_LONG_INTEGER",
        "STRING", "DYNAMIC", "VOLATILE", "NONVOLATILE", "STRUCTURE",
        "TCP_CLIENT", "TCP_SERVER", "UDP_SOCKET", "CEVENT", "CMUTEX",
        "FILE_INFO", "RAMP_INFO", "GATHEREVENTARGS", "GATHEREVENTHANDLER"
    };

    private static bool IsSignalOrParameter(string source, int first, int end)
    {
        foreach (string type in SignalAndParameterTypes)
            if (IsWordAt(source, first, end, type))
                return true;
        return false;
    }

    private static bool IsGlobalDeclaration(string source, int first, int end)
    {
        foreach (string type in GlobalTypes)
            if (IsWordAt(source, first, end, type))
                return true;

        // A structure instance or SIMPL# class can have a user-defined type.
        // A pair of identifiers separated by whitespace is a declaration
        // candidate at file scope. A continuation naming just a signal is not.
        if (!IsIdentifierStart(source[first]))
            return false;
        int offset = first + 1;
        while (offset < end && IsIdentifierPart(source[offset]))
            offset++;
        if (offset == end || !IsHorizontalSpace(source[offset]))
            return false;
        while (offset < end && IsHorizontalSpace(source[offset]))
            offset++;
        return offset < end && IsIdentifierStart(source[offset]);
    }

    private static bool IsIdentifierStart(char value)
    {
        return char.IsLetter(value) || value == '_';
    }

    private static bool IsIdentifierPart(char value)
    {
        return char.IsLetterOrDigit(value) || value == '_';
    }

    // Only accept a recognizable STRUCTURE name { ... } declaration. Do not
    // guess at a missing brace or infer a terminator from any other block.
    private static void AddStructureTerminator(string source, BracketSyntax syntax, int first, List<Edit> edits)
    {
        int offset = SkipTrivia(source, syntax, first + "STRUCTURE".Length);
        if (offset >= source.Length || !IsIdentifierStart(source[offset]))
            return;
        do
        {
            offset++;
        }
        while (offset < source.Length && IsIdentifierPart(source[offset]));

        offset = SkipTrivia(source, syntax, offset);
        if (offset >= source.Length || source[offset] != '{')
            return;

        int depth = 1;
        for (int i = offset + 1; i < source.Length; i++)
        {
            if (!syntax.IsCodeAt(i))
                continue;

            // A compiler directive can change which braces exist in a build.
            // Do not attempt a syntax repair in that ambiguous structure.
            if (source[i] == '#')
                return;

            if (source[i] == '{')
                depth++;
            else if (source[i] == '}' && --depth == 0)
            {
                int after = SkipTrivia(source, syntax, i + 1);
                if (after < source.Length && source[after] == ';')
                    return;

                // Refuse a second code token on the same line, rather than
                // risk changing an unusual or incomplete declaration.
                for (int j = i + 1; j < after; j++)
                {
                    if (source[j] == '\r' || source[j] == '\n')
                    {
                        edits.Add(new Edit(i + 1, 0, ";", "Add missing structure semicolon"));
                        return;
                    }
                }
                if (after == source.Length)
                    edits.Add(new Edit(i + 1, 0, ";", "Add missing structure semicolon"));
                return;
            }
        }
    }

    private static readonly string[] FunctionAndEventTypes =
    {
        "FUNCTION", "STRING_FUNCTION", "INTEGER_FUNCTION", "LONG_INTEGER_FUNCTION",
        "SIGNED_INTEGER_FUNCTION", "SIGNED_LONG_INTEGER_FUNCTION", "PUSH", "RELEASE",
        "CHANGE", "EVENT", "THREADSAFE", "SOCKETCONNECT", "SOCKETDISCONNECT",
        "SOCKETRECEIVE", "SOCKETSTATUS"
    };

    private static bool IsDeclarationKeyword(string source, int first, int end)
    {
        if (IsSignalOrParameter(source, first, end))
            return true;
        foreach (string type in GlobalTypes)
            if (IsWordAt(source, first, end, type))
                return true;
        foreach (string type in FunctionAndEventTypes)
            if (IsWordAt(source, first, end, type))
                return true;
        return false;
    }

    // A signal declaration may span several lines. Follow its comma-separated
    // identifiers and array dimensions, then put the semicolon after the last
    // item, not after each line. Leave ambiguous or incomplete lists alone.
    private static void AddSignalTerminator(string source, BracketSyntax syntax,
        int first, int end, List<Edit> edits)
    {
        int offset = first;
        foreach (string type in SignalAndParameterTypes)
        {
            if (IsWordAt(source, first, end, type))
            {
                offset += type.Length;
                break;
            }
        }
        if (offset == first)
            return;

        while (offset < source.Length)
        {
            offset = SkipTrivia(source, syntax, offset);
            if (offset >= source.Length || !IsIdentifierStart(source[offset]) ||
                IsDeclarationKeyword(source, offset, source.Length))
                return;

            offset++;
            while (offset < source.Length && IsIdentifierPart(source[offset]))
                offset++;
            if (offset < source.Length && source[offset] == '$')
                offset++;

            int itemEnd = offset;
            offset = SkipTrivia(source, syntax, offset);
            while (offset < source.Length && source[offset] == '[')
            {
                if (!TryReadArrayDimensions(source, syntax, ref offset))
                    return;
                itemEnd = offset;
                offset = SkipTrivia(source, syntax, offset);
            }

            if (offset < source.Length && source[offset] == ';')
                return;
            if (offset < source.Length && source[offset] == ',')
            {
                offset++;
                continue;
            }

            // A comma on the next line still belongs to this declaration.
            // If there is no comma, require EOF or a recognizable new statement
            // on a later line before proposing a missing semicolon.
            if (offset == source.Length ||
                IsFollowingDeclaration(source, itemEnd, offset))
                edits.Add(new Edit(itemEnd, 0, ";", "Add missing signal or parameter semicolon"));
            return;
        }
    }

    private static bool TryReadArrayDimensions(string source, BracketSyntax syntax, ref int offset)
    {
        Stack<char> closers = new Stack<char>();
        closers.Push(']');
        offset++;
        bool hasDimension = false;

        while (offset < source.Length)
        {
            char current = source[offset];
            if (IsCommentStart(source, offset, source.Length) ||
                !syntax.IsCodeAt(offset) || char.IsWhiteSpace(current))
            {
                offset = SkipTrivia(source, syntax, offset);
                continue;
            }

            if (current == '[' || current == '(')
                closers.Push(BracketSyntax.ClosingFor(current));
            else if (current == ']' || current == ')')
            {
                if (closers.Peek() != current)
                    return false;
                closers.Pop();
                if (closers.Count == 0)
                {
                    offset++;
                    return hasDimension;
                }
            }
            else if (current == '#' || current == ';' || current == '{' ||
                current == '}' || current == '"')
                return false;
            else if (IsIdentifierPart(current))
                hasDimension = true;

            offset++;
        }
        return false;
    }

    private static bool IsFollowingDeclaration(string source, int itemEnd, int next)
    {
        bool newLine = false;
        for (int i = itemEnd; i < next; i++)
        {
            if (source[i] == '\r' || source[i] == '\n')
            {
                newLine = true;
                break;
            }
        }
        if (!newLine)
            return false;

        int end = next;
        while (end < source.Length && source[end] != '\r' && source[end] != '\n')
            end++;

        // A bare identifier may be a continuation with a missing comma.
        // Do not guess which correction the programmer wanted.
        return source[next] == '#' || IsDeclarationKeyword(source, next, end) ||
            IsGlobalDeclaration(source, next, end);
    }

    private static int SkipTrivia(string source, BracketSyntax syntax, int offset)
    {
        while (offset < source.Length)
        {
            if (!char.IsWhiteSpace(source[offset]) && syntax.IsCodeAt(offset) &&
                !IsCommentStart(source, offset, source.Length))
                break;
            offset++;
        }
        return offset;
    }

    private static bool IsHorizontalSpace(char value)
    {
        return value == ' ' || value == '\t';
    }

    private static bool IsWordAt(string source, int start, int end, string word)
    {
        if (end - start < word.Length ||
            !source.AsSpan(start, word.Length).Equals(word.AsSpan(), StringComparison.OrdinalIgnoreCase))
            return false;

        int next = start + word.Length;
        return next == end || !(char.IsLetterOrDigit(source[next]) || source[next] == '_');
    }

    private static bool IsCommentStart(string source, int offset, int end)
    {
        return offset + 1 < end && source[offset] == '/' &&
            (source[offset + 1] == '/' || source[offset + 1] == '*');
    }

    private static int CountLeadingClosers(string source, BracketSyntax syntax, int first, int end)
    {
        int count = 0;
        for (int i = first; i < end; i++)
        {
            if (IsHorizontalSpace(source[i]))
                continue;
            if (source[i] != '}' || !syntax.IsCodeAt(i))
                break;
            count++;
        }
        return count;
    }

    private static char UpdateNesting(string source, BracketSyntax syntax, int first, int end,
        ref int braces, ref int parentheses, ref int squares, out bool hasBrace)
    {
        char lastCode = '\0';
        hasBrace = false;
        for (int i = first; i < end; i++)
        {
            char value = source[i];
            if (!syntax.IsCodeAt(i) || IsHorizontalSpace(value) || IsCommentStart(source, i, end))
                continue;

            lastCode = value;
            switch (value)
            {
                case '{': braces++; hasBrace = true; break;
                case '}': braces = Math.Max(0, braces - 1); hasBrace = true; break;
                case '(': parentheses++; break;
                case ')': parentheses = Math.Max(0, parentheses - 1); break;
                case '[': squares++; break;
                case ']': squares = Math.Max(0, squares - 1); break;
            }
        }
        return lastCode;
    }

    private static bool IsControlHeader(string source, int first, int end)
    {
        return IsWordAt(source, first, end, "IF") ||
            IsWordAt(source, first, end, "ELSE") ||
            IsWordAt(source, first, end, "FOR") ||
            IsWordAt(source, first, end, "WHILE") ||
            IsWordAt(source, first, end, "DO") ||
            IsWordAt(source, first, end, "WAIT");
    }

    private static bool IsContinuation(char value)
    {
        switch (value)
        {
            case ',': case '=': case '+': case '-': case '*': case '/':
            case '&': case '|': case '\\':
                return true;
            default:
                return false;
        }
    }
}

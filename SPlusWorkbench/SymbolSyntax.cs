using System;
using System.Collections.Generic;

namespace SPlusWorkbench;

internal enum SymbolKind
{
    Function,
    EventHandler
}

// Recognizes names declared in this document, then marks exact identifier
// occurrences throughout the same document, even before their declaration.
/// <summary>
/// Finds user-defined function and event names and marks their uses in the document.
/// </summary>
internal sealed class SymbolSyntax
{
    private static readonly HashSet<string> FunctionDeclarations = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "FUNCTION", "INTEGER_FUNCTION", "SIGNED_INTEGER_FUNCTION", "LONG_INTEGER_FUNCTION",
        "SIGNED_LONG_INTEGER_FUNCTION", "STRING_FUNCTION"
    };

    private static readonly HashSet<string> EventDeclarations = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "PUSH", "RELEASE", "CHANGE", "EVENT", "SOCKETCONNECT", "SOCKETDISCONNECT",
        "SOCKETRECEIVE", "SOCKETSTATUS"
    };

    private readonly Dictionary<int, (int Length, SymbolKind Kind)> marks =
        new Dictionary<int, (int, SymbolKind)>();

    /// <summary>
    /// Returns the length and type of a marked identifier at this offset.
    /// </summary>
    public bool TryGetSymbol(int offset, out (int Length, SymbolKind Kind) symbol)
    {
        return marks.TryGetValue(offset, out symbol);
    }

    private static bool IsIdentifierStart(char value)
    {
        return char.IsLetter(value) || value == '_';
    }
    private static bool IsIdentifierPart(char value)
    {
        return char.IsLetterOrDigit(value) || value == '_';
    }

    private static bool IsTriviaAt(string text, BracketSyntax lexical, int offset)
    {
        if (char.IsWhiteSpace(text[offset]) || !lexical.IsCodeAt(offset))
            return true;

        // The position immediately before a comment opener is in code.
        // The opener itself is nevertheless trivia for declaration scanning.
        return text[offset] == '/' && offset + 1 < text.Length &&
            (text[offset + 1] == '/' || text[offset + 1] == '*') && !lexical.IsCodeAt(offset + 1);
    }

    private static bool IsTrivia(string text, BracketSyntax lexical, int start, int end)
    {
        for (int i = start; i < end; i++)
            if (!IsTriviaAt(text, lexical, i))
                return false;
        return true;
    }

    private static int NextNonTrivia(string text, BracketSyntax lexical, int offset)
    {
        while (offset < text.Length && IsTriviaAt(text, lexical, offset))
            offset++;
        return offset;
    }

    /// <summary>
    /// Collects declarations first so names are highlighted even when used before their declaration.
    /// </summary>
    public static SymbolSyntax Analyze(string text, BracketSyntax lexical)
    {
        SymbolSyntax result = new SymbolSyntax();
        List<Token> tokens = new List<Token>();

        // Do not tokenize comments, strings or #HELP_BEGIN content.
        for (int i = 0; i < text.Length;)
        {
            if (!lexical.IsCodeAt(i) || !IsIdentifierStart(text[i]) ||
                (i > 0 && IsIdentifierPart(text[i - 1])))
            {
                i++;
                continue;
            }

            int start = i++;
            while (i < text.Length && lexical.IsCodeAt(i) && IsIdentifierPart(text[i]))
                i++;
            // A #directive name must keep its dedicated directive color.
            if (start == 0 || text[start - 1] != '#')
                tokens.Add(new Token(start, text.Substring(start, i - start)));
        }

        Dictionary<string, SymbolKind> names = new Dictionary<string, SymbolKind>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i + 1 < tokens.Count; i++)
        {
            Token declaration = tokens[i];
            Token name = tokens[i + 1];

            bool function = FunctionDeclarations.Contains(declaration.Text);
            bool handler = EventDeclarations.Contains(declaration.Text);
            if ((!function && !handler) || FunctionDeclarations.Contains(name.Text) ||
                EventDeclarations.Contains(name.Text) || !IsTrivia(text, lexical, declaration.End, name.Start))
                continue;

            if (function)
            {
                // A function declaration has a name followed by parentheses.
                // This excludes accidental matches while editing incomplete code.
                int afterName = NextNonTrivia(text, lexical, name.End);
                if (afterName >= text.Length || text[afterName] != '(')
                    continue;

                if (!names.ContainsKey(name.Text))
                    names.Add(name.Text, SymbolKind.Function);
            }
            else
            {
                // For a qualified C# event, mark its event member rather than
                // the object's name. Simple PUSH/CHANGE/RELEASE names are unchanged.
                if (declaration.Text.Equals("EVENT", StringComparison.OrdinalIgnoreCase))
                {
                    int next = i + 2;
                    while (next < tokens.Count)
                    {
                        int separator = NextNonTrivia(text, lexical, name.End);
                        if (separator >= text.Length || text[separator] != '.' ||
                            !IsTrivia(text, lexical, separator + 1, tokens[next].Start))
                            break;
                        name = tokens[next++];
                    }
                }

                // An event identifier takes precedence when a name is shared.
                names[name.Text] = SymbolKind.EventHandler;
            }
        }

        foreach (Token token in tokens)
            if (names.TryGetValue(token.Text, out SymbolKind kind))
                result.marks.Add(token.Start, (token.Text.Length, kind));

        return result;
    }

    private sealed class Token
    {
        public int Start { get; }
        public string Text { get; }
        public int End => Start + Text.Length;

        public Token(int start, string text)
        {
            Start = start;
            Text = text;
        }
    }
}

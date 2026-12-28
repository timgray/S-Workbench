using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using ICSharpCode.AvalonEdit;

namespace SPlusWorkbench;

/// <summary>
/// Finds and replaces text within the original selected block or whole document.
/// </summary>
public partial class FindReplaceWindow : Window
{
    private readonly TextEditor editor;
    private readonly bool selectionScope;
    private readonly int scopeStart;
    private int scopeEnd;
    private int nextOffset;
    private int currentMatch = -1;
    private bool initialized;

    public string FindText => FindBox.Text;
    public string ReplacementText => ReplaceBox.Text;

    /// <summary>
    /// Captures the search scope before opening the dialog.
    /// </summary>
    public FindReplaceWindow(TextEditor editor, string lastFind, string lastReplace)
    {
        this.editor = editor;

        // Capture scope before Find Next changes the visible editor selection.
        selectionScope = editor.SelectionLength > 0;
        scopeStart = selectionScope ? editor.SelectionStart : 0;
        scopeEnd = selectionScope ? scopeStart + editor.SelectionLength : editor.Document.TextLength;
        nextOffset = scopeStart;

        InitializeComponent();
        FindBox.Text = lastFind;
        ReplaceBox.Text = lastReplace;
        initialized = true;

        UpdateScopeText();
        UpdateButtons();
        Loaded += FocusFindBox;
    }

    private void FocusFindBox(object sender, RoutedEventArgs e)
    {
        FindBox.Focus();
        FindBox.SelectAll();
    }

    // Keep the scope we started with, even when Find Next changes the visible selection.
    private void UpdateScopeText()
    {
        ScopeText.Text = selectionScope
            ? "Scope: Selected block (" + (scopeEnd - scopeStart) + " characters)"
            : "Scope: Whole document";
    }

    private void UpdateButtons()
    {
        bool hasSearch = FindBox.Text.Length > 0;
        FindNextButton.IsEnabled = hasSearch;
        ReplaceNextButton.IsEnabled = hasSearch && !editor.IsReadOnly;
        ReplaceAllButton.IsEnabled = hasSearch && !editor.IsReadOnly;
    }

    private void ResetSearch()
    {
        if (!initialized)
            return;

        currentMatch = -1;
        nextOffset = scopeStart;
        ResultText.Text = "";
        UpdateButtons();
    }

    private void FindCriteriaChanged(object sender, TextChangedEventArgs e)
    {
        ResetSearch();
    }
    private void SearchOptionChanged(object sender, RoutedEventArgs e)
    {
        ResetSearch();
    }

    private List<int> Matches()
    {
        return FindReplaceSearch.FindAll(editor.Document.Text, scopeStart, scopeEnd, FindBox.Text,
            MatchCaseBox.IsChecked == true, WholeWordBox.IsChecked == true);
    }

    private int FindNextMatchIndex(List<int> matches)
    {
        for (int index = 0; index < matches.Count; index++)
        {
            if (matches[index] >= nextOffset)
                return index;
        }
        return -1;
    }

    private void Reveal(int offset, int length)
    {
        editor.Select(offset, length);
        editor.ScrollToLine(editor.Document.GetLineByOffset(offset).LineNumber);
        editor.TextArea.Caret.BringCaretToView();
    }

    private void FindNextClick(object sender, RoutedEventArgs e)
    {
        List<int> matches = Matches();
        if (matches.Count == 0)
        {
            currentMatch = -1;
            ResultText.Text = "No matches in the current scope.";
            return;
        }

        int index = FindNextMatchIndex(matches);
        if (index < 0)
            index = 0; // Find Next may wrap, but never outside the captured scope.

        currentMatch = matches[index];
        nextOffset = currentMatch + FindBox.Text.Length;
        Reveal(currentMatch, FindBox.Text.Length);
        ResultText.Text = "Match " + (index + 1) + " of " + matches.Count + ".";
    }

    private void ReplaceNextClick(object sender, RoutedEventArgs e)
    {
        if (editor.IsReadOnly || FindBox.Text.Length == 0)
            return;

        List<int> matches = Matches();
        int matchIndex = currentMatch >= 0 ? matches.IndexOf(currentMatch) : -1;
        if (matchIndex < 0)
            matchIndex = FindNextMatchIndex(matches);

        if (matchIndex < 0)
        {
            ResultText.Text = "No more matches in this scope. Find Next can wrap.";
            return;
        }

        int offset = matches[matchIndex];

        string replacement = ReplaceBox.Text;
        int searchLength = FindBox.Text.Length;

        using (editor.Document.RunUpdate())
        {
            editor.Document.Replace(offset, searchLength, replacement);
            // The next match must stay inside the original selection, adjusted
            // for the number of characters we just added or removed.
            scopeEnd += replacement.Length - searchLength;
            nextOffset = offset + replacement.Length;
            currentMatch = -1;
            editor.Select(offset, replacement.Length);
        }

        Reveal(offset, replacement.Length);
        UpdateScopeText();
        ResultText.Text = "Replaced 1 occurrence.";
    }

    private void ReplaceAllClick(object sender, RoutedEventArgs e)
    {
        if (editor.IsReadOnly || FindBox.Text.Length == 0)
            return;

        List<int> matches = Matches();
        if (matches.Count == 0)
        {
            ResultText.Text = "No matches in the current scope.";
            return;
        }

        string replacement = ReplaceBox.Text;
        int searchLength = FindBox.Text.Length;

        // Apply the original matches in reverse offset order. The operation
        // stays in scope and will never match text it just inserted.
        using (editor.Document.RunUpdate())
        {
            for (int i = matches.Count - 1; i >= 0; i--)
                editor.Document.Replace(matches[i], searchLength, replacement);

            scopeEnd += matches.Count * (replacement.Length - searchLength);
            currentMatch = -1;
            nextOffset = scopeEnd;
            if (selectionScope)
                editor.Select(scopeStart, scopeEnd - scopeStart);
            else
                editor.Select(matches[0], replacement.Length);
        }

        if (!selectionScope)
            Reveal(matches[0], replacement.Length);
        UpdateScopeText();
        ResultText.Text = matches.Count == 1
            ? "Replaced 1 occurrence." : "Replaced " + matches.Count + " occurrences.";
    }
}

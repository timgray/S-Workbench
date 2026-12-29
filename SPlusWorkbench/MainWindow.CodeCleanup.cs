using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;

namespace SPlusWorkbench;

public partial class MainWindow
{
    private void CodeCleanupClick(object sender, RoutedEventArgs e)
    {
        DocumentTab? document = ActiveDocument;
        if (document == null || document.Editor.IsReadOnly || building)
            return;

        TextEditor editor = document.Editor;
        try
        {
            string original = editor.Text;
            List<CodeCleanup.Edit> edits = CodeCleanup.BuildEdits(original, editor.Options.IndentationSize,
                settings.CleanupCorrectSyntax);
            if (edits.Count == 0)
            {
                StatusText.Text = "Code cleanup: no changes needed.";
                return;
            }

            List<CodeCleanupPreviewWindow.PreviewRow> rows = BuildCleanupPreview(editor.Document, edits);
            CodeCleanupPreviewWindow preview = new CodeCleanupPreviewWindow(rows,
                settings.CleanupCorrectSyntax, edits.Count) { Owner = this };
            if (preview.ShowDialog() != true)
            {
                StatusText.Text = "Code cleanup canceled.";
                return;
            }

            // The proposed edits reference the original source offsets.
            // Never apply them if the document changed while the preview was open.
            if (editor.IsReadOnly || building || !string.Equals(editor.Text, original, StringComparison.Ordinal))
            {
                StatusText.Text = "Source changed. Run Code Cleanup again.";
                return;
            }

            // Apply the approved ranges backward so the original offsets stay
            // valid, and group all edits into one undoable operation.
            using (editor.Document.RunUpdate())
            {
                for (int i = edits.Count - 1; i >= 0; i--)
                {
                    CodeCleanup.Edit edit = edits[i];
                    editor.Document.Replace(edit.Offset, edit.Length, edit.Replacement);
                }
            }

            StatusText.Text = "Code cleanup: " + edits.Count + " changes. Undo with Ctrl+Z.";
            editor.Focus();
        }
        catch (Exception ex)
        {
            ShowError("Could not clean up the source", ex);
        }
    }

    private static List<CodeCleanupPreviewWindow.PreviewRow> BuildCleanupPreview(TextDocument document,
        List<CodeCleanup.Edit> edits)
    {
        List<CodeCleanupPreviewWindow.PreviewRow> rows = new List<CodeCleanupPreviewWindow.PreviewRow>();
        int index = 0;
        while (index < edits.Count)
        {
            DocumentLine line = document.GetLineByOffset(edits[index].Offset);
            string original = document.GetText(line.Offset, line.Length);
            StringBuilder changed = new StringBuilder(original);
            List<string> reasons = new List<string>();
            int first = index;

            // All planned edits are within individual lines and sorted by
            // document offset. Combine them for one before/after row per line.
            while (index < edits.Count &&
                document.GetLineByOffset(edits[index].Offset).LineNumber == line.LineNumber)
            {
                if (!reasons.Contains(edits[index].Reason))
                    reasons.Add(edits[index].Reason);
                index++;
            }

            for (int i = index - 1; i >= first; i--)
            {
                CodeCleanup.Edit edit = edits[i];
                int offset = edit.Offset - line.Offset;
                changed.Remove(offset, edit.Length);
                changed.Insert(offset, edit.Replacement);
            }

            rows.Add(new CodeCleanupPreviewWindow.PreviewRow(
                "Line " + line.LineNumber + ": " + string.Join(", ", reasons), original, changed.ToString()));
        }
        return rows;
    }
}

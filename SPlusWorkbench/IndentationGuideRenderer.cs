using System;
using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

namespace SPlusWorkbench;

/// <summary>
/// Draws the indentation grid behind the visible source lines without modifying the document.
/// </summary>
internal sealed class IndentationGuideRenderer : IBackgroundRenderer
{
    private readonly TextEditor editor;
    private bool enabled;
    private Pen guidePen = new Pen(Brushes.Gray, 1);

    /// <summary>
    /// Installs the renderer in the existing editor and applies the current preferences.
    /// </summary>
    public IndentationGuideRenderer(TextEditor editor, bool enabled, AppearanceSettings appearance)
    {
        this.editor = editor;
        editor.TextArea.TextView.BackgroundRenderers.Add(this);
        Update(enabled, appearance);
    }

    public KnownLayer Layer => KnownLayer.Background;

    /// <summary>
    /// Refreshes the guide visibility and color after a preference or theme change.
    /// </summary>
    public void Update(bool showGuides, AppearanceSettings appearance)
    {
        enabled = showGuides;
        bool dark = EditorPalette.IsDarkColor(appearance.GetPalette().Background);
        guidePen = new Pen(AppearanceTheme.Brush(dark ? "#424B57" : "#D7DDE4"), 1);
        guidePen.Freeze();
        editor.TextArea.TextView.InvalidateLayer(Layer);
    }

    /// <summary>
    /// Draws guides only for the leading whitespace of currently visible lines.
    /// </summary>
    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (!enabled || !textView.VisualLinesValid || textView.Document == null)
            return;

        TextDocument document = textView.Document;
        int tabSize = Math.Max(1, editor.Options.IndentationSize);
        double columnWidth = textView.WideSpaceWidth;
        if (columnWidth <= 0)
            return;

        // A blank run uses the indentation shared by the nonblank lines on
        // either side. Cache that run for this render instead of scanning it
        // again for every visible blank line.
        int blankRunEnd = -1;
        int blankRunIndent = 0;

        foreach (VisualLine visualLine in textView.VisualLines)
        {
            DocumentLine line = visualLine.FirstDocumentLine;
            int indent = GetIndentation(document, line, tabSize, out bool blank);
            if (blank)
            {
                if (line.LineNumber > blankRunEnd)
                    blankRunIndent = GetBlankRunIndentation(document, line, tabSize, out blankRunEnd);

                indent = Math.Max(indent, blankRunIndent);
            }

            double top = Math.Max(0, visualLine.VisualTop - textView.ScrollOffset.Y);
            double bottom = Math.Min(textView.ActualHeight,
                visualLine.VisualTop + visualLine.Height - textView.ScrollOffset.Y);
            if (bottom <= top)
                continue;

            // Draw only inside leading whitespace. A guide at exactly the
            // indentation column would touch the first character of the code.
            int guideLimit = indent - 1;
            for (int column = tabSize; column <= guideLimit; column += tabSize)
            {
                double x = column * columnWidth - textView.ScrollOffset.X - 1;
                if (x < 0)
                    continue;
                if (x > textView.ActualWidth)
                    break;

                drawingContext.DrawLine(guidePen, new Point(x, top), new Point(x, bottom));
            }
        }
    }

    private static int GetIndentation(TextDocument document, DocumentLine line, int tabSize, out bool blank)
    {
        int columns = 0;
        for (int offset = line.Offset; offset < line.EndOffset; offset++)
        {
            char character = document.GetCharAt(offset);
            if (character == ' ')
                columns++;
            else if (character == '\t')
                columns += tabSize - columns % tabSize;
            else
            {
                blank = false;
                return columns;
            }
        }

        blank = true;
        return columns;
    }

    private static int GetBlankRunIndentation(TextDocument document, DocumentLine line, int tabSize, out int runEnd)
    {
        int previousIndent = 0;
        DocumentLine? previous = line.PreviousLine;
        while (previous != null)
        {
            previousIndent = GetIndentation(document, previous, tabSize, out bool blank);
            if (!blank)
                break;
            previous = previous.PreviousLine;
        }

        runEnd = line.LineNumber;
        int nextIndent = 0;
        DocumentLine? next = line.NextLine;
        while (next != null)
        {
            nextIndent = GetIndentation(document, next, tabSize, out bool blank);
            if (!blank)
                break;
            runEnd = next.LineNumber;
            next = next.NextLine;
        }

        if (previous == null || next == null)
            return 0;

        return Math.Min(previousIndent, nextIndent);
    }
}

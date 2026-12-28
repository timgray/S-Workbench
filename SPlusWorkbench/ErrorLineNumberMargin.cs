using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;

namespace SPlusWorkbench;

// Keep AvalonEdit's native margin measurement and mouse/selection behavior.
// Draw a bold, high-contrast red badge for error lines.
/// <summary>
/// Draws compiler error markers that follow their source lines as the document changes.
/// </summary>
internal sealed class ErrorLineNumberMargin : LineNumberMargin
{
    private readonly TextDocument source;
    private readonly List<TextAnchor> errors = new List<TextAnchor>();
    private Brush errorBrush = Brushes.Red;
    private Brush errorBackground = Brushes.DarkRed;
    private const double NumberPadding = 3;

    private ErrorLineNumberMargin(TextDocument source)
    {
        this.source = source;
    }

    /// <summary>
    /// Replaces AvalonEdit's number margin while keeping its normal selection behavior.
    /// </summary>
    public static ErrorLineNumberMargin Install(TextEditor editor, AppearanceSettings appearance)
    {
        ErrorLineNumberMargin margin = new ErrorLineNumberMargin(editor.Document);
        margin.ClipToBounds = true;
        margin.SetBinding(Control.ForegroundProperty, new Binding(nameof(TextEditor.LineNumbersForeground))
        {
            Source = editor
        });
        margin.UpdateAppearance(appearance);

        // Replace only the existing number margin; retain the separator.
        for (int i = 0; i < editor.TextArea.LeftMargins.Count; i++)
        {
            if (editor.TextArea.LeftMargins[i] is LineNumberMargin)
            {
                editor.TextArea.LeftMargins.RemoveAt(i);
                editor.TextArea.LeftMargins.Insert(i, margin);
                return margin;
            }
        }

        editor.TextArea.LeftMargins.Insert(0, margin);
        return margin;
    }

    /// <summary>
    /// Updates the error marker colors without losing errors already marked.
    /// </summary>
    public void UpdateAppearance(AppearanceSettings appearance)
    {
        bool dark = EditorPalette.IsDarkColor(appearance.GetPalette().Background);
        // Both palettes use light red digits on a dark red background so that
        // the marker remains readable in the editor's imported themes.
        SolidColorBrush foreground = new SolidColorBrush(Color.FromRgb(255, 155, 161));
        SolidColorBrush background = new SolidColorBrush(dark
            ? Color.FromRgb(100, 24, 33) : Color.FromRgb(117, 26, 36));
        foreground.Freeze();
        background.Freeze();
        errorBrush = foreground;
        errorBackground = background;
        InvalidateVisual();
    }

    /// <summary>
    /// Marks a valid source line once. Returns false when it is invalid or already marked.
    /// </summary>
    public bool MarkError(int line)
    {
        if (line < 1 || line > source.LineCount)
            return false;

        foreach (TextAnchor anchor in errors)
            if (!anchor.IsDeleted && anchor.Line == line)
                return false;

        // Follow the reported code as lines are inserted or deleted above it.
        TextAnchor error = source.CreateAnchor(source.GetLineByNumber(line).Offset);
        error.MovementType = AnchorMovementType.AfterInsertion;
        error.SurviveDeletion = true;
        errors.Add(error);
        InvalidateVisual();
        return true;
    }

    /// <summary>
    /// Removes the previous build's error markers.
    /// </summary>
    public void ClearErrors()
    {
        errors.Clear();
        InvalidateVisual();
    }

    private Typeface BoldTypeface()
    {
        return new Typeface(typeface.FontFamily, typeface.Style, FontWeights.Bold, typeface.Stretch);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Size nativeSize = base.MeasureOverride(availableSize);
        // Reserve the bold digit width even before an error arrives to avoid
        // shifting the editor horizontally when markers appear or disappear.
        FormattedText boldDigits = new FormattedText(new string('9', maxLineNumberLength),
            CultureInfo.CurrentCulture, FlowDirection.LeftToRight, BoldTypeface(), emSize,
            errorBrush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        return new Size(System.Math.Max(nativeSize.Width, boldDigits.Width) + NumberPadding * 2,
            nativeSize.Height);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        TextView view = TextView;
        if (view == null || !view.VisualLinesValid || typeface == null || emSize <= 0)
            return;

        HashSet<int> errorLines = new HashSet<int>();
        foreach (TextAnchor anchor in errors)
            if (!anchor.IsDeleted)
                errorLines.Add(anchor.Line);

        Brush normal = (Brush)GetValue(Control.ForegroundProperty);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Typeface bold = BoldTypeface();

        foreach (VisualLine line in view.VisualLines)
        {
            int number = line.FirstDocumentLine.LineNumber;
            bool hasError = errorLines.Contains(number);
            if (hasError)
            {
                double rowTop = line.VisualTop - view.VerticalOffset;
                drawingContext.DrawRectangle(errorBackground, null,
                    new Rect(0, rowTop, RenderSize.Width, line.Height));
            }

            FormattedText text = new FormattedText(number.ToString(CultureInfo.CurrentCulture),
                CultureInfo.CurrentCulture, FlowDirection.LeftToRight, hasError ? bold : typeface,
                emSize, hasError ? errorBrush : normal, dpi);
            double top = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.TextTop);
            drawingContext.DrawText(text, new Point(RenderSize.Width - NumberPadding - text.Width,
                top - view.VerticalOffset));
        }
    }
}

using System.Collections.Generic;
using System.Windows;

namespace SPlusWorkbench;

/// <summary>
/// Displays a read-only preview of the proposed edits. The source is not changed by this dialog.
/// </summary>
public partial class CodeCleanupPreviewWindow : Window
{
    internal sealed class PreviewRow
    {
        public string Heading { get; }
        public string Before { get; }
        public string After { get; }

        public PreviewRow(string heading, string before, string after)
        {
            Heading = heading;
            Before = VisibleWhitespace(before);
            After = VisibleWhitespace(after);
        }

        private static string VisibleWhitespace(string text)
        {
            if (text.Length == 0)
                return "(empty)";

            // Display the whitespace itself instead of leaving invisible
            // differences between the original and proposed source lines.
            return text.Replace(" ", "\u00B7").Replace("\t", "\u2192");
        }
    }

    internal CodeCleanupPreviewWindow(IReadOnlyList<PreviewRow> rows, bool correctSyntax, int editCount)
    {
        InitializeComponent();
        SummaryText.Text = (correctSyntax ? "Formatting and light syntax correction" : "Formatting only") +
            ": " + editCount + " proposed changes on " + rows.Count + " lines.";
        ChangesList.ItemsSource = rows;
    }

    private void ApplyClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}

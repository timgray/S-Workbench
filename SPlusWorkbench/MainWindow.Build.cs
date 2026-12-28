using System;
using System.IO;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SPlusWorkbench;

// Compiler lifecycle, output handling, source diagnostics and the build pane.
public partial class MainWindow
{
    private async Task BuildAsync(bool rebuild)
    {
        if (building)
            return;

        DocumentTab? document = ActiveDocument;
        if (document == null)
            return;

        if (!File.Exists(settings.CompilerPath))
        {
            MessageBox.Show(this,
                "Browse to SPlusCC.exe in your Crestron installation.", "Compiler not configured");
            ShowSettings();
            if (!File.Exists(settings.CompilerPath))
                return;
        }

        if (!SaveDocument(document))
            return;

        if (!Path.GetExtension(document.File.Path!).Equals(".usp", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "Compile a .usp module that includes this library.");
            return;
        }

        string target = (string)((ComboBoxItem)TargetBox.SelectedItem).Tag;
        settings.Target = target;
        TrySaveSettings();

        // Keep this tab open and read-only until the compiler stops reading its source.
        building = true;
        BuildButton.IsEnabled = false;
        RebuildButton.IsEnabled = false;
        document.Editor.IsReadOnly = true;
        OutputList.Items.Clear();
        foreach (DocumentTab openDocument in openDocuments)
            openDocument.ErrorMargin.ClearErrors();

        OutputSummary.Text = "Building...";
        if (settings.AutoOpenBuildOutput && settings.BuildOutputCollapsed)
        {
            settings.BuildOutputCollapsed = false;
            ApplyOutputLayout();
        }

        BuildProgress.Visibility = Visibility.Visible;
        BuildProgress.IsIndeterminate = true;
        StatusText.Text = "Compiling " + Path.GetFileName(document.File.Path);
        AddOutput((rebuild ? "Rebuild " : "Build ") + document.File.Path + " [ " + target + " ]", null);

        bool reportedError = false;
        int markedLines = 0;

        try
        {
            int code = await CompilerService.BuildAsync(settings.CompilerPath, document.File.Path!, target,
                rebuild, ReceiveCompilerOutput);

            // SPlusCC compiles the module but does not produce the editor's
            // SIMPL# API browser files. Generate those with the installed
            // Crestron header utility after a successful compile.
            bool apiSuccess = true;
            if (code == 0 && !reportedError)
            {
                try
                {
                    string source = document.Editor.Text;
                    if (LibraryApiFiles.ReferencedNames(source).Count > 0)
                    {
                        OutputSummary.Text = "Generating library APIs...";
                        apiSuccess = await LibraryApiGenerator.GenerateAsync(settings.CompilerPath,
                            document.File.Path!, source, rebuild,
                            ReceiveApiOutput);
                    }
                }
                catch (Exception ex)
                {
                    CrashLog.Error("Generate library APIs", ex);
                    apiSuccess = false;
                    AddOutput("API warning: " + ex.Message, null);
                }
            }

            bool buildSucceeded = code == 0 && !reportedError;
            string result;
            string summary;
            if (buildSucceeded)
            {
                result = "Compiler finished (exit code 0). Review output for diagnostics.";
                summary = "Build finished";
            }
            else
            {
                result = "Compiler reported an error or returned a nonzero exit code (" + code + ").";
                summary = "Build failed";
            }

            if (!apiSuccess)
            {
                result += " Some library APIs could not be generated.";
                summary = "Build finished (API warning)";
            }

            AddOutput(result, null);
            StatusText.Text = result;
            if (markedLines > 0)
                summary += " (" + markedLines + (markedLines == 1 ? " error line)" : " error lines)");
            OutputSummary.Text = summary;
        }
        catch (Exception ex)
        {
            CrashLog.Error("Run compiler", ex);
            AddOutput("Unable to run compiler: " + ex.Message, null);
            StatusText.Text = "Build failed.";
            OutputSummary.Text = "Build failed";
        }
        finally
        {
            BuildProgress.IsIndeterminate = false;
            BuildProgress.Visibility = Visibility.Collapsed;
            document.Editor.IsReadOnly = false;
            BuildButton.IsEnabled = true;
            RebuildButton.IsEnabled = true;
            building = false;
        }

        // Process output arrives on worker threads. WPF controls and the
        // document list belong to the UI thread, so wait for it to process
        // each line before the compiler reports that the build is done.
        void ReceiveCompilerOutput(string line)
        {
            Dispatcher.Invoke(UpdateCompilerLine);

            void UpdateCompilerLine()
            {
                if (CompilerService.IsError(line))
                    reportedError = true;

                int lineNumber = CompilerService.GetLineNumber(line);
                DocumentTab? diagnosticDocument = null;
                if (lineNumber > 0)
                    diagnosticDocument = FindDiagnosticDocument(line, document);

                if (diagnosticDocument != null && CompilerService.IsErrorDiagnostic(line) &&
                    diagnosticDocument.ErrorMargin.MarkError(lineNumber))
                {
                    markedLines++;
                    OutputSummary.Text = "Building... (" + markedLines +
                        (markedLines == 1 ? " error line)" : " error lines)");
                }
                AddOutput(line, diagnosticDocument);
            }
        }

        void ReceiveApiOutput(string line)
        {
            // Header generation warnings are not compiler errors, so keep
            // them in the log without marking source line numbers.
            Dispatcher.Invoke(UpdateApiLine);

            void UpdateApiLine()
            {
                AddOutput(line, null);
            }
        }
    }

    private void AddOutput(string text, DocumentTab? document)
    {
        OutputEntry entry = new OutputEntry(text, document);
        OutputList.Items.Add(entry);
        if (!settings.BuildOutputCollapsed)
            OutputList.ScrollIntoView(entry);
    }

    // Compiler messages without a filename refer to the module being built.
    // An explicit filename must match an open document, not the active tab.
    private DocumentTab? FindDiagnosticDocument(string message, DocumentTab buildDocument)
    {
        if (!CompilerService.MentionsSourceFile(message))
            return buildDocument;

        foreach (DocumentTab document in openDocuments)
        {
            if (document.File.Path != null &&
                message.Contains(document.File.Path, StringComparison.OrdinalIgnoreCase))
                return document;
        }

        // An unmatched absolute path refers to a different (possibly unopened) file.
        if (Regex.IsMatch(message, @"(?:[A-Za-z]:[\\/]|\\\\)[^""\r\n]*\.(?:usp|usl)\b",
            RegexOptions.IgnoreCase))
            return null;

        DocumentTab? match = null;
        foreach (DocumentTab document in openDocuments)
        {
            if (document.File.Path == null)
                continue;

            string fileName = Path.GetFileName(document.File.Path);
            if (!Regex.IsMatch(message, @"(?<![\w.-])" + Regex.Escape(fileName) + @"(?![\w.-])",
                RegexOptions.IgnoreCase))
                continue;

            // Do not guess if two tabs have the same filename.
            if (match != null)
                return null;
            match = document;
        }
        return match;
    }

    private void RememberOutputHeight()
    {
        if (!settings.BuildOutputCollapsed && OutputRow.ActualHeight >= MinimumOutputHeight)
            settings.BuildOutputHeight = Math.Clamp(OutputRow.ActualHeight, MinimumOutputHeight, MaximumOutputHeight);
    }

    private void ApplyOutputLayout()
    {
        bool collapsed = settings.BuildOutputCollapsed;
        OutputRow.MinHeight = collapsed ? 0 : MinimumOutputHeight;
        // Leave enough room for the source editor above the output pane.
        double availableHeight = DefaultOutputHeight;
        if (EditorLayout.ActualHeight > 0)
            availableHeight = EditorLayout.ActualHeight - MinimumSourceHeight - OutputSplitterHeight;
        double outputHeight = Math.Min(settings.BuildOutputHeight, Math.Max(MinimumOutputHeight, availableHeight));
        OutputRow.Height = collapsed ? GridLength.Auto : new GridLength(outputHeight);
        OutputSplitterRow.Height = new GridLength(collapsed ? 0 : OutputSplitterHeight);
        OutputSplitter.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        OutputList.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        ClearOutputButton.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        OutputChevron.RenderTransform = new RotateTransform(collapsed ? 180 : 0, 4, 2);
        OutputToggle.ToolTip = collapsed ? "Show build output" : "Hide build output";

        if (!collapsed && OutputList.Items.Count > 0)
            OutputList.ScrollIntoView(OutputList.Items[OutputList.Items.Count - 1]);
    }

    private void ToggleOutputClick(object sender, RoutedEventArgs e)
    {
        RememberOutputHeight();
        settings.BuildOutputCollapsed = !settings.BuildOutputCollapsed;
        ApplyOutputLayout();
        TrySaveSettings();
    }

    private async void BuildClick(object sender, RoutedEventArgs e)
    {
        await BuildAsync(false);
    }

    private async void RebuildClick(object sender, RoutedEventArgs e)
    {
        await BuildAsync(true);
    }

    private void ClearOutputClick(object sender, RoutedEventArgs e) { if (!building) OutputList.Items.Clear(); }

    private void OutputDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (OutputList.SelectedItem is OutputEntry entry && entry.Document != null &&
            openDocuments.Contains(entry.Document))
        {
            int line = CompilerService.GetLineNumber(entry.Text);
            if (line > 0)
                NavigateToLine(entry.Document, line);
        }
    }

    private sealed class OutputEntry
    {
        public string Text { get; }
        public DocumentTab? Document { get; }

        public OutputEntry(string text, DocumentTab? document)
        {
            Text = text;
            Document = document;
        }

        public override string ToString()
        {
            return Text;
        }
    }
}

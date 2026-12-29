using System;
using System.IO;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Media;

namespace SPlusWorkbench;

// Compiler lifecycle, output handling, source diagnostics and the build pane.
public partial class MainWindow
{
    private async Task BuildAsync(bool rebuild)
    {
        if (building)
            return;

        // A previous successful build must never close the next build's output.
        outputCollapseTimer.Stop();
        DocumentTab? document = ActiveDocument;
        if (document == null)
            return;

        if (!File.Exists(settings.CompilerPath))
        {
            MessageBox.Show(this,
                "Browse to SPlusCC.exe in your Crestron installation.", "Compiler not configured");
            ShowSettings(showInstallation: true);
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

        CompileTargets targets = document.Targets;
        if (!CompilerTargets.IsValid(targets))
        {
            StatusText.Text = "Select at least one compile target.";
            return;
        }

        // Keep this tab open and read-only until the compiler stops reading its source.
        building = true;
        TargetButton.IsChecked = false;
        RefreshTargetSelection();
        BuildButton.IsEnabled = false;
        RebuildButton.IsEnabled = false;
        document.Editor.IsReadOnly = true;
        OutputList.Items.Clear();
        foreach (DocumentTab openDocument in openDocuments)
            openDocument.ErrorMargin.ClearErrors();

        SetOutputSummary("Building...", "WorkbenchText");
        OutputErrorCount.Text = "";
        OutputWarningCount.Text = "";
        OutputApiWarnings.Text = "";
        if (settings.AutoOpenBuildOutput && settings.BuildOutputCollapsed)
        {
            settings.BuildOutputCollapsed = false;
            ApplyOutputLayout();
        }

        BuildProgress.Visibility = Visibility.Visible;
        BuildProgress.IsIndeterminate = true;
        StatusText.Text = "Compiling " + Path.GetFileName(document.File.Path);
        AddOutput((rebuild ? "Rebuild " : "Build ") + document.File.Path + " [ " + CompilerTargets.Describe(targets) + " ]", null);

        bool safeToCollapse = false;
        CompilerDiagnosticCounts diagnostics = new CompilerDiagnosticCounts(targets);
        int apiWarnings = 0;

        try
        {
            int code = await CompilerService.BuildAsync(settings.CompilerPath, document.File.Path!, targets,
                rebuild, ReceiveCompilerOutput);

            // SPlusCC compiles the module but does not produce the editor's
            // SIMPL# API browser files. Generate those with the installed
            // Crestron header utility after a successful compile.
            bool apiSuccess = true;
            if (code == 0 && !diagnostics.HasErrors)
            {
                try
                {
                    string source = document.Editor.Text;
                    if (LibraryApiFiles.ReferencedNames(source).Count > 0)
                    {
                        SetOutputSummary("Generating library APIs...", "WorkbenchText");
                        apiSuccess = await LibraryApiGenerator.GenerateAsync(settings.CompilerPath,
                            document.File.Path!, source, rebuild,
                            ReceiveApiOutput);
                    }
                }
                catch (Exception ex)
                {
                    apiSuccess = false;
                    apiWarnings++;
                    AddOutput("API warning: " + ex.Message, null);
                }
            }

            bool buildSucceeded = code == 0 && !diagnostics.HasErrors;
            ShowBuildResult(buildSucceeded, diagnostics, apiSuccess, apiWarnings, code);
            AddTargetResults(diagnostics, code);
            string result = buildSucceeded
                ? "Compiler finished (exit code 0)."
                : "Build failed (exit code " + code + ").";

            if (buildSucceeded || diagnostics.Errors > 0 || diagnostics.Warnings > 0 ||
                diagnostics.ErrorCountIncomplete || diagnostics.WarningCountIncomplete)
                result += " " + FormatDiagnosticCount(diagnostics.Errors, "error", diagnostics.ErrorCountIncomplete) +
                    ", " + FormatDiagnosticCount(diagnostics.Warnings, "warning", diagnostics.WarningCountIncomplete) + ".";

            if (!apiSuccess)
                result += " Some library APIs could not be generated.";
            AddOutput(result, null);
            StatusText.Text = result;
            // Keep the pane available after errors, nonzero exit codes or a
            // failure to generate a referenced library's API file.
            safeToCollapse = buildSucceeded && apiSuccess;
        }
        catch (Exception ex)
        {
            AddOutput("Unable to run compiler: " + ex.Message, null);
            StatusText.Text = "Build failed.";
            ShowBuildResult(false, diagnostics, true, apiWarnings, null);
            AddTargetResults(diagnostics, null);
        }
        finally
        {
            BuildProgress.IsIndeterminate = false;
            BuildProgress.Visibility = Visibility.Collapsed;
            document.Editor.IsReadOnly = false;
            BuildButton.IsEnabled = true;
            RebuildButton.IsEnabled = true;
            building = false;
            RefreshTargetSelection();
            if (safeToCollapse)
                ScheduleOutputCollapse();
        }

        // Process output arrives on worker threads. WPF controls and the
        // document list belong to the UI thread, so wait for it to process
        // each line before the compiler reports that the build is done.
        void ReceiveCompilerOutput(string line)
        {
            Dispatcher.Invoke(UpdateCompilerLine);

            void UpdateCompilerLine()
            {
                diagnostics.AddLine(line);
                UpdateOutputCounts(diagnostics);

                int lineNumber = CompilerService.GetLineNumber(line);
                DocumentTab? diagnosticDocument = null;
                if (lineNumber > 0)
                    diagnosticDocument = FindDiagnosticDocument(line, document);

                if (diagnosticDocument != null && CompilerService.IsErrorDiagnostic(line))
                    diagnosticDocument.ErrorMargin.MarkError(lineNumber);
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
                if (line.StartsWith("API warning:", StringComparison.OrdinalIgnoreCase))
                {
                    apiWarnings++;
                    OutputApiWarnings.Text = "   " + FormatCount(apiWarnings, "API warning");
                }
                AddOutput(line, null);
            }
        }
    }

    private void SetOutputSummary(string text, string brushResource)
    {
        OutputSummary.Text = text;
        OutputSummary.SetResourceReference(TextElement.ForegroundProperty, brushResource);
    }

    private static string FormatCount(int count, string label)
    {
        return count + " " + label + (count == 1 ? "" : "s");
    }

    private static string FormatDiagnosticCount(int count, string label, bool incomplete)
    {
        if (!incomplete)
            return FormatCount(count, label);
        if (count == 0)
            return char.ToUpperInvariant(label[0]) + label.Substring(1) + " count unavailable";
        return FormatCount(count, label) + " identified";
    }

    private void AddTargetResults(CompilerDiagnosticCounts diagnostics, int? exitCode)
    {
        if (!diagnostics.MultipleTargets)
            return;

        AddOutput("Target results (shared diagnostics count once in the build summary):", null);
        foreach (string line in diagnostics.DescribeTargets(exitCode))
            AddOutput("  " + line, null);
        if (diagnostics.ErrorCountIncomplete || diagnostics.WarningCountIncomplete)
            AddOutput("Some compiler totals could not be matched to individual messages. Unique counts may be incomplete.", null);
    }

    private void UpdateOutputCounts(CompilerDiagnosticCounts diagnostics)
    {
        OutputErrorCount.Text = diagnostics.Errors > 0 || diagnostics.ErrorCountIncomplete
            ? "   " + FormatDiagnosticCount(diagnostics.Errors, "error", diagnostics.ErrorCountIncomplete) : "";
        OutputWarningCount.Text = diagnostics.Warnings > 0 || diagnostics.WarningCountIncomplete
            ? "   " + FormatDiagnosticCount(diagnostics.Warnings, "warning", diagnostics.WarningCountIncomplete) : "";
    }

    private void ShowBuildResult(bool succeeded, CompilerDiagnosticCounts diagnostics,
        bool apiSuccess, int apiWarnings, int? exitCode)
    {
        UpdateOutputCounts(diagnostics);
        OutputApiWarnings.Text = apiWarnings > 0
            ? "   " + FormatCount(apiWarnings, "API warning")
            : (apiSuccess ? "" : "   API warning");

        if (succeeded && diagnostics.Errors == 0 && diagnostics.Warnings == 0 &&
            !diagnostics.ErrorCountIncomplete && !diagnostics.WarningCountIncomplete && apiSuccess && apiWarnings == 0)
        {
            SetOutputSummary("Success (0 errors, 0 warnings)", "WorkbenchBuildSuccess");
        }
        else if (!succeeded)
        {
            // A failed process does not necessarily print an error count.
            // Report the failure explicitly rather than inventing a count.
            string text = diagnostics.Errors == 0 && exitCode.HasValue
                ? "Build failed (exit " + exitCode.Value + ")" : "Build failed";
            SetOutputSummary(text, "WorkbenchBuildError");
            if (diagnostics.Errors == 0)
                OutputErrorCount.Text = "   Error count unavailable";
        }
        else
        {
            SetOutputSummary("Build finished", "WorkbenchText");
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

    private void SetOutputCollapsed(bool collapsed)
    {
        // Any manual toggle cancels a previously scheduled collapse.
        outputCollapseTimer.Stop();
        if (settings.BuildOutputCollapsed == collapsed)
            return;

        RememberOutputHeight();
        settings.BuildOutputCollapsed = collapsed;
        ApplyOutputLayout();
        TrySaveSettings();
    }

    private void ScheduleOutputCollapse()
    {
        outputCollapseTimer.Stop();
        if (!settings.AutoCollapseBuildOutput || settings.BuildOutputCollapsed || closing)
            return;

        if (settings.BuildOutputCollapseSeconds == 0)
        {
            SetOutputCollapsed(true);
            return;
        }

        outputCollapseTimer.Interval = TimeSpan.FromSeconds(settings.BuildOutputCollapseSeconds);
        outputCollapseTimer.Start();
    }

    private void OutputCollapseTimerTick(object? sender, EventArgs e)
    {
        outputCollapseTimer.Stop();
        if (!building && !closing && IsEnabled && settings.AutoCollapseBuildOutput)
            SetOutputCollapsed(true);
    }

    private void OutputInteraction(object sender, MouseEventArgs e)
    {
        // If the programmer is reading or resizing the output, leave it open.
        outputCollapseTimer.Stop();
    }

    private void ToggleOutputClick(object sender, RoutedEventArgs e)
    {
        SetOutputCollapsed(!settings.BuildOutputCollapsed);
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

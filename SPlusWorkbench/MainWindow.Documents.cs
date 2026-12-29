using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Highlighting;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace SPlusWorkbench;

// Source tabs, file open/save, templates, navigation and editing commands.
public partial class MainWindow
{
    private bool BracketCompletionEnabled()
    {
        return settings.AutoCloseBrackets;
    }

    private void NewDocument()
    {
        AddDocument(new SourceFile(), "Untitled " + nextUntitled++);
    }

    private void OpenStartupDocument()
    {
        if (settings.StartupMode == StartupDocumentMode.None)
            return;

        if (settings.StartupMode == StartupDocumentMode.Template)
        {
            try
            {
                string name = settings.StartupTemplateName;
                if (string.IsNullOrWhiteSpace(name) || name != Path.GetFileName(name) ||
                    name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    !Path.GetExtension(name).Equals(".tpl", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("No valid startup template selected.");

                SourceFile template = SourceFile.ReadTemplate(Path.Combine(settings.TemplateFolder, name));
                AddDocument(template, Path.GetFileNameWithoutExtension(name), fromTemplate: true);
                StatusText.Text = "New module from template: " + name;
                return;
            }
            catch (Exception ex)
            {
                NewDocument();
                StatusText.Text = "Startup template unavailable. Opened a blank module. " + ex.Message;
                return;
            }
        }

        NewDocument();
    }

    private void OpenDocument(string path)
    {
        try
        {
            string fullPath = Path.GetFullPath(path);
            foreach (DocumentTab document in openDocuments)
            {
                if (string.Equals(document.File.Path, fullPath, StringComparison.OrdinalIgnoreCase))
                {
                    Documents.SelectedItem = document.Tab;
                    document.Editor.Focus();
                    StatusText.Text = fullPath;
                    RememberRecentlyOpened(fullPath);
                    return;
                }
            }

            string extension = Path.GetExtension(fullPath).ToLowerInvariant();
            if (extension != ".usp" && extension != ".usl")
            {
                MessageBox.Show(this, "Open a SIMPL+ module (.usp) or library (.usl).");
                return;
            }

            SourceFile source = SourceFile.Read(fullPath);
            AddDocument(source, Path.GetFileName(fullPath));
            StatusText.Text = fullPath;
            RememberRecentlyOpened(fullPath);
        }
        catch (Exception ex)
        {
            ShowError("Could not open file", ex);
        }
    }

    private void AddDocument(SourceFile file, string title, bool fromTemplate = false)
    {
        TextDocument textDocument = new TextDocument(file.Text);

        // Validate the highlights before the editor attempts to render them.
        // If an input exposes a problem with the syntax rules, the file is still editable.
        IHighlightingDefinition? documentSyntax = syntax;
        if (documentSyntax != null)
        {
            try
            {
                using DocumentHighlighter highlighter = new DocumentHighlighter(textDocument, documentSyntax);
                for (int line = 1; line <= textDocument.LineCount; line++)
                    highlighter.HighlightLine(line);
            }
            catch (Exception ex)
            {
                ShowError("Could not highlight " + title + ". Using plain text", ex);
                documentSyntax = null;
            }
        }

        TextEditor editor = new TextEditor
        {
            ShowLineNumbers = true,
            Document = textDocument,
            SyntaxHighlighting = documentSyntax,
            Padding = new Thickness(6),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        AppearanceTheme.ApplyEditor(editor, settings.Appearance);
        ErrorLineNumberMargin errorMargin = ErrorLineNumberMargin.Install(editor, settings.Appearance);
        BracketEditing brackets = new BracketEditing(editor, settings.Appearance,
            BracketCompletionEnabled, documentSyntax != null);
        editor.Options.ConvertTabsToSpaces = true;
        editor.Options.IndentationSize = settings.TabSize;
        IndentationGuideRenderer indentationGuides = new IndentationGuideRenderer(editor, settings.ShowIndentationGuides, settings.Appearance);
        editor.Options.EnableHyperlinks = false;
        editor.Options.EnableEmailHyperlinks = false;

        TabItem tab = new TabItem { Content = editor };
        TextBlock caption = new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center };
        Button close = new Button
        {
            Content = "x", Padding = new Thickness(5, 0, 5, 0), MinHeight = 20,
            Margin = new Thickness(8, 0, 0, 0), ToolTip = "Close tab"
        };
        StackPanel header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(caption);
        header.Children.Add(close);
        tab.Header = header;

        DocumentTab document = new DocumentTab(file, editor, tab, caption, title, errorMargin, brackets, indentationGuides)
        {
            Targets = CompilerTargets.ForModule(file.Path, settings.DefaultTargets)
        };
        if (fromTemplate)
        {
            // A template is a new unsaved file even before the user edits it.
            document.SavedText = "";
            document.Dirty = true;
        }
        tab.Tag = document;
        InstallEditorContextMenu(document);
        close.Click += CloseThisDocument;
        editor.TextChanged += DocumentTextChanged;
        editor.TextArea.Caret.PositionChanged += DocumentCaretMoved;

        // These handlers belong to this particular tab, even if the user
        // switches documents while WPF is processing the event.
        void CloseThisDocument(object sender, RoutedEventArgs e)
        {
            CloseDocument(document);
        }

        void DocumentTextChanged(object? sender, EventArgs e)
        {
            document.ErrorMargin.InvalidateVisual();
            document.Dirty = document.Editor.Text != document.SavedText;
            UpdateCaption(document);
        }

        void DocumentCaretMoved(object? sender, EventArgs e)
        {
            UpdatePosition();
        }

        openDocuments.Add(document);
        try
        {
            Documents.Items.Add(tab);
            Documents.SelectedItem = tab;
            UpdateCaption(document);
            // Do not force editor focus while the file dialog or window is still closing.
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(FocusNewEditor));
        }
        catch
        {
            openDocuments.Remove(document);
            Documents.Items.Remove(tab);
            throw;
        }

        void FocusNewEditor()
        {
            if (ActiveDocument == document)
                editor.Focus();
        }
    }

    private void UpdateCaption(DocumentTab document)
    {
        string title = document.File.Path == null ? document.UntitledName : Path.GetFileName(document.File.Path);
        document.Caption.Text = title + (document.Dirty ? " *" : "");
        // The tooltip belongs to the filename, not the entire tab. A tooltip
        // on the TabItem can also appear over its editor content.
        document.Caption.ToolTip = document.File.Path ?? title;
        if (ActiveDocument == document)
            Title = document.Caption.Text + " | Tims S+ WorkBench";
    }

    private void UpdatePosition()
    {
        if (PositionText == null || Documents == null)
            return;

        DocumentTab? document = ActiveDocument;
        if (document == null)
            PositionText.Text = "";
        else
            PositionText.Text = "Ln " + document.Editor.TextArea.Caret.Line +
                ", Col " + document.Editor.TextArea.Caret.Column;
    }

    private bool SaveDocument(DocumentTab document, bool saveAs = false)
    {
        string? path = document.File.Path;

        if (saveAs || path == null)
        {
            SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "SIMPL+ module (*.usp)|*.usp|SIMPL+ library (*.usl)|*.usl",
                DefaultExt = ".usp", AddExtension = true, OverwritePrompt = true,
                FileName = path == null ? document.UntitledName + ".usp" : Path.GetFileName(path)
            };
            if (path != null)
            {
                dialog.InitialDirectory = Path.GetDirectoryName(path);
                if (Path.GetExtension(path).Equals(".usl", StringComparison.OrdinalIgnoreCase))
                    dialog.FilterIndex = 2;
            }

            if (dialog.ShowDialog(this) != true)
                return false;
            path = dialog.FileName;
        }

        try
        {
            path = Path.GetFullPath(path);
            foreach (DocumentTab other in openDocuments)
            {
                if (other != document && string.Equals(other.File.Path, path, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(this, "That file is already open in another tab.");
                    return false;
                }
            }

            if (!saveAs && !document.Dirty && document.File.Path != null)
                return true;

            document.File.Save(path, document.Editor.Text);
            document.SavedText = document.Editor.Text;
            document.Dirty = false;
            UpdateCaption(document);
            RefreshTargetSelection();
            StatusText.Text = "Saved " + path;
            return true;
        }
        catch (Exception ex)
        {
            ShowError("Could not save file", ex);
            return false;
        }
    }

    private bool ConfirmClose(DocumentTab document)
    {
        if (!document.Dirty)
            return true;

        bool previousPause = autoSavePaused;
        autoSavePaused = true;
        try
        {
            MessageBoxResult answer = MessageBox.Show(this,
                "Save changes to " + document.Caption.Text.TrimEnd(' ', '*') + "?",
                "Unsaved changes", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

            if (answer == MessageBoxResult.Cancel)
                return false;
            if (answer == MessageBoxResult.Yes)
                return SaveDocument(document);
            return true;
        }
        finally
        {
            autoSavePaused = previousPause;
        }
    }

    private void CloseDocument(DocumentTab document)
    {
        if (building)
        {
            StatusText.Text = "Wait for the current build to finish before closing tabs.";
            return;
        }

        if (!ConfirmClose(document))
            return;

        openDocuments.Remove(document);
        Documents.Items.Remove(document.Tab);
        if (openDocuments.Count == 0)
        {
            if (settings.StartupMode == StartupDocumentMode.None)
            {
                Title = "Tims S+ WorkBench";
                StatusText.Text = "Ready";
            }
            else
                NewDocument();
        }
    }

    private void NavigateToLine(DocumentTab document, int line)
    {
        if (line < 1 || line > document.Editor.Document.LineCount)
        {
            StatusText.Text = "Line number is outside the document.";
            return;
        }

        Documents.SelectedItem = document.Tab;
        document.Editor.Select(document.Editor.Document.GetLineByNumber(line).Offset, 0);
        document.Editor.ScrollToLine(line);
        document.Editor.Focus();
    }

    private void ShowGoTo()
    {
        DocumentTab? document = ActiveDocument;
        if (document == null)
            return;

        Window dialog = new Window
        {
            Owner = this, Title = "Go to line", Width = 300, SizeToContent = SizeToContent.Height,
            Icon = Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize
        };
        StackPanel panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "Line number (1 - " + document.Editor.Document.LineCount + ")" });
        TextBox lineBox = new TextBox { Text = document.Editor.TextArea.Caret.Line.ToString(), Margin = new Thickness(0, 8, 0, 8) };
        panel.Children.Add(lineBox);
        Button go = new Button { Content = "Go", IsDefault = true };
        panel.Children.Add(go);
        go.Click += GoToRequested;

        void GoToRequested(object sender, RoutedEventArgs e)
        {
            if (int.TryParse(lineBox.Text, out int line) && line >= 1 && line <= document.Editor.Document.LineCount)
            {
                dialog.Close();
                NavigateToLine(document, line);
            }
            else
            {
                lineBox.SelectAll();
                lineBox.Focus();
            }
        }
        dialog.Content = panel;
        dialog.Loaded += SelectLineNumber;
        dialog.ShowDialog();

        void SelectLineNumber(object sender, RoutedEventArgs e)
        {
            lineBox.SelectAll();
            lineBox.Focus();
        }
    }

    private void NewClick(object sender, RoutedEventArgs e)
    {
        NewDocument();
    }

    private void NewFromTemplateClick(object sender, RoutedEventArgs e)
    {
        try
        {
            TemplateWindow window = new TemplateWindow(settings.TemplateFolder, settings.Appearance) { Owner = this };
            if (window.ShowDialog() == true && window.SelectedTemplate is SourceFile template)
            {
                AddDocument(template, window.TemplateName, fromTemplate: true);
                StatusText.Text = "New module from template: " + window.TemplateName;
            }
        }
        catch (Exception ex)
        {
            ShowError("Could not open template", ex);
        }
    }

    private void RememberRecentlyOpened(string path)
    {
        try
        {
            RecentFileHistory.Record(path);
        }
        catch (Exception ex)
        {
            // A failure to save history is not a failure to open the source.
            StatusText.Text = "File opened. Could not update recent files: " + ex.Message;
        }
    }

    private void FileMenuOpened(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, FileMenu))
            return;

        RecentFilesMenu.Items.Clear();
        foreach (string path in RecentFileHistory.Load())
        {
            // A TextBlock treats underscores literally rather than as menu access keys.
            MenuItem item = new MenuItem
            {
                Header = new TextBlock
                {
                    Text = Path.GetFileName(path) + "  (" + Path.GetDirectoryName(path) + ")",
                    MaxWidth = 650, TextTrimming = TextTrimming.CharacterEllipsis
                },
                ToolTip = path,
                Tag = path
            };
            item.Click += OpenRecentFileClick;
            RecentFilesMenu.Items.Add(item);
        }
        RecentFilesMenu.IsEnabled = RecentFilesMenu.Items.Count > 0;
    }

    private void OpenRecentFileClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && item.Tag is string path)
            OpenDocument(path);
    }

    private void OpenClick(object sender, RoutedEventArgs e)
    {
        try
        {
            // Use the classic dialog to avoid modern shell preview handlers
            // interfering with file selection on Windows 10.
            string[] files;
            using (Forms.OpenFileDialog dialog = new Forms.OpenFileDialog
            {
                Filter = "SIMPL+ files (*.usp;*.usl)|*.usp;*.usl",
                Multiselect = true,
                AutoUpgradeEnabled = false,
                CheckFileExists = true,
                RestoreDirectory = true
            })
            {
                if (dialog.ShowDialog() != Forms.DialogResult.OK)
                {
                    return;
                }
                files = dialog.FileNames;
            }

            foreach (string file in files)
                OpenDocument(file);
        }
        catch (Exception ex)
        {
            ShowError("Could not open file dialog", ex);
        }
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        if (ActiveDocument != null && !building)
            SaveDocument(ActiveDocument);
    }

    private void SaveAsClick(object sender, RoutedEventArgs e)
    {
        if (ActiveDocument != null && !building)
            SaveDocument(ActiveDocument, true);
    }

    private void CloseClick(object sender, RoutedEventArgs e)
    {
        if (ActiveDocument != null)
            CloseDocument(ActiveDocument);
    }

    private void FindClick(object sender, RoutedEventArgs e)
    {
        ShowFind();
    }

    private void FindReplaceClick(object sender, RoutedEventArgs e)
    {
        ShowFindReplace();
    }

    private void ShowFindReplace()
    {
        DocumentTab? document = ActiveDocument;
        if (document == null)
            return;

        if (building)
        {
            StatusText.Text = "Wait for the current build to finish before using Find and Replace.";
            return;
        }

        if (document.Editor.TextArea.Selection is RectangleSelection)
        {
            StatusText.Text = "Select a continuous block of code for Find and Replace.";
            return;
        }

        try
        {
            FindReplaceWindow window = new FindReplaceWindow(document.Editor, lastFindText, lastReplacementText)
            {
                Owner = this
            };
            // The editor is modal during replacement so the captured selection cannot shift.
            window.ShowDialog();
            lastFindText = window.FindText;
            lastReplacementText = window.ReplacementText;
            document.Editor.Focus();
        }
        catch (Exception ex)
        {
            ShowError("Could not open Find and Replace", ex);
        }
    }

    private void ShowFind()
    {
        if (ActiveDocument == null)
            return;
        try
        {
            ActiveDocument.OpenFind();
        }
        catch (Exception ex)
        {
            ShowError("Could not open search", ex);
        }
    }

    private void AddCategoryClick(object sender, RoutedEventArgs e)
    {
        DocumentTab? document = ActiveDocument;
        if (document == null || document.Editor.IsReadOnly || building)
            return;

        CategoryWindow picker = new CategoryWindow { Owner = this };
        if (picker.ShowDialog() != true || picker.Directive == null)
            return;

        TextEditor editor = document.Editor;
        DocumentLine line = editor.Document.GetLineByOffset(editor.CaretOffset);
        string lineText = editor.Document.GetText(line.Offset, line.Length);
        string newline = "\r\n";
        if (line.DelimiterLength > 0)
            newline = editor.Document.GetText(line.EndOffset, line.DelimiterLength);
        else if (editor.Document.LineCount > 1)
        {
            DocumentLine first = editor.Document.GetLineByNumber(1);
            if (first.DelimiterLength > 0)
                newline = editor.Document.GetText(first.EndOffset, first.DelimiterLength);
        }

        // Compiler directives occupy their own line. Insert at the caret's
        // current line without cutting existing source in the middle.
        int offset = line.Offset;
        string insertion = picker.Directive + newline;
        if (string.IsNullOrWhiteSpace(lineText))
        {
            // Fill an empty line rather than inserting an extra blank line.
            using (editor.Document.RunUpdate())
            {
                editor.Document.Replace(line.Offset, line.Length,
                    picker.Directive + (line.DelimiterLength == 0 ? newline : ""));
                editor.Select(offset + picker.Directive.Length, 0);
            }
        }
        else if (editor.CaretOffset == line.EndOffset)
        {
            offset = line.EndOffset;
            insertion = newline + picker.Directive + (line.DelimiterLength == 0 ? newline : "");
            editor.Document.Insert(offset, insertion);
            editor.Select(offset + insertion.Length, 0);
        }
        else
        {
            editor.Document.Insert(offset, insertion);
            editor.Select(offset + insertion.Length, 0);
        }

        editor.Focus();
        editor.TextArea.Caret.BringCaretToView();
    }

    private void GoToClick(object sender, RoutedEventArgs e)
    {
        ShowGoTo();
    }

    private void DocumentSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Documents == null || !ReferenceEquals(e.Source, Documents))
            return;

        if (ActiveDocument != null)
            UpdateCaption(ActiveDocument);
        RefreshTargetSelection();
        UpdatePosition();
    }
}

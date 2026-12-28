using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Search;

namespace SPlusWorkbench;

/// <summary>
/// Shared read-only API viewer used by both docked tabs and floating windows.
/// </summary>
public partial class ApiViewerControl : UserControl
{
    private readonly string path;
    private readonly TextEditor viewer;
    private SearchPanel? search;

    /// <summary>
    /// Creates a viewer for the selected generated API file.
    /// </summary>
    public ApiViewerControl(string path, AppearanceSettings appearance)
    {
        this.path = path;
        InitializeComponent();
        FilePathText.Text = path;
        FilePathText.ToolTip = path;

        viewer = new TextEditor
        {
            IsReadOnly = true,
            ShowLineNumbers = true,
            Padding = new Thickness(6),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        viewer.Options.EnableHyperlinks = false;
        viewer.Options.EnableEmailHyperlinks = false;
        EditorHost.Content = viewer;
        UpdateAppearance(appearance);
        ReloadFile();
    }

    /// <summary>
    /// Moves keyboard focus to the API text editor.
    /// </summary>
    public void FocusEditor()
    {
        viewer.Focus();
    }

    /// <summary>
    /// Applies the current editor font and color palette.
    /// </summary>
    public void UpdateAppearance(AppearanceSettings appearance)
    {
        AppearanceTheme.ApplyEditor(viewer, appearance);
    }

    /// <summary>
    /// Reloads the API from disk while retaining the last readable text if the file is unavailable.
    /// </summary>
    public void ReloadFile()
    {
        try
        {
            viewer.Text = SourceFile.Read(path).Text;
            ViewerStatus.Text = "Generated API (read only). Use Reload after recompiling.";
        }
        catch (Exception ex)
        {
            // Preserve the last readable version if the compiler temporarily
            // removes or locks the file. Do not block the editor with a dialog.
            ViewerStatus.Text = "Unable to reload API: " + ex.Message;
            CrashLog.Error("API viewer", ex);
        }
    }

    private void ReloadClick(object sender, RoutedEventArgs e)
    {
        ReloadFile();
    }

    /// <summary>
    /// Opens the API viewer's own find panel without changing the source document.
    /// </summary>
    public void ShowFind()
    {
        search ??= SearchPanel.Install(viewer.TextArea);
        search.Open();
        search.Reactivate();
    }

    private void FindClick(object sender, RoutedEventArgs e)
    {
        ShowFind();
    }

    private void ViewerKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            e.Handled = true;
            ShowFind();
        }
    }
}

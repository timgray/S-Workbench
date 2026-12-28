using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using ICSharpCode.AvalonEdit;

namespace SPlusWorkbench;

/// <summary>
/// Lists local templates and previews their contents without editing the originals.
/// </summary>
public partial class TemplateWindow : Window
{
    private readonly string folder;
    private readonly TextEditor preview;
    internal SourceFile? SelectedTemplate { get; private set; }
    public string TemplateName { get; private set; } = "";

    /// <summary>
    /// Creates the template picker using the configured folder and editor appearance.
    /// </summary>
    public TemplateWindow(string folder, AppearanceSettings appearance)
    {
        this.folder = folder;
        InitializeComponent();
        FolderText.Text = folder;
        FolderText.ToolTip = folder;
        preview = new TextEditor
        {
            IsReadOnly = true, ShowLineNumbers = true, Padding = new Thickness(6),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        preview.Options.EnableHyperlinks = false;
        preview.Options.EnableEmailHyperlinks = false;
        AppearanceTheme.ApplyEditor(preview, appearance);
        PreviewHost.Content = preview;
        RefreshTemplates();
    }

    private void RefreshTemplates()
    {
        SelectedTemplate = null;
        TemplateName = "";
        CreateButton.IsEnabled = false;
        preview.Text = "";
        Templates.ItemsSource = null;

        try
        {
            // First use creates the configured folder, but never overwrites templates.
            Directory.CreateDirectory(folder);
            List<FileInfo> files = new List<FileInfo>();
            foreach (FileInfo file in new DirectoryInfo(folder).EnumerateFiles())
            {
                if (file.Extension.Equals(".tpl", StringComparison.OrdinalIgnoreCase))
                    files.Add(file);
            }
            files.Sort(CompareTemplateNames);
            Templates.ItemsSource = files;
            if (files.Count == 0)
                TemplateStatus.Text = "No .tpl files found. Add templates to this folder, then click Refresh.";
            else
                Templates.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            CrashLog.Error("List templates", ex);
            TemplateStatus.Text = "Unable to list templates: " + ex.Message;
        }
    }

    private static int CompareTemplateNames(FileInfo first, FileInfo second)
    {
        return StringComparer.CurrentCultureIgnoreCase.Compare(first.Name, second.Name);
    }

    private void TemplateSelected(object sender, SelectionChangedEventArgs e)
    {
        if (preview == null || CreateButton == null)
            return;
        SelectedTemplate = null;
        TemplateName = "";
        CreateButton.IsEnabled = false;
        preview.Text = "";
        if (Templates.SelectedItem is not FileInfo file)
            return;

        try
        {
            SelectedTemplate = SourceFile.ReadTemplate(file.FullName);
            TemplateName = Path.GetFileNameWithoutExtension(file.Name);
            preview.Text = SelectedTemplate.Text;
            CreateButton.IsEnabled = true;
            TemplateStatus.Text = "Creates a new unsaved module. The template file is not changed.";
        }
        catch (Exception ex)
        {
            CrashLog.Error("Read template", ex);
            TemplateStatus.Text = "Unable to read template: " + ex.Message;
        }
    }

    private void OpenFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            CrashLog.Error("Open template folder", ex);
            TemplateStatus.Text = "Unable to open folder: " + ex.Message;
        }
    }

    private void RefreshClick(object sender, RoutedEventArgs e)
    {
        RefreshTemplates();
    }

    private void CreateClick(object sender, RoutedEventArgs e)
    {
        if (SelectedTemplate != null)
            DialogResult = true;
    }
}

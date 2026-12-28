using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace SPlusWorkbench;

/// <summary>
/// Edits application behavior and template location without changing settings until Save.
/// </summary>
public partial class PreferencesWindow : Window
{
    public bool CloseBrackets => CloseBracketsBox.IsChecked == true;
    public bool OpenBuildOutput => OpenOutputBox.IsChecked == true;
    public bool DockApis => DockApisBox.IsChecked == true;
    public bool AutoSaveEnabled => AutoSaveBox.IsChecked == true;
    public int AutoSaveMinutes { get; private set; }
    public string TemplateFolder { get; private set; } = "";

    /// <summary>
    /// Populates the dialog from the current Workbench preferences.
    /// </summary>
    public PreferencesWindow(WorkbenchSettings settings)
    {
        InitializeComponent();
        CloseBracketsBox.IsChecked = settings.AutoCloseBrackets;
        OpenOutputBox.IsChecked = settings.AutoOpenBuildOutput;
        DockApisBox.IsChecked = settings.DockLibraryApis;
        IntervalBox.SelectedIndex = 2;
        foreach (ComboBoxItem item in IntervalBox.Items)
            if (int.TryParse((string)item.Tag, out int minutes) && minutes == settings.AutoSaveIntervalMinutes)
                IntervalBox.SelectedItem = item;
        AutoSaveBox.IsChecked = settings.AutoSaveEnabled;
        IntervalBox.IsEnabled = AutoSaveEnabled;
        TemplateFolderBox.Text = settings.TemplateFolder;
    }

    private void AutoSaveChanged(object sender, RoutedEventArgs e)
    {
        if (IntervalBox != null)
            IntervalBox.IsEnabled = AutoSaveEnabled;
    }

    private void BrowseFolderClick(object sender, RoutedEventArgs e)
    {
        OpenFolderDialog dialog = new OpenFolderDialog { Title = "Select SIMPL+ template folder" };
        string current = TemplateFolderBox.Text.Trim();
        if (Directory.Exists(current))
            dialog.InitialDirectory = current;
        if (dialog.ShowDialog(this) == true)
            TemplateFolderBox.Text = dialog.FolderName;
    }

    private void ResetFolderClick(object sender, RoutedEventArgs e)
    {
        TemplateFolderBox.Text = WorkbenchSettings.DefaultTemplateFolder;
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        try
        {
            string folder = Environment.ExpandEnvironmentVariables(TemplateFolderBox.Text.Trim());
            if (!Path.IsPathFullyQualified(folder))
                throw new ArgumentException("Enter an absolute template folder path.");
            folder = Path.GetFullPath(folder);
            if (File.Exists(folder))
                throw new ArgumentException("The template location must be a folder, not a file.");
            TemplateFolder = folder;
            AutoSaveMinutes = 5;
            if (IntervalBox.SelectedItem is ComboBoxItem selected &&
                int.TryParse((string)selected.Tag, out int minutes))
                AutoSaveMinutes = minutes;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            ValidationText.Text = ex.Message;
        }
    }
}

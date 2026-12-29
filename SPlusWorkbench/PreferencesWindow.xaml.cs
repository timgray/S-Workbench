using System;
using System.Collections.Generic;
using System.Windows.Input;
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
    private readonly string originalCompiler;
    private readonly string originalHelp;

    public int TabSize { get; private set; }
    public CompileTargets DefaultTargets { get; private set; }
    public bool ShowIndentationGuides => IndentationGuidesBox.IsChecked == true;
    public bool CleanupCorrectSyntax => CleanupModeBox.SelectedIndex == 1;
    public string CompilerPath { get; private set; } = "";
    public string HelpPath { get; private set; } = "";

    public bool CloseBrackets => CloseBracketsBox.IsChecked == true;
    public bool OpenBuildOutput => OpenOutputBox.IsChecked == true;
    public bool AutoCollapseBuildOutput => AutoCollapseOutputBox.IsChecked == true;
    public int BuildOutputCollapseSeconds { get; private set; } = 3;
    public bool DockApis => DockApisBox.IsChecked == true;
    public bool AutoSaveEnabled => AutoSaveBox.IsChecked == true;
    public int AutoSaveMinutes { get; private set; }
    public string TemplateFolder { get; private set; } = "";
    public StartupDocumentMode StartupMode { get; private set; }
    public string StartupTemplateName { get; private set; } = "";

    /// <summary>
    /// Populates the dialog from the current Workbench preferences.
    /// </summary>
    public PreferencesWindow(WorkbenchSettings settings, bool showInstallation = false)
    {
        InitializeComponent();
        originalCompiler = settings.CompilerPath;
        originalHelp = settings.HelpPath;
        CompilerBox.Text = originalCompiler;
        HelpBox.Text = originalHelp;
        if (showInstallation)
            SettingsTabs.SelectedItem = InstallationTab;

        DefaultTarget2Box.IsChecked = settings.DefaultTargets.HasFlag(CompileTargets.Series2);
        DefaultTarget3Box.IsChecked = settings.DefaultTargets.HasFlag(CompileTargets.Series3);
        DefaultTarget4Box.IsChecked = settings.DefaultTargets.HasFlag(CompileTargets.Series4);
        TabSizeBox.SelectedIndex = Math.Clamp(settings.TabSize, 1, 8) - 1;
        IndentationGuidesBox.IsChecked = settings.ShowIndentationGuides;
        CleanupModeBox.SelectedIndex = settings.CleanupCorrectSyntax ? 1 : 0;
        CloseBracketsBox.IsChecked = settings.AutoCloseBrackets;
        OpenOutputBox.IsChecked = settings.AutoOpenBuildOutput;
        OutputCollapseSecondsBox.Text = settings.BuildOutputCollapseSeconds.ToString();
        AutoCollapseOutputBox.IsChecked = settings.AutoCollapseBuildOutput;
        OutputCollapseSecondsBox.IsEnabled = AutoCollapseBuildOutput;
        DockApisBox.IsChecked = settings.DockLibraryApis;
        IntervalBox.SelectedIndex = 2;
        foreach (ComboBoxItem item in IntervalBox.Items)
            if (int.TryParse((string)item.Tag, out int minutes) && minutes == settings.AutoSaveIntervalMinutes)
                IntervalBox.SelectedItem = item;
        AutoSaveBox.IsChecked = settings.AutoSaveEnabled;
        IntervalBox.IsEnabled = AutoSaveEnabled;
        TemplateFolderBox.Text = settings.TemplateFolder;
        StartupModeBox.SelectedIndex = (int)settings.StartupMode;
        RefreshStartupTemplates(settings.StartupTemplateName);
        UpdateStartupTemplateControls();
    }

    private void AutoCollapseOutputChanged(object sender, RoutedEventArgs e)
    {
        if (OutputCollapseSecondsBox != null)
            OutputCollapseSecondsBox.IsEnabled = AutoCollapseBuildOutput;
    }

    private void AutoSaveChanged(object sender, RoutedEventArgs e)
    {
        if (IntervalBox != null)
            IntervalBox.IsEnabled = AutoSaveEnabled;
    }

    private void StartupModeChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateStartupTemplateControls();
    }

    private void UpdateStartupTemplateControls()
    {
        if (StartupTemplateBox == null || RefreshTemplatesButton == null)
            return;

        bool useTemplate = StartupModeBox.SelectedIndex == (int)StartupDocumentMode.Template;
        StartupTemplateBox.IsEnabled = useTemplate;
        RefreshTemplatesButton.IsEnabled = useTemplate;
    }

    private void TemplateFolderChanged(object sender, KeyboardFocusChangedEventArgs e)
    {
        RefreshStartupTemplates();
    }

    private void RefreshTemplatesClick(object sender, RoutedEventArgs e)
    {
        RefreshStartupTemplates();
    }

    // Use only templates directly in the chosen folder, just like File > New.
    // Preserve a saved template name even when the file is temporarily missing.
    private void RefreshStartupTemplates(string? preferredName = null)
    {
        if (StartupTemplateBox == null || TemplateListStatus == null)
            return;

        if (preferredName == null && StartupTemplateBox.SelectedItem is ComboBoxItem previous)
            preferredName = previous.Tag as string;

        StartupTemplateBox.Items.Clear();
        List<string> names = new List<string>();
        string status = "";
        try
        {
            string folder = Environment.ExpandEnvironmentVariables(TemplateFolderBox.Text.Trim());
            if (Path.IsPathFullyQualified(folder) && Directory.Exists(folder))
            {
                foreach (string file in Directory.EnumerateFiles(folder))
                {
                    if (Path.GetExtension(file).Equals(".tpl", StringComparison.OrdinalIgnoreCase))
                        names.Add(Path.GetFileName(file));
                }
                names.Sort(StringComparer.CurrentCultureIgnoreCase);
            }
        }
        catch (Exception ex)
        {
            status = "Could not list templates: " + ex.Message;
        }

        foreach (string name in names)
        {
            ComboBoxItem item = new ComboBoxItem { Content = name, Tag = name };
            StartupTemplateBox.Items.Add(item);
            if (string.Equals(name, preferredName, StringComparison.OrdinalIgnoreCase))
                StartupTemplateBox.SelectedItem = item;
        }

        if (StartupTemplateBox.SelectedItem == null && !string.IsNullOrWhiteSpace(preferredName))
        {
            ComboBoxItem missing = new ComboBoxItem
            {
                Content = preferredName + " (not found)", Tag = preferredName
            };
            StartupTemplateBox.Items.Add(missing);
            StartupTemplateBox.SelectedItem = missing;
        }
        else if (StartupTemplateBox.SelectedItem == null && names.Count > 0)
            StartupTemplateBox.SelectedIndex = 0;

        TemplateListStatus.Text = status.Length > 0 ? status :
            names.Count == 0 ? "No .tpl files found in the template folder." : "";
    }

    private void BrowseFolderClick(object sender, RoutedEventArgs e)
    {
        OpenFolderDialog dialog = new OpenFolderDialog { Title = "Select SIMPL+ template folder" };
        string current = TemplateFolderBox.Text.Trim();
        if (Directory.Exists(current))
            dialog.InitialDirectory = current;
        if (dialog.ShowDialog(this) == true)
        {
            TemplateFolderBox.Text = dialog.FolderName;
            RefreshStartupTemplates();
        }
    }

    private void ResetFolderClick(object sender, RoutedEventArgs e)
    {
        TemplateFolderBox.Text = WorkbenchSettings.DefaultTemplateFolder;
        RefreshStartupTemplates();
    }

    private void BrowseCompiler(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new OpenFileDialog { Filter = "SIMPL+ compiler|SPlusCC.exe|Applications|*.exe" };
        if (dialog.ShowDialog(this) == true)
            CompilerBox.Text = dialog.FileName;
    }

    private void BrowseHelp(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new OpenFileDialog { Filter = "Windows help files|*.chm" };
        if (dialog.ShowDialog(this) == true)
            HelpBox.Text = dialog.FileName;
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
            string compiler = Environment.ExpandEnvironmentVariables(CompilerBox.Text.Trim());
            string help = Environment.ExpandEnvironmentVariables(HelpBox.Text.Trim());
            // An old path may no longer exist. Do not block unrelated preference changes,
            // but validate any new path before saving it.
            if (compiler != originalCompiler && compiler.Length != 0 &&
                (!File.Exists(compiler) || !Path.GetExtension(compiler).Equals(".exe", StringComparison.OrdinalIgnoreCase)))
            {
                SettingsTabs.SelectedItem = InstallationTab;
                throw new ArgumentException("Select an installed compiler EXE, or leave the field blank.");
            }
            if (help != originalHelp && help.Length != 0 &&
                (!File.Exists(help) || !Path.GetExtension(help).Equals(".chm", StringComparison.OrdinalIgnoreCase)))
            {
                SettingsTabs.SelectedItem = InstallationTab;
                throw new ArgumentException("Select an installed CHM file, or leave the field blank.");
            }

            if (!int.TryParse(OutputCollapseSecondsBox.Text.Trim(), out int collapseSeconds) ||
                collapseSeconds < 0 || collapseSeconds > 60)
            {
                if (AutoCollapseBuildOutput)
                {
                    SettingsTabs.SelectedIndex = 0;
                    throw new ArgumentException("Enter a build output collapse delay from 0 to 60 seconds.");
                }
                collapseSeconds = 3;
            }

            CompileTargets targets = CompileTargets.None;
            if (DefaultTarget2Box.IsChecked == true)
                targets |= CompileTargets.Series2;
            if (DefaultTarget3Box.IsChecked == true)
                targets |= CompileTargets.Series3;
            if (DefaultTarget4Box.IsChecked == true)
                targets |= CompileTargets.Series4;
            if (!CompilerTargets.IsValid(targets))
            {
                SettingsTabs.SelectedIndex = 0;
                throw new ArgumentException("Select at least one default compile target.");
            }
            DefaultTargets = targets;
            BuildOutputCollapseSeconds = collapseSeconds;
            CompilerPath = compiler;
            HelpPath = help;
            TabSize = TabSizeBox.SelectedIndex + 1;
            if (TabSize < 1 || TabSize > 8)
                TabSize = 4;
            TemplateFolder = folder;
            StartupMode = (StartupDocumentMode)StartupModeBox.SelectedIndex;
            StartupTemplateName = "";
            if (StartupTemplateBox.SelectedItem is ComboBoxItem template)
                StartupTemplateName = template.Tag as string ?? "";

            if (StartupMode == StartupDocumentMode.Template &&
                string.IsNullOrWhiteSpace(StartupTemplateName))
            {
                SettingsTabs.SelectedIndex = 1;
                throw new ArgumentException("Select a startup template, or choose another startup option.");
            }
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

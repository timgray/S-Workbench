using System;
using System.IO;
using System.Text.Json;

namespace SPlusWorkbench;

/// <summary>
/// Selects the document to create when no file was passed to WorkBench.
/// </summary>
public enum StartupDocumentMode
{
    None,
    Blank,
    Template
}

/// <summary>
/// Stores settings shared by the editor, compiler integration and utility windows.
/// </summary>
public sealed class WorkbenchSettings
{
    public string CompilerPath { get; set; } = "";
    public string HelpPath { get; set; } = "";
    public CompileTargets DefaultTargets { get; set; } = CompileTargets.Series4;
    public bool BuildOutputCollapsed { get; set; }
    public bool AutoOpenBuildOutput { get; set; } = true;
    public bool AutoCollapseBuildOutput { get; set; }
    public int BuildOutputCollapseSeconds { get; set; } = 3;
    public bool AutoCloseBrackets { get; set; } = true;
    public int TabSize { get; set; } = 4;
    public bool ShowIndentationGuides { get; set; } = true;
    public bool CleanupCorrectSyntax { get; set; }
    public bool AutoSaveEnabled { get; set; }
    public int AutoSaveIntervalMinutes { get; set; } = 5;
    public string TemplateFolder { get; set; } = DefaultTemplateFolder;
    public StartupDocumentMode StartupMode { get; set; } = StartupDocumentMode.Blank;
    public string StartupTemplateName { get; set; } = "";
    public static string DefaultTemplateFolder
    {
        get
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments,
                Environment.SpecialFolderOption.DoNotVerify);
            if (string.IsNullOrWhiteSpace(documents))
                documents = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents");
            return Path.Combine(documents, "Crestron", "S+Templates");
        }
    }

    public bool DockLibraryApis { get; set; }
    public bool LibraryApiPanelCollapsed { get; set; }
    public double LibraryApiPanelWidth { get; set; } = 420;
    public double BuildOutputHeight { get; set; } = 165;
    public AppearanceSettings Appearance { get; set; } = new AppearanceSettings();

    private static string SettingsFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SPlusWorkbench", "settings.json");

    /// <summary>
    /// Reads saved settings, validates values and locates missing Crestron paths.
    /// </summary>
    public static WorkbenchSettings Load()
    {
        WorkbenchSettings settings = new WorkbenchSettings();

        try
        {
            if (File.Exists(SettingsFile))
                settings = JsonSerializer.Deserialize<WorkbenchSettings>(
                    File.ReadAllText(SettingsFile)) ?? settings;
        }
        catch (IOException)
        {
            // Use defaults if the settings file cannot be read.
        }
        catch (UnauthorizedAccessException)
        {
            // The editor can still run without access to saved settings.
        }
        catch (JsonException)
        {
            // A bad settings file should not prevent the editor from starting.
        }

        if (!CompilerTargets.IsValid(settings.DefaultTargets))
            settings.DefaultTargets = CompileTargets.Series4;

        settings.Appearance ??= new AppearanceSettings();
        settings.Appearance.Normalize();
        if (!double.IsFinite(settings.BuildOutputHeight))
            settings.BuildOutputHeight = 165;
        settings.BuildOutputHeight = Math.Clamp(settings.BuildOutputHeight, 75, 600);

        if (!double.IsFinite(settings.LibraryApiPanelWidth))
            settings.LibraryApiPanelWidth = 420;
        settings.LibraryApiPanelWidth = Math.Clamp(settings.LibraryApiPanelWidth, 240, 900);

        if (settings.BuildOutputCollapseSeconds < 0 || settings.BuildOutputCollapseSeconds > 60)
            settings.BuildOutputCollapseSeconds = 3;

        if (settings.TabSize < 1 || settings.TabSize > 8)
            settings.TabSize = 4;

        if (settings.AutoSaveIntervalMinutes is not (1 or 2 or 5 or 10 or 15 or 30))
            settings.AutoSaveIntervalMinutes = 5;
        if (string.IsNullOrWhiteSpace(settings.TemplateFolder) || !Path.IsPathFullyQualified(settings.TemplateFolder))
            settings.TemplateFolder = DefaultTemplateFolder;

        if (!Enum.IsDefined(settings.StartupMode))
            settings.StartupMode = StartupDocumentMode.Blank;
        settings.StartupTemplateName ??= "";

        // Only fill missing paths. An explicitly configured location takes precedence.
        if (string.IsNullOrWhiteSpace(settings.CompilerPath))
            settings.CompilerPath = FindCompiler();

        if (string.IsNullOrWhiteSpace(settings.HelpPath))
            settings.HelpPath = FindHelp(settings.CompilerPath);

        return settings;
    }

    /// <summary>
    /// Writes current settings to the user's local application data folder.
    /// </summary>
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(this,
            new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string FindCompiler()
    {
        string[] roots =
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
        };

        foreach (string root in roots)
        {
            string path = Path.Combine(root, "Crestron", "Simpl", "SPlusCC.exe");
            if (File.Exists(path))
                return path;
        }

        return "";
    }

    private static string FindHelp(string compiler)
    {
        if (string.IsNullOrWhiteSpace(compiler))
            return "";

        string directory = Path.GetDirectoryName(compiler) ?? "";
        string[] candidates =
        {
            Path.Combine(directory, "Simpl+lr.chm"),
            Path.Combine(directory, "Help", "Simpl+lr.chm"),
            Path.Combine(directory, "SIMPL+LR.chm")
        };

        foreach (string candidate in candidates)
            if (File.Exists(candidate))
                return candidate;

        return "";
    }
}

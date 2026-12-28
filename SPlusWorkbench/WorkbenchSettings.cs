using System;
using System.IO;
using System.Text.Json;

namespace SPlusWorkbench;

/// <summary>
/// Stores settings shared by the editor, compiler integration and utility windows.
/// </summary>
public sealed class WorkbenchSettings
{
    public string CompilerPath { get; set; } = "";
    public string HelpPath { get; set; } = "";
    public string Target { get; set; } = "series4";
    public bool BuildOutputCollapsed { get; set; }
    public bool AutoOpenBuildOutput { get; set; } = true;
    public bool AutoCloseBrackets { get; set; } = true;
    public bool AutoSaveEnabled { get; set; }
    public int AutoSaveIntervalMinutes { get; set; } = 5;
    public string TemplateFolder { get; set; } = DefaultTemplateFolder;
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
        catch (IOException ex)
        {
            CrashLog.Error("Reading settings, using defaults", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            CrashLog.Error("Accessing settings, using defaults", ex);
        }
        catch (JsonException ex)
        {
            // A bad settings file should not prevent the editor from starting.
            CrashLog.Error("Invalid settings JSON, using defaults", ex);
        }

        settings.Appearance ??= new AppearanceSettings();
        settings.Appearance.Normalize();
        if (!double.IsFinite(settings.BuildOutputHeight))
            settings.BuildOutputHeight = 165;
        settings.BuildOutputHeight = Math.Clamp(settings.BuildOutputHeight, 75, 600);

        if (!double.IsFinite(settings.LibraryApiPanelWidth))
            settings.LibraryApiPanelWidth = 420;
        settings.LibraryApiPanelWidth = Math.Clamp(settings.LibraryApiPanelWidth, 240, 900);

        if (settings.AutoSaveIntervalMinutes is not (1 or 2 or 5 or 10 or 15 or 30))
            settings.AutoSaveIntervalMinutes = 5;
        if (string.IsNullOrWhiteSpace(settings.TemplateFolder) || !Path.IsPathFullyQualified(settings.TemplateFolder))
            settings.TemplateFolder = DefaultTemplateFolder;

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

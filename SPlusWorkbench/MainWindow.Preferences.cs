using System;
using System.Windows;
using System.Windows.Interop;
using ICSharpCode.AvalonEdit.Highlighting;
using System.Windows.Controls;

namespace SPlusWorkbench;

// Preferences, look and feel, settings persistence and autosave.
public partial class MainWindow
{
    private void PreferencesClick(object sender, RoutedEventArgs e)
    {
        PreferencesWindow window = new PreferencesWindow(settings) { Owner = this };
        if (window.ShowDialog() != true)
            return;

        settings.AutoCloseBrackets = window.CloseBrackets;
        settings.AutoOpenBuildOutput = window.OpenBuildOutput;
        settings.AutoSaveEnabled = window.AutoSaveEnabled;
        settings.AutoSaveIntervalMinutes = window.AutoSaveMinutes;
        settings.TemplateFolder = window.TemplateFolder;
        ConfigureAutoSave();
        SetApiDocked(window.DockApis);
        TrySaveSettings();
        StatusText.Text = "Preferences saved.";
    }

    private void ConfigureAutoSave()
    {
        autoSaveTimer.Stop();
        autoSaveTimer.Interval = TimeSpan.FromMinutes(settings.AutoSaveIntervalMinutes);
        if (settings.AutoSaveEnabled && !safeMode)
            autoSaveTimer.Start();
    }

    private void AutoSaveTick(object? sender, EventArgs e)
    {
        // A DispatcherTimer runs on the editor thread. Skip nested dialogs,
        // a build, and exit prompts; never compete with the Crestron compiler.
        if (building || closing || autoSavePaused || ComponentDispatcher.IsThreadModal || !IsEnabled)
            return;

        int saved = 0;
        int skipped = 0;
        foreach (DocumentTab document in openDocuments)
        {
            if (!document.Dirty || document.File.Path == null || document.Editor.IsReadOnly)
                continue;

            try
            {
                if (!document.File.TryAutoSave(document.Editor.Text))
                {
                    skipped++;
                    ReportAutoSaveWarning(document, "File changed or disappeared on disk. Review before saving.");
                    continue;
                }

                document.SavedText = document.Editor.Text;
                document.Dirty = false;
                document.AutoSaveWarning = "";
                UpdateCaption(document);
                saved++;
            }
            catch (Exception ex)
            {
                skipped++;
                ReportAutoSaveWarning(document, ex.Message);
            }
        }

        if (saved > 0 || skipped > 0)
        {
            StatusText.Text = "Autosave: " + saved + " saved" +
                (skipped > 0 ? ", " + skipped + " skipped (see diagnostic log)" : "") +
                " at " + DateTime.Now.ToString("HH:mm:ss");
        }
    }

    private static void ReportAutoSaveWarning(DocumentTab document, string message)
    {
        if (document.AutoSaveWarning == message)
            return;
        document.AutoSaveWarning = message;
        CrashLog.Write("Autosave skipped " + document.File.Path + ": " + message);
    }

    private void ShowSettings()
    {
        SettingsWindow window = new SettingsWindow(settings) { Owner = this };
        if (window.ShowDialog() == true)
        {
            TrySaveSettings();
            StatusText.Text = "Crestron installation settings updated.";
        }
    }

    private void TrySaveSettings()
    {
        try
        {
            settings.Save();
        }
        catch (Exception ex)
        {
            ShowError("Could not save settings", ex);
        }
    }

    private void AppearanceClick(object sender, RoutedEventArgs e)
    {
        AppearanceWindow window = new AppearanceWindow(settings.Appearance) { Owner = this };
        if (window.ShowDialog() != true)
            return;

        try
        {
            AppearanceSettings next = window.Result;
            IHighlightingDefinition? nextSyntax = safeMode ? null :
                AppearanceTheme.CreateHighlighting(next.GetPalette());

            AppearanceTheme.ApplyApplication(next);
            settings.Appearance = next;
            syntax = nextSyntax;

            foreach (DocumentTab document in openDocuments)
            {
                // Keep plain-text fallback documents plain. Changing appearance
                // does not replace the document or alter its undo history.
                if (document.Editor.SyntaxHighlighting != null)
                    document.Editor.SyntaxHighlighting = syntax;

                AppearanceTheme.ApplyEditor(document.Editor, next);
                document.ErrorMargin.UpdateAppearance(next);
                document.Brackets.UpdateAppearance(next);
            }

            foreach (ApiViewerWindow viewer in apiViewers.Values)
                viewer.UpdateAppearance(next);
            foreach (TabItem tab in dockedApiTabs.Values)
                if (tab.Content is ApiViewerControl viewer)
                    viewer.UpdateAppearance(next);

            TrySaveSettings();
            StatusText.Text = "Appearance preferences saved.";
        }
        catch (Exception ex)
        {
            ShowError("Could not apply appearance", ex);
        }
    }

    private void SettingsClick(object sender, RoutedEventArgs e) { if (!building) ShowSettings(); }
}

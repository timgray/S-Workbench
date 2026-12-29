using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit.Highlighting;

namespace SPlusWorkbench;

/// <summary>
/// Coordinates editor windows and owns the shared application settings and document state.
/// </summary>
public partial class MainWindow : Window
{
    // Shared application state and the open document list.
    private readonly WorkbenchSettings settings;
    private readonly string[] startupArguments;
    private IHighlightingDefinition? syntax;
    private readonly List<DocumentTab> openDocuments = new List<DocumentTab>();
    // The two API display modes keep their own views.
    private readonly Dictionary<string, ApiViewerWindow> apiViewers =
        new Dictionary<string, ApiViewerWindow>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TabItem> dockedApiTabs =
        new Dictionary<string, TabItem>(StringComparer.OrdinalIgnoreCase);
    // Layout sizes are in WPF device-independent pixels.
    private const double MinimumApiWidth = 240;
    private const double MaximumApiWidth = 900;
    private const double MinimumSourceWidth = 280;
    private const double ApiSplitterWidth = 6;
    private const double ApiTabWidth = 24;
    private const double MinimumOutputHeight = 75;
    private const double MaximumOutputHeight = 600;
    private const double DefaultOutputHeight = 165;
    private const double MinimumSourceHeight = 150;
    private const double OutputSplitterHeight = 6;
    private const long HelpKeyRepeatMilliseconds = 1000;
    // State used by the different window controllers. Only the UI thread changes it.
    private bool apiLayoutReady;
    private readonly DispatcherTimer outputCollapseTimer = new DispatcherTimer(DispatcherPriority.Background);
    private readonly DispatcherTimer autoSaveTimer = new DispatcherTimer(DispatcherPriority.Background);
    private bool autoSavePaused;
    private bool closing;
    private bool building;
    private bool helpLaunching;
    private AboutWindow? aboutWindow;
    private long lastHelpKeyTime = -10000;
    private int nextUntitled = 1;
    private string lastFindText = "";
    private string lastReplacementText = "";

    private DocumentTab? ActiveDocument => (Documents.SelectedItem as TabItem)?.Tag as DocumentTab;

    /// <summary>
    /// Starts the editor, restores settings, and opens files passed on the command line.
    /// </summary>
    public MainWindow(string[] arguments)
    {
        startupArguments = arguments;
        settings = WorkbenchSettings.Load();
        AppearanceTheme.ApplyApplication(settings.Appearance);
        InitializeComponent();
        outputCollapseTimer.Tick += OutputCollapseTimerTick;
        ApplyOutputLayout();
        apiLayoutReady = true;
        ApplyApiLayout();
        Loaded += MainWindowLoaded;

        // Listen to preview keyboard events even if a WPF class handler has
        // already marked the event handled. There is only one event registration.
        AddHandler(Keyboard.PreviewKeyDownEvent, new KeyEventHandler(WindowKeyDown), true);
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Help, HelpCommandExecuted, HelpCommandCanExecute));
        InputBindings.Add(new KeyBinding(ApplicationCommands.Help, Key.F1, ModifierKeys.None));

        try
        {
            syntax = AppearanceTheme.CreateHighlighting(settings.Appearance.GetPalette());
        }
        catch (Exception ex)
        {
            ShowError("Could not load syntax highlighting. Using plain text", ex);
        }

        RefreshTargetSelection();

        autoSaveTimer.Tick += AutoSaveTick;
        ConfigureAutoSave();

        StatusText.Text = File.Exists(settings.CompilerPath)
            ? "Ready" : "Configure the Crestron compiler under Preferences > Settings.";
    }

    private void MainWindowLoaded(object sender, RoutedEventArgs e)
    {
        // Apply the saved sizes again now that WPF knows the actual window size.
        ApplyOutputLayout();
        ApplyApiLayout();

        // Wait until the window exists before reporting a missing file or template.
        Loaded -= MainWindowLoaded;
        if (startupArguments.Length > 0)
        {
            foreach (string argument in startupArguments)
                OpenDocument(argument);
        }
        else
            OpenStartupDocument();
    }

    private void ShowError(string message, Exception ex)
    {
        MessageBox.Show(this, message + ":\n" + ex.Message, "Tims S+ WorkBench",
            MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void ExitClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void WindowClosing(object? sender, CancelEventArgs e)
    {
        if (building)
        {
            e.Cancel = true;
            StatusText.Text = "Wait for the compiler to finish before exiting.";
            return;
        }

        closing = true;
        foreach (DocumentTab document in openDocuments)
        {
            if (!ConfirmClose(document))
            {
                e.Cancel = true;
                closing = false;
                return;
            }
        }

        outputCollapseTimer.Stop();
        autoSaveTimer.Stop();
        RememberOutputHeight();
        TrySaveSettings();
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit;

namespace SPlusWorkbench;

// Discovery and display of generated SIMPL# APIs, including docking.
public partial class MainWindow
{
    private void ToolsMenuOpened(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(sender, e.Source))
            PopulateApiMenu(ApiFilesMenu, ActiveDocument);
    }

    private void PopulateApiMenu(MenuItem menu, DocumentTab? document)
    {
        menu.Items.Clear();
        menu.IsEnabled = false;
        if (document == null)
            return;

        try
        {
            foreach (string file in LibraryApiFiles.FindExisting(document.File.Path, document.Editor.Text))
            {
                MenuItem item = new MenuItem { Header = new TextBlock { Text = Path.GetFileName(file) }, ToolTip = file, Tag = file };
                item.Click += OpenApiFileClick;
                menu.Items.Add(item);
            }
            menu.IsEnabled = menu.Items.Count > 0;
        }
        catch (Exception ex)
        {
            CrashLog.Error("Find SIMPL# library API files", ex);
            StatusText.Text = "Unable to inspect the SIMPL# work folder.";
        }
    }

    private void InstallEditorContextMenu(DocumentTab document)
    {
        ContextMenu menu = new ContextMenu();
        menu.Items.Add(CreateEditorMenuItem("Undo", ApplicationCommands.Undo, document.Editor));
        menu.Items.Add(CreateEditorMenuItem("Redo", ApplicationCommands.Redo, document.Editor));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateEditorMenuItem("Cut", ApplicationCommands.Cut, document.Editor));
        menu.Items.Add(CreateEditorMenuItem("Copy", ApplicationCommands.Copy, document.Editor));
        menu.Items.Add(CreateEditorMenuItem("Paste", ApplicationCommands.Paste, document.Editor));
        menu.Items.Add(CreateEditorMenuItem("Select All", ApplicationCommands.SelectAll, document.Editor));
        Separator separator = new Separator { Visibility = Visibility.Collapsed };
        MenuItem libraries = new MenuItem { Header = "SIMPL# Library APIs", Visibility = Visibility.Collapsed };
        menu.Items.Add(separator);
        menu.Items.Add(libraries);

        document.Editor.TextArea.ContextMenu = menu;
        menu.Opened += RefreshLibraryMenu;

        void RefreshLibraryMenu(object sender, RoutedEventArgs e)
        {
            PopulateApiMenu(libraries, document);
            Visibility visibility = libraries.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            libraries.Visibility = visibility;
            separator.Visibility = visibility;
        }
    }

    private static MenuItem CreateEditorMenuItem(string header, ICommand command, TextEditor editor)
    {
        return new MenuItem { Header = header, Command = command, CommandTarget = editor.TextArea };
    }

    private void OpenApiFileClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item || item.Tag is not string path)
            return;

        OpenApiFile(path);
    }

    private void OpenApiFile(string path)
    {
        try
        {
            if (settings.DockLibraryApis)
            {
                if (!dockedApiTabs.TryGetValue(path, out TabItem? tab))
                {
                    ApiViewerControl newControl = new ApiViewerControl(path, settings.Appearance);
                    tab = new TabItem
                    {
                        Header = new TextBlock { Text = Path.GetFileName(path) },
                        ToolTip = path,
                        Tag = path,
                        Content = newControl
                    };
                    dockedApiTabs.Add(path, tab);
                    ApiTabs.Items.Add(tab);
                }
                else if (tab.Content is ApiViewerControl existingControl)
                    existingControl.ReloadFile();

                settings.LibraryApiPanelCollapsed = false;
                ApiTabs.SelectedItem = tab;
                UpdateApiEmptyState();
                ApplyApiLayout();
                TrySaveSettings();
                // The TabControl displays the selected content during layout.
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(FocusSelectedApi));

                void FocusSelectedApi()
                {
                    if (ApiPanel.IsVisible && ReferenceEquals(ApiTabs.SelectedItem, tab) &&
                        tab.Content is ApiViewerControl selectedViewer)
                        selectedViewer.FocusEditor();
                }
                return;
            }

            if (apiViewers.TryGetValue(path, out ApiViewerWindow? existing))
            {
                existing.ReloadFile();
                if (existing.WindowState == WindowState.Minimized)
                    existing.WindowState = WindowState.Normal;
                existing.Activate();
                return;
            }

            ApiViewerWindow viewer = new ApiViewerWindow(path, settings.Appearance) { Owner = this };
            viewer.Closed += ApiWindowClosed;

            void ApiWindowClosed(object? sender, EventArgs e)
            {
                apiViewers.Remove(path);
            }
            apiViewers.Add(path, viewer);
            viewer.Show();
        }
        catch (Exception ex)
        {
            CrashLog.Error("Open SIMPL# library API", ex);
            StatusText.Text = "Unable to open API: " + ex.Message;
        }
    }

    private void UpdateApiEmptyState()
    {
        bool hasTabs = ApiTabs.Items.Count > 0;
        ApiTabs.Visibility = hasTabs ? Visibility.Visible : Visibility.Collapsed;
        ApiEmptyText.Visibility = hasTabs ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ApplyApiLayout()
    {
        if (!apiLayoutReady)
            return;

        bool docked = settings.DockLibraryApis;
        bool expanded = docked && !settings.LibraryApiPanelCollapsed;
        double available = DocumentLayout.ActualWidth > 0 ? DocumentLayout.ActualWidth : Math.Max(760, ActualWidth);
        // Keep a useful source editing area even when the window gets narrower.
        double maxWidth = Math.Clamp(available - MinimumSourceWidth - ApiSplitterWidth - ApiTabWidth, MinimumApiWidth, MaximumApiWidth);

        ApiTabColumn.Width = new GridLength(docked ? ApiTabWidth : 0);
        ApiSplitterColumn.Width = new GridLength(expanded ? ApiSplitterWidth : 0);
        ApiPanelColumn.MinWidth = expanded ? MinimumApiWidth : 0;
        ApiPanelColumn.MaxWidth = expanded ? maxWidth : 0;
        ApiPanelColumn.Width = new GridLength(expanded
            ? Math.Clamp(settings.LibraryApiPanelWidth, MinimumApiWidth, maxWidth) : 0);

        ApiTabStrip.Visibility = docked ? Visibility.Visible : Visibility.Collapsed;
        ApiSplitter.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        ApiPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        ApiToggleText.Text = expanded ? "SIMPL# APIs  »" : "«  SIMPL# APIs";
        ApiToggle.ToolTip = expanded ? "Collapse SIMPL# APIs" : "Expand SIMPL# APIs";
        System.Windows.Automation.AutomationProperties.SetName(ApiToggle,
            expanded ? "Collapse SIMPL# APIs" : "Expand SIMPL# APIs");
    }

    private void DocumentLayoutSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged)
            ApplyApiLayout();
    }

    private void ApiSplitterDragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (!settings.DockLibraryApis || settings.LibraryApiPanelCollapsed)
            return;

        // The splitter changes the pixel-width column directly. Preserve that
        // value, rather than ActualWidth which may still be awaiting layout.
        settings.LibraryApiPanelWidth = Math.Clamp(ApiPanelColumn.Width.Value, MinimumApiWidth, MaximumApiWidth);
        TrySaveSettings();
    }

    private void ToggleApiPanelClick(object sender, RoutedEventArgs e)
    {
        settings.LibraryApiPanelCollapsed = !settings.LibraryApiPanelCollapsed;
        ApplyApiLayout();
        TrySaveSettings();
    }

    private void CloseDockedApiClick(object sender, RoutedEventArgs e)
    {
        CloseSelectedDockedApi();
    }

    private void CloseSelectedDockedApi()
    {
        if (ApiTabs.SelectedItem is not TabItem tab || tab.Tag is not string path)
            return;
        ApiTabs.Items.Remove(tab);
        dockedApiTabs.Remove(path);
        UpdateApiEmptyState();
    }

    private void UndockApisClick(object sender, RoutedEventArgs e)
    {
        SetApiDocked(false);
    }

    private void SetApiDocked(bool docked)
    {
        if (settings.DockLibraryApis == docked)
            return;

        // API views are read-only. Reopen the same files in the new mode rather
        // than reparent AvalonEdit controls between two live WPF visual trees.
        List<string> paths = docked
            ? new List<string>(apiViewers.Keys) : new List<string>(dockedApiTabs.Keys);
        if (docked)
        {
            foreach (ApiViewerWindow window in new List<ApiViewerWindow>(apiViewers.Values))
                window.Close();
        }
        else
        {
            ApiTabs.Items.Clear();
            dockedApiTabs.Clear();
            UpdateApiEmptyState();
        }

        settings.DockLibraryApis = docked;
        ApplyApiLayout();
        foreach (string path in paths)
            OpenApiFile(path);
        TrySaveSettings();
    }
}

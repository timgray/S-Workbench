using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace SPlusWorkbench;

// Handle shortcuts before AvalonEdit consumes them, including the docked API viewer.
public partial class MainWindow
{
    private void WindowKeyDown(object sender, KeyEventArgs e)
    {
        bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;

        // The main window receives preview keys before the docked viewer.
        // Keep Find and Close local to the focused API, not the source tab.
        if (ApiPanel.IsKeyboardFocusWithin || ApiTabStrip.IsKeyboardFocusWithin)
        {
            if (ctrl && key == Key.F)
            {
                if (ApiTabs.SelectedItem is TabItem tab && tab.Content is ApiViewerControl viewer)
                {
                    if (settings.LibraryApiPanelCollapsed)
                    {
                        settings.LibraryApiPanelCollapsed = false;
                        ApplyApiLayout();
                        TrySaveSettings();
                        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(FindInVisibleApi));

                        void FindInVisibleApi()
                        {
                            if (ApiPanel.IsVisible && ReferenceEquals(ApiTabs.SelectedItem, tab))
                                viewer.ShowFind();
                        }
                    }
                    else
                        viewer.ShowFind();
                }
                e.Handled = true;
                return;
            }
            if (ctrl && key == Key.W)
            {
                CloseSelectedDockedApi();
                e.Handled = true;
                return;
            }
            if (key == Key.F9 || (ctrl && key == Key.G))
            {
                e.Handled = true;
                return;
            }
        }

        // Escape in the source editing area closes only the output pane.
        // Do not intercept Escape in search boxes, menus or the API viewer.
        if (key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None &&
            ActiveDocument?.Editor.TextArea.IsKeyboardFocused == true && !settings.BuildOutputCollapsed)
        {
            SetOutputCollapsed(true);
            e.Handled = true;
            return;
        }

        if (key == Key.F1)
        {
            // Consume the event before starting work so no editor or system
            // command can intercept it. Do not discard the first event solely
            // because Windows marks it as a repeat.
            e.Handled = true;
            long now = Environment.TickCount64;

            if (!e.IsRepeat || now - lastHelpKeyTime >= HelpKeyRepeatMilliseconds)
            {
                lastHelpKeyTime = now;
                _ = ShowHelpAsync(true);
            }

            return;
        }
        else if (key == Key.F12 && !shift && (Keyboard.Modifiers & ModifierKeys.Alt) == 0)
        {
            // Handle before the editor's own commands, as with F1. Holding F12
            // must not repeatedly restart a short build after it completes.
            e.Handled = true;
            if (!e.IsRepeat)
                _ = BuildAsync(ctrl);
            return;
        }
        else if (key == Key.F9 && !ctrl && !shift && (Keyboard.Modifiers & ModifierKeys.Alt) == 0)
        {
            e.Handled = true;
            if (!e.IsRepeat)
                ShowFindReplace();
            return;
        }
        else if (e.Handled)
            return;
        else if (ctrl && e.Key == Key.N)
            NewDocument();
        else if (ctrl && e.Key == Key.O)
            OpenClick(this, new RoutedEventArgs());
        else if (ctrl && e.Key == Key.S && !building)
        {
            if (ActiveDocument != null)
                SaveDocument(ActiveDocument, shift);
        }
        else if (ctrl && e.Key == Key.W)
            CloseClick(this, new RoutedEventArgs());
        else if (ctrl && e.Key == Key.F)
            ShowFind();
        else if (ctrl && e.Key == Key.G)
            ShowGoTo();
        else
            return;

        e.Handled = true;
    }
}

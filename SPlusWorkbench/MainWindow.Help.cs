using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using ICSharpCode.AvalonEdit;

namespace SPlusWorkbench;

// Context-sensitive help and the nonmodal About window.
public partial class MainWindow
{
    private async Task ShowHelpAsync(bool keywordLookup)
    {
        if (helpLaunching)
        {
            StatusText.Text = "Help is already opening.";
            return;
        }

        TextEditor? editor = ActiveDocument?.Editor;
        string keyword = keywordLookup && editor != null
            ? HelpService.GetWord(editor.Text, editor.CaretOffset, editor.SelectedText) : "";

        string helpPath = settings.HelpPath;
        helpLaunching = true;
        StatusText.Text = keyword.Length > 0
            ? "Opening SIMPL+ help for " + keyword + "..."
            : "Opening SIMPL+ language reference...";

        try
        {
            // Read the help index and launch the viewer on a worker thread.
            // No help window is owned by the IDE and nothing waits for it to close.
            string status = await Task.Run(OpenHelpOnWorker);
            StatusText.Text = status;
        }
        catch (Exception ex)
        {
            CrashLog.Error("External help launch failed", ex);
            StatusText.Text = "Help could not be opened. See Tools > Open diagnostic log.";
        }
        finally
        {
            helpLaunching = false;
        }

        string OpenHelpOnWorker()
        {
            return HelpService.Open(helpPath, keyword, keywordLookup);
        }
    }

    private void AboutClick(object sender, RoutedEventArgs e)
    {
        if (aboutWindow != null)
        {
            if (aboutWindow.WindowState == WindowState.Minimized)
                aboutWindow.WindowState = WindowState.Normal;
            aboutWindow.Activate();
            return;
        }

        AboutWindow window = new AboutWindow { Owner = this };
        aboutWindow = window;
        window.Closed += AboutWindowClosed;
        window.Show();
    }

    private void AboutWindowClosed(object? sender, EventArgs e)
    {
        aboutWindow = null;
    }

    private async void HelpClick(object sender, RoutedEventArgs e)
    {
        await ShowHelpAsync(true);
    }

    private async void ReferenceClick(object sender, RoutedEventArgs e)
    {
        await ShowHelpAsync(false);
    }

    private void HelpCommandCanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = true;
        e.Handled = true;
    }

    private void HelpCommandExecuted(object sender, ExecutedRoutedEventArgs e)
    {
        // Fallback for routed Help commands. The preview handler consumes F1
        // before this command is invoked during normal editing.
        e.Handled = true;
        _ = ShowHelpAsync(true);
    }
}

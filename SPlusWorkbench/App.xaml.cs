using System;
using System.Windows;
using System.Windows.Threading;

namespace SPlusWorkbench;

/// <summary>
/// Starts either the main editor or the isolated help-host process.
/// </summary>
public partial class App : Application
{
    private bool isHelpHost;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += UnhandledUiException;

        if (e.Args.Length > 0 && e.Args[0] == "--help-host")
        {
            isHelpHost = true;
            ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;

            if (e.Args.Length != 3 || !int.TryParse(e.Args[2], out int parentProcessId) ||
                parentProcessId <= 0 || string.IsNullOrWhiteSpace(e.Args[1]))
            {
                Shutdown(-1);
                return;
            }

            // Do not instantiate an editor window in this process.
            HelpHost host = new HelpHost(e.Args[1], parentProcessId, Dispatcher);
            host.Start();
            return;
        }

        try
        {
            MainWindow window = new MainWindow(e.Args);
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            ShowFatalError(ex);
            Shutdown(-1);
        }
    }

    private void UnhandledUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (!isHelpHost)
            ShowFatalError(e.Exception);
        Shutdown(-1);
    }

    private static void ShowFatalError(Exception ex)
    {
        try
        {
            MessageBox.Show("Tims S+ WorkBench encountered an unexpected error.\n\n" +
                ex.Message,
                "Tims S+ WorkBench", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch
        {
            // The application is shutting down. Do not raise another fatal error
            // if Windows cannot display the message.
        }
    }
}

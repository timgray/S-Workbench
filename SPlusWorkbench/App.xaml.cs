using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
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
        AppDomain.CurrentDomain.UnhandledException += UnhandledProcessException;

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

        bool safeMode = false;
        foreach (string argument in e.Args)
        {
            if (argument.Equals("--safe-mode", StringComparison.OrdinalIgnoreCase))
            {
                safeMode = true;
                break;
            }
        }

        CrashLog.Start(safeMode);
        if (safeMode)
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        try
        {
            MainWindow window = new MainWindow(e.Args, safeMode);
            MainWindow = window;
            window.Show();
            CrashLog.Write("Main window shown.");
        }
        catch (Exception ex)
        {
            CrashLog.Error("Application startup", ex);
            ShowFatalError(ex);
            Shutdown(-1);
        }
    }

    private void UnhandledUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        CrashLog.Error("Unhandled WPF exception", e.Exception);
        e.Handled = true;
        if (!isHelpHost)
            ShowFatalError(e.Exception);
        Shutdown(-1);
    }

    private static void UnhandledProcessException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            CrashLog.Error("Unhandled process exception", ex);
        else
            CrashLog.Write("Unhandled process error: " + e.ExceptionObject);
    }

    private static void ShowFatalError(Exception ex)
    {
        try
        {
            MessageBox.Show("Tims S+ WorkBench encountered an unexpected error.\n\n" +
                ex.Message + "\n\nDiagnostic log:\n" + CrashLog.FilePath,
                "Tims S+ WorkBench", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (Exception displayError)
        {
            CrashLog.Error("Unable to display fatal error", displayError);
        }
    }
}

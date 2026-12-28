using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Navigation;

namespace SPlusWorkbench;

/// <summary>
/// Shows the running version and author information without blocking the editor.
/// </summary>
public partial class AboutWindow : Window
{
    /// <summary>
    /// Loads the version and editable About text embedded in the executable.
    /// </summary>
    public AboutWindow()
    {
        InitializeComponent();

        Assembly assembly = typeof(AboutWindow).Assembly;
        Version? version = assembly.GetName().Version;
        VersionText.Text = version == null ? "Version unavailable" : "Version " + version.ToString(3);

        // Keep the wording in a separately editable source file, embedded in
        // the published EXE so the About dialog does not rely on external files.
        using Stream? stream = assembly.GetManifestResourceStream("SPlusWorkbench.AboutText.txt");
        if (stream != null)
        {
            using StreamReader reader = new StreamReader(stream);
            WhyText.Text = reader.ReadToEnd().Trim();
        }
        else
        {
            WhyText.Text = "About text is unavailable.";
        }
    }

    private void OpenLink(object sender, RequestNavigateEventArgs e)
    {
        e.Handled = true;
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = e.Uri.AbsoluteUri,
                UseShellExecute = true
            });
            LinkStatus.Text = "";
        }
        catch (Exception ex)
        {
            LinkStatus.Text = "Unable to open the link: " + ex.Message;
            CrashLog.Error("About link", ex);
        }
    }

    private void CloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}

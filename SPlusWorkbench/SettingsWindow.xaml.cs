using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace SPlusWorkbench;

/// <summary>
/// Configures paths to the existing Crestron compiler and help file.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly WorkbenchSettings settings;

    /// <summary>
    /// Loads current installation paths into the dialog.
    /// </summary>
    public SettingsWindow(WorkbenchSettings settings)
    {
        InitializeComponent();
        this.settings = settings;
        CompilerBox.Text = settings.CompilerPath;
        HelpBox.Text = settings.HelpPath;
    }

    private void BrowseCompiler(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new OpenFileDialog { Filter = "SIMPL+ compiler|SPlusCC.exe|Applications|*.exe" };
        if (dialog.ShowDialog(this) == true)
            CompilerBox.Text = dialog.FileName;
    }

    private void BrowseHelp(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new OpenFileDialog { Filter = "Windows help files|*.chm" };
        if (dialog.ShowDialog(this) == true)
            HelpBox.Text = dialog.FileName;
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        string compiler = CompilerBox.Text.Trim();
        string help = HelpBox.Text.Trim();

        if (compiler.Length != 0 && (!File.Exists(compiler) || Path.GetExtension(compiler).ToLowerInvariant() != ".exe"))
        {
            MessageBox.Show(this, "Select an installed compiler EXE, or leave the field blank.");
            return;
        }

        if (help.Length != 0 && (!File.Exists(help) || Path.GetExtension(help).ToLowerInvariant() != ".chm"))
        {
            MessageBox.Show(this, "Select an installed CHM file, or leave the field blank.");
            return;
        }

        settings.CompilerPath = compiler;
        settings.HelpPath = help;
        DialogResult = true;
    }
}

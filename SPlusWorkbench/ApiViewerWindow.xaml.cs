using System.IO;
using System.Windows;

namespace SPlusWorkbench;

/// <summary>
/// Hosts the shared API viewer in an independent window.
/// </summary>
public partial class ApiViewerWindow : Window
{
    private readonly ApiViewerControl viewer;

    /// <summary>
    /// Creates the floating viewer for a single API file.
    /// </summary>
    public ApiViewerWindow(string path, AppearanceSettings appearance)
    {
        InitializeComponent();
        Title = Path.GetFileName(path) + " | SIMPL# Library API";
        viewer = new ApiViewerControl(path, appearance);
        ViewerHost.Content = viewer;
    }

    /// <summary>
    /// Applies changed appearance settings to the hosted viewer.
    /// </summary>
    public void UpdateAppearance(AppearanceSettings appearance)
    {
        viewer.UpdateAppearance(appearance);
    }
    /// <summary>
    /// Refreshes the generated API displayed by the hosted viewer.
    /// </summary>
    public void ReloadFile()
    {
        viewer.ReloadFile();
    }
}

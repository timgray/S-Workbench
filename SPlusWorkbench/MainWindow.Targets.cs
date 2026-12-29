using System;
using System.IO;
using System.Windows;

namespace SPlusWorkbench;

// Compile targets are owned by the source tab, not the toolbar or IDE settings.
public partial class MainWindow
{
    private void RefreshTargetSelection()
    {
        if (TargetButton == null || Target2Box == null || Target3Box == null || Target4Box == null || Documents == null)
            return;

        DocumentTab? document = ActiveDocument;
        CompileTargets targets = document?.Targets ?? settings.DefaultTargets;
        Target2Box.IsChecked = targets.HasFlag(CompileTargets.Series2);
        Target3Box.IsChecked = targets.HasFlag(CompileTargets.Series3);
        Target4Box.IsChecked = targets.HasFlag(CompileTargets.Series4);
        TargetButton.Content = CompilerTargets.Describe(targets) + "  \u25BE";

        bool canSelect = !building && document != null &&
            (document.File.Path == null ||
             Path.GetExtension(document.File.Path).Equals(".usp", StringComparison.OrdinalIgnoreCase));
        if (!canSelect)
            TargetButton.IsChecked = false;
        TargetButton.IsEnabled = canSelect;
    }

    private void TargetSelectionChanged(object sender, RoutedEventArgs e)
    {
        DocumentTab? document = ActiveDocument;
        if (document == null || building)
        {
            RefreshTargetSelection();
            return;
        }

        CompileTargets selected = CompileTargets.None;
        if (Target2Box.IsChecked == true)
            selected |= CompileTargets.Series2;
        if (Target3Box.IsChecked == true)
            selected |= CompileTargets.Series3;
        if (Target4Box.IsChecked == true)
            selected |= CompileTargets.Series4;

        // Do not allow the last target to be unchecked accidentally.
        if (CompilerTargets.IsValid(selected))
            document.Targets = selected;
        else
            StatusText.Text = "Select at least one compile target.";

        RefreshTargetSelection();
    }
}

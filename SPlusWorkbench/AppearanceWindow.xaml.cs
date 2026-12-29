using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using Forms = System.Windows.Forms;

namespace SPlusWorkbench;

/// <summary>
/// Previews appearance changes before applying them to the main editor.
/// </summary>
public partial class AppearanceWindow : Window
{
    private readonly AppearanceSettings draft;
    private readonly TextEditor preview;
    private bool initialized;

    internal AppearanceSettings Result => draft;

    /// <summary>
    /// Copies current settings into the temporary preview state.
    /// </summary>
    public AppearanceWindow(AppearanceSettings current)
    {
        draft = current.Copy();
        draft.Normalize();
        InitializeComponent();

        preview = new TextEditor
        {
            IsReadOnly = true,
            ShowLineNumbers = true,
            Padding = new Thickness(8),
            Text = "#SYMBOL_NAME \"Room Control\"\r\n\r\n" +
                   "DIGITAL_INPUT Power_On;\r\n" +
                   "DIGITAL_OUTPUT Power_Fb;\r\n\r\n" +
                   "PUSH Power_On\r\n{\r\n    // Turn on the room\r\n" +
                   "    Power_Fb = 1;\r\n    PRINT(\"Room on\\n\");\r\n}\r\n",
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        PreviewHost.Content = preview;

        SortedSet<string> names = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
        foreach (FontFamily family in Fonts.SystemFontFamilies)
            names.Add(family.Source);

        // Keep the selected family visible even if it is unavailable after
        // moving settings to another machine. WPF can use its font fallback.
        names.Add(draft.FontFamily);
        FontBox.ItemsSource = names;
        FontBox.SelectedItem = draft.FontFamily;
        ModeBox.SelectedIndex = draft.IsDark ? 1 : 0;
        ScopeBox.SelectedIndex = draft.ApplyToWholeWorkbench ? 1 : 0;
        SizeBox.Text = draft.FontSizePoints.ToString(CultureInfo.CurrentCulture);
        initialized = true;
        UpdatePreview();
    }

    private bool ReadControls()
    {
        draft.ApplyToWholeWorkbench = ScopeBox.SelectedIndex == 1;
        draft.Mode = ModeBox.SelectedIndex == 1 ? "Dark" : "Light";
        if (FontBox.SelectedItem is string font)
            draft.FontFamily = font;

        if (!double.TryParse(SizeBox.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out double size) ||
            !double.IsFinite(size) || size < 7 || size > 48)
        {
            Hint.Text = "Enter a font size from 7 to 48 points.";
            return false;
        }

        draft.FontSizePoints = size;
        Hint.Text = "";
        return true;
    }

    private void UpdatePreview()
    {
        if (!initialized || !ReadControls())
            return;

        ScopeBox.IsEnabled = draft.ImportedPalette != null;
        ModeBox.IsEnabled = !draft.ApplyToWholeWorkbench || draft.ImportedPalette == null;
        ThemeName.Text = draft.ImportedPalette == null
            ? "Matches application appearance" : draft.ImportedThemeName;

        try
        {
            AppearanceTheme.ApplyColors(PreviewFrame.Resources, draft);
            AppearanceTheme.ApplyEditor(preview, draft);
            preview.SyntaxHighlighting = AppearanceTheme.CreateHighlighting(draft.GetPalette());
        }
        catch (Exception ex)
        {
            Hint.Text = "The preview could not be displayed: " + ex.Message + ". Try the default colors.";
        }
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdatePreview();
    }
    private void FontSizeTextChanged(object sender, TextChangedEventArgs e)
    {
        UpdatePreview();
    }

    private void ImportClick(object sender, RoutedEventArgs e)
    {
        using Forms.OpenFileDialog dialog = new Forms.OpenFileDialog
        {
            Filter = "Visual Studio colors (*.vssettings;*.vstheme)|*.vssettings;*.vstheme",
            AutoUpgradeEnabled = false,
            CheckFileExists = true,
            RestoreDirectory = true
        };

        if (dialog.ShowDialog() != Forms.DialogResult.OK)
            return;

        try
        {
            (string name, EditorPalette palette) = VisualStudioThemeImporter.Load(dialog.FileName, draft.IsDark);
            draft.ImportedThemeName = name;
            draft.ImportedPalette = palette;
            UpdatePreview();
        }
        catch (Exception ex)
        {
            Hint.Text = ex.Message;
        }
    }

    private void ResetColorsClick(object sender, RoutedEventArgs e)
    {
        draft.ImportedThemeName = "";
        draft.ImportedPalette = null;
        UpdatePreview();
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        if (!ReadControls())
            return;

        draft.Normalize();
        DialogResult = true;
    }
}

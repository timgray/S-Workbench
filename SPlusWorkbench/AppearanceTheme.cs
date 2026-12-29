using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;

namespace SPlusWorkbench;

/// <summary>
/// Applies appearance settings to WPF chrome and AvalonEdit without changing source text.
/// </summary>
internal static class AppearanceTheme
{
    private static ResourceDictionary? fluentDictionary;

    /// <summary>
    /// Updates the application resources for the selected light or dark theme.
    /// </summary>
    public static void ApplyApplication(AppearanceSettings appearance)
    {
        ResourceDictionary resources = Application.Current.Resources;
        string mode = appearance.IsDark ? "Dark" : "Light";
        try
        {
            ResourceDictionary next = new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent." + mode + ".xaml")
            };

            // Load the new dictionary before removing the old one.
            resources.MergedDictionaries.Add(next);
            if (fluentDictionary != null)
                resources.MergedDictionaries.Remove(fluentDictionary);
            fluentDictionary = next;
        }
        catch (Exception)
        {
            // Preserve the custom editor and chrome colors even if a platform
            // theme is not available for this Windows installation.
        }

        if (appearance.IsDark)
        {
            SetBrush(resources, "WorkbenchBackground", "#1A2028");
            SetBrush(resources, "WorkbenchSurface", "#232B35");
            SetBrush(resources, "WorkbenchRaised", "#303A47");
            SetBrush(resources, "WorkbenchBorder", "#465464");
            SetBrush(resources, "WorkbenchText", "#E6EDF5");
            SetBrush(resources, "WorkbenchMuted", "#A6B4C5");
            SetBrush(resources, "WorkbenchToolbar", "#263443");
            SetBrush(resources, "WorkbenchToolbarText", "#ECEFF6");
            SetBrush(resources, "WorkbenchAccent", "#8DC5EA");
            SetBrush(resources, "WorkbenchBuildSuccess", "#8CE0A4");
            SetBrush(resources, "WorkbenchBuildError", "#FF9B9B");
            SetBrush(resources, "WorkbenchBuildWarning", "#FFC36D");
        }
        else
        {
            SetBrush(resources, "WorkbenchBackground", "#F2F4F7");
            SetBrush(resources, "WorkbenchSurface", "#FFFFFF");
            SetBrush(resources, "WorkbenchRaised", "#E5EBF1");
            SetBrush(resources, "WorkbenchBorder", "#C6D0DA");
            SetBrush(resources, "WorkbenchText", "#243649");
            SetBrush(resources, "WorkbenchMuted", "#566474");
            SetBrush(resources, "WorkbenchToolbar", "#DDE7F1");
            SetBrush(resources, "WorkbenchToolbarText", "#243649");
            SetBrush(resources, "WorkbenchAccent", "#185F93");
            SetBrush(resources, "WorkbenchBuildSuccess", "#176D38");
            SetBrush(resources, "WorkbenchBuildError", "#9E1927");
            SetBrush(resources, "WorkbenchBuildWarning", "#895000");
        }
    }

    /// <summary>
    /// Loads the SIMPL+ syntax definition with the selected editor colors.
    /// </summary>
    public static IHighlightingDefinition CreateHighlighting(EditorPalette palette)
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SPlusWorkbench.SimplPlus.xshd")!;
        XDocument xml = XDocument.Load(stream);

        // The grammar is unchanged. Only the named presentation colors are replaced.
        XNamespace ns = "http://icsharpcode.net/sharpdevelop/syntaxdefinition/2008";
        foreach (XElement color in xml.Descendants(ns + "Color"))
        {
            string? name = (string?)color.Attribute("name");
            switch (name)
            {
                case "Comment": color.SetAttributeValue("foreground", palette.Comment); break;
                case "HelpText":
                    color.SetAttributeValue("foreground", EditorPalette.IsDarkColor(palette.Background)
                        ? "#A0A5AC" : "#696D73");
                    break;
                case "String": color.SetAttributeValue("foreground", palette.String); break;
                case "Keyword":
                    color.SetAttributeValue("foreground", palette.Keyword);
                    color.SetAttributeValue("fontWeight", palette.KeywordBold ? "bold" : "normal");
                    break;
                case "Directive": color.SetAttributeValue("foreground", palette.Directive); break;
                case "Number": color.SetAttributeValue("foreground", palette.Number); break;
                case "Function":
                    color.SetAttributeValue("foreground", palette.Function);
                    color.SetAttributeValue("fontWeight", palette.FunctionBold ? "bold" : "normal");
                    break;
            }
        }

        using XmlReader reader = xml.CreateReader();
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }

    /// <summary>
    /// Applies the font, colors and selection brushes to an editor control.
    /// </summary>
    public static void ApplyEditor(TextEditor editor, AppearanceSettings appearance)
    {
        EditorPalette palette = appearance.GetPalette();
        editor.FontFamily = new FontFamily(appearance.FontFamily);
        editor.FontSize = appearance.FontSizePoints * 96.0 / 72.0;
        editor.Background = Brush(palette.Background);
        editor.Foreground = Brush(palette.Foreground);
        editor.LineNumbersForeground = Brush(palette.LineNumber);
        editor.TextArea.SelectionBrush = Brush(palette.Selection);
        editor.TextArea.SelectionForeground = palette.SelectionForeground != null
            ? Brush(palette.SelectionForeground) : null;
    }

    private static void SetBrush(ResourceDictionary dictionary, string key, string color)
    {
        dictionary[key] = Brush(color);
    }

    internal static SolidColorBrush Brush(string color)
    {
        Color value = Color.FromRgb(Convert.ToByte(color.Substring(1, 2), 16),
            Convert.ToByte(color.Substring(3, 2), 16), Convert.ToByte(color.Substring(5, 2), 16));
        SolidColorBrush brush = new SolidColorBrush(value);
        brush.Freeze();
        return brush;
    }
}

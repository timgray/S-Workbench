using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
    private static ResourceDictionary? controlStyles;

    /// <summary>
    /// Updates the application resources for the selected light or dark theme.
    /// </summary>
    public static void ApplyApplication(AppearanceSettings appearance)
    {
        ResourceDictionary resources = Application.Current.Resources;
        if (controlStyles != null)
        {
            resources.MergedDictionaries.Remove(controlStyles);
            controlStyles = null;
        }
        string mode = UsesDarkControls(appearance) ? "Dark" : "Light";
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

        ApplyColors(resources, appearance);
        if (appearance.ApplyToWholeWorkbench && appearance.ImportedPalette != null)
        {
            controlStyles = new ResourceDictionary();
            foreach (Type type in new[] { typeof(Button), typeof(ToggleButton), typeof(TabItem),
                typeof(TextBox), typeof(ComboBox), typeof(ListBox), typeof(CheckBox),
                typeof(MenuItem), typeof(ContextMenu), typeof(TabControl), typeof(ToolTip) })
            {
                Style style = new Style(type, resources[type] as Style);
                style.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("WorkbenchText")));
                if (type != typeof(CheckBox))
                {
                    string fill = type == typeof(Button) || type == typeof(ToggleButton)
                        ? "WorkbenchRaised" : "WorkbenchSurface";
                    style.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension(fill)));
                    style.Setters.Add(new Setter(Control.BorderBrushProperty, new DynamicResourceExtension("WorkbenchBorder")));
                }
                controlStyles[type] = style;
            }
            resources.MergedDictionaries.Add(controlStyles);
        }
    }

    private static bool UsesDarkControls(AppearanceSettings appearance)
    {
        if (!appearance.ApplyToWholeWorkbench || appearance.ImportedPalette == null)
            return appearance.IsDark;

        EditorPalette palette = appearance.ImportedPalette;
        return EditorPalette.IsDarkColor(EditorPalette.IsColor(palette.WindowBackground)
            ? palette.WindowBackground! : palette.Background);
    }

    // The preview has its own dictionary so Cancel never changes the running IDE.
    internal static void ApplyColors(ResourceDictionary resources, AppearanceSettings appearance)
    {
        if (appearance.ApplyToWholeWorkbench && appearance.ImportedPalette != null)
        {
            ApplyImportedColors(resources, appearance.ImportedPalette);
            return;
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

    private static void ApplyImportedColors(ResourceDictionary resources, EditorPalette palette)
    {
        Color background = ReadColor(palette.WindowBackground, Brush(palette.Background).Color);
        Color text = Readable(ReadColor(palette.WindowText, Brush(palette.Foreground).Color), background);
        Color surface = ReadColor(palette.PanelBackground, Mix(background, text, 0.04));
        Color toolbar = ReadColor(palette.ToolbarBackground, Mix(background, Brush(palette.Selection).Color, 0.32));

        // A theme can have a light editor and a dark shell. Keep the common
        // text brush legible on the menu, document tabs and output surfaces.
        if (Contrast(text, surface) < 4.5)
            surface = Mix(background, text, 0.04);
        Color raised = Mix(surface, text, 0.08);
        text = Readable(text, raised);
        if (Contrast(text, background) < 4.5 || Contrast(text, surface) < 4.5)
        {
            surface = background;
            raised = background;
            text = Readable(text, background);
        }
        if (Contrast(text, toolbar) < 4.5)
            toolbar = raised;

        SetColor(resources, "WorkbenchBackground", background);
        SetColor(resources, "WorkbenchSurface", surface);
        SetColor(resources, "WorkbenchRaised", raised);
        SetColor(resources, "WorkbenchBorder", Mix(background, text, 0.34));
        SetColor(resources, "WorkbenchText", text);
        SetColor(resources, "WorkbenchMuted", Readable(Mix(surface, text, 0.74), surface));
        SetColor(resources, "WorkbenchToolbar", toolbar);
        SetColor(resources, "WorkbenchToolbarText", text);
        SetColor(resources, "WorkbenchAccent", Readable(ReadColor(palette.Accent, Brush(palette.Keyword).Color), raised));
        SetColor(resources, "WorkbenchBuildSuccess", Readable(Color.FromRgb(34, 164, 79), raised));
        SetColor(resources, "WorkbenchBuildError", Readable(Color.FromRgb(224, 56, 67), raised));
        SetColor(resources, "WorkbenchBuildWarning", Readable(Color.FromRgb(231, 151, 15), raised));
    }

    private static Color ReadColor(string? value, Color fallback)
    {
        return EditorPalette.IsColor(value) ? Brush(value!).Color : fallback;
    }

    private static void SetColor(ResourceDictionary resources, string key, Color color)
    {
        SolidColorBrush brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }

    private static Color Mix(Color first, Color second, double amount)
    {
        return Color.FromRgb(
            (byte)Math.Round(first.R + (second.R - first.R) * amount),
            (byte)Math.Round(first.G + (second.G - first.G) * amount),
            (byte)Math.Round(first.B + (second.B - first.B) * amount));
    }

    private static double Luminance(Color color)
    {
        return 0.2126 * color.ScR + 0.7152 * color.ScG + 0.0722 * color.ScB;
    }

    private static double Contrast(Color first, Color second)
    {
        double a = Luminance(first);
        double b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    // Adjust only the interface colors. Leave imported source highlighting alone.
    private static Color Readable(Color foreground, Color background)
    {
        Color limit = Contrast(Colors.White, background) > Contrast(Colors.Black, background)
            ? Colors.White : Colors.Black;
        for (int step = 0; step <= 20; step++)
        {
            Color candidate = Mix(foreground, limit, step / 20.0);
            if (Contrast(candidate, background) >= 4.5)
                return candidate;
        }
        return limit;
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

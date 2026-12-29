using System;
using System.Globalization;
using System.Text.Json.Serialization;

namespace SPlusWorkbench;

/// <summary>
/// Stores the user-selected editor appearance independently of WPF controls.
/// </summary>
public sealed class AppearanceSettings
{
    public string Mode { get; set; } = "Light";
    public string FontFamily { get; set; } = "Consolas";
    public double FontSizePoints { get; set; } = 11;
    public bool ApplyToWholeWorkbench { get; set; }
    public string ImportedThemeName { get; set; } = "";
    public EditorPalette? ImportedPalette { get; set; }

    [JsonIgnore]
    public bool IsDark => string.Equals(Mode, "Dark", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns imported colors when present, otherwise the selected built-in palette.
    /// </summary>
    public EditorPalette GetPalette()
    {
        return ImportedPalette ?? EditorPalette.Create(IsDark);
    }

    /// <summary>
    /// Creates an independent copy so canceling the appearance dialog cannot change live settings.
    /// </summary>
    public AppearanceSettings Copy()
    {
        AppearanceSettings copy = (AppearanceSettings)MemberwiseClone();
        copy.ImportedPalette = ImportedPalette?.Copy();
        return copy;
    }

    /// <summary>
    /// Replaces invalid or missing saved appearance values with usable defaults.
    /// </summary>
    public void Normalize()
    {
        Mode = IsDark ? "Dark" : "Light";
        if (string.IsNullOrWhiteSpace(FontFamily))
            FontFamily = "Consolas";

        if (!double.IsFinite(FontSizePoints) || FontSizePoints < 7 || FontSizePoints > 48)
            FontSizePoints = 11;

        ImportedThemeName ??= "";
        ImportedPalette?.Normalize(IsDark);
    }
}

/// <summary>
/// Contains the editor colors and font weights used by syntax highlighting.
/// </summary>
public sealed class EditorPalette
{
    public string? WindowBackground { get; set; }
    public string? PanelBackground { get; set; }
    public string? ToolbarBackground { get; set; }
    public string? WindowText { get; set; }
    public string? Accent { get; set; }
    public string Background { get; set; } = "#FFFFFF";
    public string Foreground { get; set; } = "#20252D";
    public string Comment { get; set; } = "#438451";
    public string String { get; set; } = "#A34C21";
    public string Keyword { get; set; } = "#164EA4";
    public string Directive { get; set; } = "#7745A4";
    public string Number { get; set; } = "#9C5B14";
    public string Function { get; set; } = "#106B74";
    public string LineNumber { get; set; } = "#667585";
    public string Selection { get; set; } = "#C8DFFD";
    public string? SelectionForeground { get; set; }
    public bool KeywordBold { get; set; } = true;
    public bool FunctionBold { get; set; }

    /// <summary>
    /// Creates a default light or dark editor palette.
    /// </summary>
    public static EditorPalette Create(bool dark)
    {
        if (!dark)
            return new EditorPalette();

        return new EditorPalette
        {
            Background = "#1C222B",
            Foreground = "#E2E8F0",
            Comment = "#79B58D",
            String = "#E5AC80",
            Keyword = "#82B7FA",
            Directive = "#CCAAEF",
            Number = "#E9C27B",
            Function = "#80D5CF",
            LineNumber = "#8D9BAD",
            Selection = "#365779"
        };
    }

    /// <summary>
    /// Copies the palette so preview changes cannot alter the original.
    /// </summary>
    public EditorPalette Copy()
    {
        return (EditorPalette)MemberwiseClone();
    }

    /// <summary>
    /// Keeps valid imported colors and replaces missing colors with the appropriate defaults.
    /// </summary>
    public void Normalize(bool dark)
    {
        bool darkEditor = IsColor(Background) ? IsDarkColor(Background) : dark;
        EditorPalette fallback = Create(darkEditor);

        Background = ValidColor(Background, fallback.Background);
        Foreground = ValidColor(Foreground, fallback.Foreground);
        Comment = ValidColor(Comment, fallback.Comment);
        String = ValidColor(String, fallback.String);
        Keyword = ValidColor(Keyword, fallback.Keyword);
        Directive = ValidColor(Directive, fallback.Directive);
        Number = ValidColor(Number, fallback.Number);
        Function = ValidColor(Function, fallback.Function);
        LineNumber = ValidColor(LineNumber, fallback.LineNumber);
        Selection = ValidColor(Selection, fallback.Selection);
        if (!IsColor(SelectionForeground))
            SelectionForeground = null;
    }

    internal static bool IsColor(string? value)
    {
        return value != null && value.Length == 7 && value[0] == '#' &&
            uint.TryParse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _);
    }

    internal static bool IsDarkColor(string value)
    {
        if (!IsColor(value))
            return false;
        uint rgb = uint.Parse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        // Estimate the perceived brightness of the background. Green has
        // more influence than red or blue, so a simple RGB average is not enough.
        double luminance = ((rgb >> 16) & 255) * 0.299 + ((rgb >> 8) & 255) * 0.587 + (rgb & 255) * 0.114;
        return luminance < 128;
    }

    private static string ValidColor(string? value, string fallback)
    {
        return IsColor(value) ? value! : fallback;
    }
}

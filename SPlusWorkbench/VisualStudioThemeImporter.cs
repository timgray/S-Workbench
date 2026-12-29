using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace SPlusWorkbench;

/// <summary>
/// Reads supported Visual Studio editor colors and maps them to the SIMPL+ palette.
/// </summary>
internal static class VisualStudioThemeImporter
{
    private static readonly HashSet<string> editorCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "A27B4E24-A735-4D1D-B8E7-9716E1E3D8E0",
        "58E96763-1D3B-4E05-B6BA-FF7115FD0B7B",
        "75A05685-00A8-4DED-BAE5-E7A50BFA929A",
        "E0187991-B458-4F7E-8CA9-42C9A573B56C",
        "FF349800-EA43-46C1-8C98-878E78F46501"
    };

    /// <summary>
    /// Loads a VS settings or theme file. Unspecified editor colors retain our defaults.
    /// </summary>
    public static (string Name, EditorPalette Palette) Load(string path, bool darkFallback)
    {
        using XmlReader reader = XmlReader.Create(path, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 16 * 1024 * 1024
        });

        XDocument xml = XDocument.Load(reader);
        Dictionary<string, ColorItem> colors = new Dictionary<string, ColorItem>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, ColorItem> environment = new Dictionary<string, ColorItem>(StringComparer.OrdinalIgnoreCase);
        string name = Path.GetFileNameWithoutExtension(path);
        string extension = Path.GetExtension(path);

        // VS exports two different XML formats. Keep their readers separate
        // here, then translate both to our common editor palette below.
        if (extension.Equals(".vssettings", StringComparison.OrdinalIgnoreCase))
        {
            foreach (XElement group in xml.Descendants())
            {
                if (group.Name.LocalName != "FontsAndColors")
                    continue;

                foreach (XElement category in group.Descendants())
                {
                    if (category.Name.LocalName != "Category" || !IsEditorCategory(category))
                        continue;

                    foreach (XElement item in category.Descendants())
                    {
                        if (item.Name.LocalName != "Item")
                            continue;

                        string? itemName = (string?)item.Attribute("Name");
                        if (string.IsNullOrWhiteSpace(itemName))
                            continue;

                        ColorItem color = new ColorItem
                        {
                            Foreground = ReadColorRef((string?)item.Attribute("Foreground")),
                            Background = ReadColorRef((string?)item.Attribute("Background")),
                            Bold = ParseBold((string?)item.Attribute("BoldFont"))
                        };

                        AddColor(colors, itemName, color);
                    }
                }
            }
        }
        else if (extension.Equals(".vstheme", StringComparison.OrdinalIgnoreCase))
        {
            XElement? theme = null;
            foreach (XElement element in xml.Descendants())
            {
                if (element.Name.LocalName == "Theme")
                {
                    theme = element;
                    break;
                }
            }

            if (theme != null)
            {
                name = (string?)theme.Attribute("Name") ?? name;
                foreach (XElement category in theme.Elements())
                {
                    if (category.Name.LocalName != "Category")
                        continue;
                    bool shell = string.Equals((string?)category.Attribute("Name"), "Environment",
                        StringComparison.OrdinalIgnoreCase);
                    if (!shell && !IsEditorCategory(category))
                        continue;

                    foreach (XElement item in category.Elements())
                    {
                        if (item.Name.LocalName != "Color")
                            continue;

                        string? itemName = (string?)item.Attribute("Name");
                        if (string.IsNullOrWhiteSpace(itemName))
                            continue;

                        ColorItem color = new ColorItem();
                        foreach (XElement part in item.Elements())
                        {
                            if (!string.Equals((string?)part.Attribute("Type"), "CT_RAW",
                                StringComparison.OrdinalIgnoreCase))
                                continue;

                            string? value = ReadArgb((string?)part.Attribute("Source"));
                            if (part.Name.LocalName == "Foreground")
                                color.Foreground = value;
                            else if (part.Name.LocalName == "Background")
                                color.Background = value;
                        }

                        AddColor(shell ? environment : colors, itemName, color);
                    }
                }
            }
        }
        else
            throw new InvalidDataException("Choose a Visual Studio .vssettings or .vstheme file.");

        // Imported colors are optional. Pick our light or dark defaults from
        // the actual background if the theme provides one, then override only
        // the colors we can read from the file.
        ColorItem? plain = Find(colors, "Plain Text");
        string? background = plain?.Background;
        bool dark = background != null ? EditorPalette.IsDarkColor(background) : darkFallback;

        EditorPalette palette = EditorPalette.Create(dark);
        // Settings exports often have only editor colors. Keep explicit
        // Environment values when a VS theme also supplies them.
        palette.WindowBackground = Find(environment, "EnvironmentBackground", "MainWindowActiveCaption")?.Background;
        palette.PanelBackground = Find(environment, "ToolWindowBackground", "Window")?.Background;
        palette.ToolbarBackground = Find(environment, "CommandBarGradientBegin", "CommandBarMenuBackgroundGradientBegin")?.Background;
        palette.WindowText = Find(environment, "ToolWindowText", "WindowText")?.Foreground;
        palette.Accent = Find(environment, "AccentMedium", "AccentLight")?.Background;
        palette.Background = plain?.Background ?? palette.Background;
        palette.Foreground = plain?.Foreground ?? palette.Foreground;

        ColorItem? comment = Find(colors, "Comment", "Comments");
        ColorItem? text = Find(colors, "String", "String Literal");
        ColorItem? keyword = Find(colors, "Keyword", "Keywords");
        ColorItem? directive = Find(colors, "Preprocessor Keyword", "Preprocessor Text", "Preprocessor", "Keyword");
        ColorItem? number = Find(colors, "Number", "Numeric Literal");
        ColorItem? function = Find(colors, "User Members - Methods", "Method Name", "Function", "Function Name");
        ColorItem? lineNumber = Find(colors, "Line Number", "Line Numbers");
        ColorItem? selection = Find(colors, "Selected Text", "Selection");

        palette.Comment = comment?.Foreground ?? palette.Comment;
        palette.String = text?.Foreground ?? palette.String;
        palette.Keyword = keyword?.Foreground ?? palette.Keyword;
        palette.KeywordBold = keyword?.Bold ?? palette.KeywordBold;
        palette.Directive = directive?.Foreground ?? palette.Directive;
        palette.Number = number?.Foreground ?? palette.Number;
        palette.Function = function?.Foreground ?? palette.Function;
        palette.FunctionBold = function?.Bold ?? palette.FunctionBold;
        palette.LineNumber = lineNumber?.Foreground ?? palette.LineNumber;
        palette.Selection = selection?.Background ?? palette.Selection;
        palette.SelectionForeground = selection?.Foreground;

        // Reject theme files that contain only unrelated IDE colors.
        if ((plain?.Background == null && plain?.Foreground == null) &&
            comment?.Foreground == null && text?.Foreground == null && keyword?.Foreground == null &&
            number?.Foreground == null && function?.Foreground == null)
            throw new InvalidDataException("No supported explicit text-editor colors were found in this theme.");

        return (name, palette);
    }

    private static bool IsEditorCategory(XElement category)
    {
        string guid = ((string?)category.Attribute("GUID") ?? "").Trim('{', '}');
        string name = (string?)category.Attribute("Name") ?? "";
        return editorCategories.Contains(guid) ||
            name.StartsWith("Text Editor", StringComparison.OrdinalIgnoreCase);
    }

    private static void AddColor(Dictionary<string, ColorItem> colors, string name, ColorItem color)
    {
        if (colors.TryGetValue(name, out ColorItem? existing))
        {
            // Prefer an explicit value over automatic or unspecified entries.
            existing.Foreground ??= color.Foreground;
            existing.Background ??= color.Background;
            existing.Bold ??= color.Bold;
        }
        else
            colors.Add(name, color);
    }

    private static ColorItem? Find(Dictionary<string, ColorItem> colors, params string[] names)
    {
        foreach (string name in names)
        {
            if (colors.TryGetValue(name, out ColorItem? item) &&
                (item.Foreground != null || item.Background != null || item.Bold.HasValue))
                return item;
        }

        return null;
    }

    // VS settings store explicit COLORREF values as 0x00BBGGRR.
    // Nonzero high bytes represent automatic/system colors rather than RGB colors.
    internal static string? ReadColorRef(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ||
            !uint.TryParse(value.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint color) ||
            (color & 0xff000000) != 0)
            return null;

        return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}",
            color & 255, (color >> 8) & 255, (color >> 16) & 255);
    }

    // CT_RAW values in .vstheme files are AARRGGBB; keep opaque RGB values.
    internal static string? ReadArgb(string? value)
    {
        if (value == null || value.Length != 8 || !value.StartsWith("FF", StringComparison.OrdinalIgnoreCase))
            return null;

        string color = "#" + value.Substring(2).ToUpperInvariant();
        return EditorPalette.IsColor(color) ? color : null;
    }

    private static bool? ParseBold(string? value)
    {
        if (string.Equals(value, "Yes", StringComparison.OrdinalIgnoreCase))
            return true;
        if (string.Equals(value, "No", StringComparison.OrdinalIgnoreCase))
            return false;
        return null;
    }

    private sealed class ColorItem
    {
        public string? Foreground { get; set; }
        public string? Background { get; set; }
        public bool? Bold { get; set; }
    }
}

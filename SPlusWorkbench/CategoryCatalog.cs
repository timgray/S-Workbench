using System;
using System.Globalization;

namespace SPlusWorkbench;

/// <summary>
/// Represents one SIMPL symbol tree category.
/// </summary>
internal sealed class CategoryEntry
{
    public int Number { get; }
    public string Name { get; }

    /// <summary>
    /// Creates a category using the number expected by the compiler and its display name.
    /// </summary>
    public CategoryEntry(int number, string name)
    {
        Number = number;
        Name = name;
    }

    /// <summary>
    /// Formats the category for the selection list.
    /// </summary>
    public override string ToString()
    {
        return Number.ToString(CultureInfo.InvariantCulture) + " - " + Name;
    }
}

/// <summary>
/// Holds the compiler category numbers and builds category directives.
/// </summary>
internal static class CategoryCatalog
{
    // The supplied SIMPL+ Symbol Tree Categories list omits number 27.
    public static readonly CategoryEntry[] Entries =
    {
        new CategoryEntry(1, "Analog Operations"),
        new CategoryEntry(2, "Conditional"),
        new CategoryEntry(3, "Debugging"),
        new CategoryEntry(4, "Device Interface"),
        new CategoryEntry(5, "Device Selection"),
        new CategoryEntry(6, "Lighting"),
        new CategoryEntry(7, "Sequencing Operations"),
        new CategoryEntry(8, "Media Resource"),
        new CategoryEntry(9, "Memory"),
        new CategoryEntry(10, "Serial"),
        new CategoryEntry(11, "Counters"),
        new CategoryEntry(12, "System Control"),
        new CategoryEntry(13, "Timers"),
        new CategoryEntry(14, "Touchpanel Interface"),
        new CategoryEntry(15, "CNRACK-D Operations"),
        new CategoryEntry(16, "Time/Date"),
        new CategoryEntry(17, "Transport Decks"),
        new CategoryEntry(18, "Slide Projector"),
        new CategoryEntry(19, "Camera"),
        new CategoryEntry(20, "Conferencing"),
        new CategoryEntry(21, "Security"),
        new CategoryEntry(22, "HVAC"),
        new CategoryEntry(23, "Switcher"),
        new CategoryEntry(24, "TV/Video Projector"),
        new CategoryEntry(25, "Current Sense"),
        new CategoryEntry(26, "Multi-Zone"),
        new CategoryEntry(28, "Receiver/Processor"),
        new CategoryEntry(29, "Relay Control"),
        new CategoryEntry(30, "Volume"),
        new CategoryEntry(31, "Digital Operations"),
        new CategoryEntry(32, "Miscellaneous"),
        new CategoryEntry(33, "Program Formatting"),
        new CategoryEntry(34, "Mixer"),
        new CategoryEntry(35, "e-control Software"),
        new CategoryEntry(36, "Crestron Home"),
        new CategoryEntry(37, "Tuners"),
        new CategoryEntry(38, "Signal Routing"),
        new CategoryEntry(39, "Device Extender Modules"),
        new CategoryEntry(40, "Interface-Specific Logic"),
        new CategoryEntry(41, "Remote System Interface"),
        new CategoryEntry(42, "Discontinued"),
        new CategoryEntry(43, "QM Modules"),
        new CategoryEntry(44, "Shades/Drapes"),
        new CategoryEntry(45, "Adagio"),
        new CategoryEntry(46, "Custom"),
        new CategoryEntry(47, "Adagio (AMS)"),
        new CategoryEntry(48, "Adagio (AMS-AIP)"),
        new CategoryEntry(49, "Adagio (AES)"),
        new CategoryEntry(50, "Adagio (AADS)"),
        new CategoryEntry(51, "Adagio (AADS-XM)"),
        new CategoryEntry(52, "Crestron Studio"),
        new CategoryEntry(53, "New Category 2"),
        new CategoryEntry(54, "New Category 3"),
        new CategoryEntry(55, "New Category 4"),
        new CategoryEntry(56, "New Category 5"),
        new CategoryEntry(57, "Remote Systems"),
        new CategoryEntry(58, "Fusion"),
        new CategoryEntry(59, "Intelligent Video")
    };

    /// <summary>
    /// Returns a complete category directive, or null if a custom category name is invalid.
    /// </summary>
    public static string? CreateDirective(CategoryEntry entry, string customName)
    {
        string directive = "#CATEGORY \"" + entry.Number.ToString(CultureInfo.InvariantCulture) + "\"";
        if (entry.Number != 46)
            return directive + " // " + entry.Name;

        string name = customName.Trim();
        if (name.Length == 0)
            return null;

        foreach (char character in name)
            if (character == '"' || char.IsControl(character))
                return null;

        return directive + " \"" + name + "\" // Custom";
    }
}

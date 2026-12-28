using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SPlusWorkbench;

/// <summary>
/// Lets the programmer select a SIMPL+ category directive.
/// </summary>
public partial class CategoryWindow : Window
{
    public string? Directive { get; private set; }
    private bool initialized;

    /// <summary>
    /// Loads the available category list and prepares the custom category input.
    /// </summary>
    public CategoryWindow()
    {
        InitializeComponent();
        initialized = true;
        FilterCategories();
        Loaded += FocusFilterBox;
    }

    private void FocusFilterBox(object sender, RoutedEventArgs e)
    {
        FilterBox.Focus();
    }

    private void FilterCategories()
    {
        if (!initialized)
            return;

        string filter = FilterBox.Text.Trim();
        List<CategoryEntry> visible = new List<CategoryEntry>();
        foreach (CategoryEntry entry in CategoryCatalog.Entries)
            if (entry.ToString().Contains(filter, StringComparison.OrdinalIgnoreCase))
                visible.Add(entry);

        CategoryEntry? previous = CategoryList.SelectedItem as CategoryEntry;
        CategoryList.ItemsSource = visible;
        if (previous != null && visible.Contains(previous))
            CategoryList.SelectedItem = previous;
        else if (visible.Count == 1)
            CategoryList.SelectedIndex = 0;
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        if (!initialized)
            return;

        CategoryEntry? entry = CategoryList.SelectedItem as CategoryEntry;
        bool custom = entry?.Number == 46;
        CustomPanel.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        Directive = null;
        if (entry != null)
            Directive = CategoryCatalog.CreateDirective(entry, CustomNameBox.Text);

        if (Directive != null)
            PreviewText.Text = Directive;
        else if (custom)
            PreviewText.Text = "Enter a name without quotation marks.";
        else
            PreviewText.Text = "Select a category.";
        InsertButton.IsEnabled = Directive != null;
    }

    private void FilterChanged(object sender, TextChangedEventArgs e)
    {
        FilterCategories();
    }

    private void CategorySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateSelection();
        if (initialized && CategoryList.SelectedItem is CategoryEntry entry && entry.Number == 46)
            CustomNameBox.Focus();
    }

    private void CustomNameChanged(object sender, TextChangedEventArgs e)
    {
        UpdateSelection();
    }

    private void CategoryDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (CategoryList.SelectedItem is CategoryEntry entry && entry.Number != 46 && Directive != null)
            DialogResult = true;
    }

    private void InsertClick(object sender, RoutedEventArgs e)
    {
        if (Directive != null)
            DialogResult = true;
    }
}

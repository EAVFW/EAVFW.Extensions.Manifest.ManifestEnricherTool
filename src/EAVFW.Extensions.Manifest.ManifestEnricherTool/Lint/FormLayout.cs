using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>The places a form has for fields and lists.</summary>
public sealed class FormLayout
{
    private readonly List<(string Tab, string Column, string Section)> _places = [];

    public IReadOnlyList<(string Tab, string Column, string Section)> Places => _places;

    /// <summary>The key of the tab that is open on a new record. Null when there are no tabs.</summary>
    public string FirstTab { get; private set; }

    /// <summary>Some of it is worked out later, so nobody can say what is missing.</summary>
    public bool IsUnknown { get; private set; }

    public static FormLayout Read(ManifestNode form)
    {
        var layout = new FormLayout();
        var tabs = form["layout"]?["tabs"];
        layout.LookFor(form, form["layout"], tabs);
        layout.FirstTab = tabs?.Named.FirstOrDefault()?.Name;

        foreach (var tab in tabs?.Named ?? [])
        {
            layout.LookFor(tab.Value);
            layout.AddColumns(tab.Name, tab.Value["columns"]);
        }

        return layout;
    }

    /// <summary>The names count in capital and small letters alike.</summary>
    public bool Has(ManifestNode field) => _places.Any(place =>
        IsSame(field["tab"], place.Tab) && IsSame(field["column"], place.Column) && IsSame(field["section"], place.Section));

    public static string Describe(ManifestNode field) =>
        string.Join(" > ", new[] { "tab", "column", "section" }.Select(part => field[part]?.Text is { } name ? $"'{name}'" : $"(no '{part}')"));

    public override string ToString() => string.Join(", ", _places.Take(12).Select(place => $"{place.Tab} > {place.Column} > {place.Section}"));

    private void AddColumns(string tab, ManifestNode columns)
    {
        LookFor(columns);
        foreach (var column in columns?.Named ?? [])
        {
            LookFor(column.Value, column.Value["sections"]);
            foreach (var section in column.Value["sections"]?.Named ?? [])
            {
                _places.Add((tab, column.Name, section.Name));
                LookFor(section.Value);
                AddColumns(tab, section.Value["columns"]);
            }
        }
    }

    private void LookFor(params ManifestNode[] nodes) =>
        IsUnknown |= nodes.Any(node => node is { IsOpen: true } or { IsComputed: true });

    private static bool IsSame(ManifestNode node, string name) =>
        node != null && (node.IsComputed || string.Equals(node.Text, name, StringComparison.OrdinalIgnoreCase));
}

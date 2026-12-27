using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class NameWithoutCode : LintRule
{
    public override string Code => "name-without-code";

    public override string Title => "A name that nothing in the app is called";

    public override string Explanation =>
        "Controls, cells, panels, views, checks, scripts and icons are written in code and only named in the manifest. " +
        "The linter cannot see the code, so this rule needs your names: list them under 'names' in eavfw-lint.json. A " +
        "kind that is not listed there is not checked.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "Main",
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": { "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER", "control": "ColourControl" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "Main",
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": { "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER", "control": "ColorControl" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Settings: """
        { "names": { "controls": ["ColorControl"] } }
        """);

    /// <summary>What is there without the app adding anything.</summary>
    private static readonly Dictionary<string, string[]> BuiltIn = new()
    {
        ["controls"] = ["PercentageControl", "ChoicesControl"],
        ["icons"] = ["add", "save", "saveAndClose", "delete", "back", "close", "filter", "entity", "run", "attach"],
    };

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from use in context.Places.SelectMany(GetUses)
        where use.Node?.Text is { Length: > 0 }
        let given = context.Settings.GetNames(use.Kind)
        where given != null
        let names = BuiltIn.GetValueOrDefault(use.Kind, []).Concat(given).ToArray()
        where !names.Contains(use.Node.Text)
        select Report(use.Node, use.Path, $"nothing in the app is called '{use.Node.Text}'.", Advise(use.Kind, names, use.Node.Text));

    private static string Advise(string kind, string[] names, string name) =>
        (Similar.Find(names, name) is { } similar ? $"Write '{similar}', or add" : "Add") +
        $" '{name}' to '{kind}' in the extensions given to EavProvider and in {LintSettings.FileName}.";

    private static IEnumerable<(string Kind, string Path, ManifestNode Node)> GetUses(ManifestPlace place)
    {
        // A control is a name, or an object with the name in type.
        var control = place.Node["control"] is { IsObject: true } settings ? settings["type"] : place.Node["control"];
        var kind = place.Shape == ManifestKeys.Field ? "controls"
            : place.Shape == ManifestKeys.ViewColumn ? "cells"
            : place.Shape == ManifestKeys.View || place.Shape == ManifestKeys.Entity ? "views"
            : place.Shape.Keys.ContainsKey("control") ? "panels"
            : null;
        if (kind != null)
            yield return (kind, $"{place.Path}/control", control);

        if (place.Shape == ManifestKeys.View)
            yield return ("views", $"{place.Path}/type", place.Node["type"]);

        if (place.Shape == ManifestKeys.Attribute || place.Shape == ManifestKeys.ViewColumn || place.Shape.Name == "iconProps")
            yield return ("icons", $"{place.Path}/iconName", place.Node["iconName"]);

        if (place.Shape == ManifestKeys.Form)
        {
            foreach (var (script, names) in new[] { ("preSave", "checks"), ("onInit", "scripts") })
            {
                var functions = place.Node["scripts"]?[script];
                foreach (var function in functions is { IsObject: true } ? functions.Members.Select(member => member.Value) : [functions])
                    yield return (names, $"{place.Path}/scripts/{script}", function);
            }
        }
    }
}

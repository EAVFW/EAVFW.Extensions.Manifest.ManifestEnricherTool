using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class FieldOutsideLayout : LintRule
{
    public override string Code => "field-outside-layout";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "A field in a place that does not exist";

    public override string Explanation =>
        "A field says in which tab, column and section it stands, and the layout has these places. A field in a place " +
        "that is not there is not shown at all.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "Main",
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": { "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "MONEY" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "Main",
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": { "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from form in context.PlacesOf(ManifestKeys.Form)
        let layout = FormLayout.Read(form.Node)
        where !layout.IsUnknown
        from place in context.PlacesOf(ManifestKeys.Field)
        where place.Parent?.Parent == form && !place.Node.IsOpen && place.Node["visible"] is not { IsFalse: true } && !layout.Has(place.Node)
        select Report(place.Node, place.Path, $"there is no place {FormLayout.Describe(place.Node)} in the layout, so the field is not shown.",
            layout.Places.Count == 0 ? "Add the tab, the column and the section to 'layout'." : $"Use one of the places, or add yours to 'layout'. The places are: {layout}.");
}

using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ActionFillsUnknownField : LintRule
{
    public override string Code => "action-fills-unknown-field";

    public override string Title => "A command that fills in a field that does not exist";

    public override string Explanation =>
        "'UpdateRecord' fills in the values under 'data'. The names there are logical names: small letters without " +
        "spaces, and 'id' at the end of a lookup. A value with another name is not saved.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "Main",
             "ribbon": { "finish": { "text": "Finish", "workflow": { "actions": {
               "fill": { "type": "UpdateRecord", "inputs": { "data": { "Order Number": "100" } } }
             } } } },
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": { "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "Main",
             "ribbon": { "finish": { "text": "Finish", "workflow": { "actions": {
               "fill": { "type": "UpdateRecord", "inputs": { "data": { "ordernumber": "100" } } }
             } } } },
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": { "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.PlacesOf(ManifestKeys.Action)
        where place.Entity is { HasUnknownAttributes: false } && place.Node["type"]?.Text == "UpdateRecord"
        from value in place.Node["inputs"]?["data"]?.Named ?? []
        where place.Entity.AllAttributes.All(attribute => attribute.LogicalName != null && attribute.LogicalName != value.Name)
        let plain = Similar.Simplify(value.Name)
        let meant = place.Entity.AllAttributes.FirstOrDefault(attribute => attribute.LogicalName == plain || attribute.LogicalName == plain + "id")?.LogicalName
            ?? Similar.Find(place.Entity.AllAttributes.Select(attribute => attribute.LogicalName), value.Name)
        select Report(value.Position, $"{place.Path}/inputs/data/{value.Name}",
            $"'{place.Entity.Key}' has no attribute with the logical name '{value.Name}'.",
            meant == null ? "Write the logical name of an attribute, in small letters without spaces." : $"Write '{meant}'.");
}

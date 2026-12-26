using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class TypeCannotBeAColumn : LintRule
{
    public override string Code => "type-cannot-be-a-column";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "A column a list cannot show";

    public override string Explanation =>
        "A list shows one short value in each cell. Several choices, a file and types the user interface has no field for " +
        "cannot be shown there, so the column is left out.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All": { "columns": { "Order Number": {}, "Photo": {} } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" },
          "Photo": { "type": "binary" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All": { "columns": { "Order Number": {} } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" },
          "Photo": { "type": "binary" }
        } } } }
        """);

    private static readonly string[] Types = ["choices", "binary", .. ManifestKeys.TypesWithoutField];

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.PlacesOf(ManifestKeys.ViewColumn)
        let attribute = place.Entity?.FindAttribute(place.Name)
        where attribute != null && Types.Contains(attribute.TypeName) && !place.Node.Has("control")
        select Report(place.Node, place.Path, $"'{place.Name}' has the type '{attribute.TypeName}', which a list cannot show.",
            "Remove the column, and show the attribute on a form.");
}

using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class PolylookupWithoutTargets : LintRule
{
    public override string Code => "polylookup-without-targets";

    public override string Title => "A 'polylookup' that points at nothing";

    public override string Explanation =>
        "A 'polylookup' can point at records of several entities. It needs their names, as each becomes a column or a " +
        "table. Without them, making the complete manifest stops.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "About": { "type": { "type": "polylookup" } }
        } } } }
        """,
        Right: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "About": { "type": { "type": "polylookup", "referenceTypes": ["Customer", "Order"] } }
          } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from attribute in context.Attributes
        where attribute.TypeName == "polylookup" && attribute.Type?.IsOpen != true
        let targets = attribute.Type?["referenceTypes"]
        where targets == null || !targets.IsComputed && targets.Items.Count == 0
        select Report(attribute.Type?.Position ?? attribute.Position, $"{attribute.Path}/type",
            "a 'polylookup' needs the list of entities it can point at.",
            "Write \"referenceTypes\": [\"Customer\", \"Order\"]. For one entity, use the type 'lookup' with 'referenceType'.");
}

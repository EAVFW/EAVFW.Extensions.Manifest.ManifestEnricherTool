using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class SetnullOnRequired : LintRule
{
    public override string Code => "setnull-on-required";

    public override string Title => "A required lookup that must be emptied";

    public override string Explanation =>
        "'setnull' empties the lookup when the record it points at is deleted. A required lookup cannot be empty, so the " +
        "two contradict each other.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Customer": { "type": { "type": "lookup", "referenceType": "Customer", "required": true, "cascade": { "delete": "setnull" } } }
          } }
        } }
        """,
        Right: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Customer": { "type": { "type": "lookup", "referenceType": "Customer", "cascade": { "delete": "setnull" } } }
          } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from attribute in context.Attributes
        let delete = attribute.Type?["cascade"]?["delete"]
        where attribute.IsRequired && delete?.Text?.ToLowerInvariant() == "setnull"
        select Report(delete, $"{attribute.Path}/type",
            $"the lookup is required, so it cannot be emptied when the record of '{attribute.Target}' is deleted. The delete will fail.",
            "Take 'required' off, or write \"delete\": \"cascade\" if these records should go too.");
}

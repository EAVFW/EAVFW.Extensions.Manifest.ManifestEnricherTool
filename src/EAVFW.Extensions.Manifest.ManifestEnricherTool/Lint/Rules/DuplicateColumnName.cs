using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class DuplicateColumnName : LintRule
{
    public override string Code => "duplicate-column-name";

    public override string Title => "Two attributes with one column";

    public override string Explanation =>
        "The name of a column is the display name without spaces and dashes, and a lookup gets 'Id' at the end. Two " +
        "attributes that come to the same name would share a column.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Customer": { "type": { "type": "lookup", "referenceType": "Customer" } },
            "Customer Id": { "type": "string" }
          } }
        } }
        """,
        Right: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Customer": { "type": { "type": "lookup", "referenceType": "Customer" } },
            "Customer Code": { "type": "string" }
          } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        foreach (var entity in context.Manifest.Entities)
        {
            var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!entity.Attributes.Any(attribute => attribute.Node["isPrimaryKey"] is { IsTrue: true }))
                seen["Id"] = "Id";

            foreach (var attribute in entity.Attributes.Where(attribute => attribute.HasColumn && attribute.SchemaName != null && attribute.Key != "Id"))
            {
                if (!seen.TryAdd(attribute.SchemaName, attribute.Key))
                    yield return Report(attribute.Position, attribute.Path,
                        $"this becomes the column '{attribute.SchemaName}', and so does '{seen[attribute.SchemaName]}'. A lookup gets 'Id' at the end of its column.",
                        "Give one of them another name.");
            }
        }
    }
}

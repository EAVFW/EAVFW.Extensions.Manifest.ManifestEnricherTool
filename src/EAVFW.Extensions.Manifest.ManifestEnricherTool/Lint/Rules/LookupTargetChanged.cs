using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class LookupTargetChanged : LintRule
{
    public override string Code => "lookup-target-changed";

    public override LintSubject Subject => LintSubject.Versions;

    public override string Title => "A lookup that points at another entity";

    public override string Explanation =>
        "The database keeps a foreign key to the first entity. It is not changed, so records of the new one are refused, " +
        "and the old values point at nothing.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Buyer": { "type": { "type": "lookup", "referenceType": "Order" } }
            } }
        } }
        """,
        Right: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Buyer": { "type": { "type": "lookup", "referenceType": "Customer" } },
              "Earlier Order": { "type": { "type": "lookup", "referenceType": "Order" } }
            } }
        } }
        """,
        Kept: """
        { "version": "1.0.0",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Buyer": { "type": { "type": "lookup", "referenceType": "Customer" } }
            } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from change in context.Changes?.Attributes ?? []
        where change.Before.Target != null && change.After.Target != null && change.Before.Target != change.After.Target
        select Report(change.After.Type["referenceType"], $"{change.After.Path}/type/referenceType",
            $"the foreign key in the database keeps pointing at '{change.Before.Target}', so records of '{change.After.Target}' are refused.",
            "Take this back, and add a new lookup with another key.");
}

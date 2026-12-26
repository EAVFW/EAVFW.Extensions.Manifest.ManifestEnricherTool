using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class RequiredAttributeRemoved : LintRule
{
    public override string Code => "required-attribute-removed";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override LintSubject Subject => LintSubject.Versions;

    public override string Title => "A required attribute that is gone";

    public override string Explanation =>
        "The column stays in the database when its attribute is removed, so that nothing is lost by mistake. A required " +
        "one still demands a value, which nobody gives it any more, so no new record can be saved.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true }
            } }
        } }
        """,
        Right: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Due": { "type": { "type": "date", "required": true } }
            } }
        } }
        """,
        Kept: """
        { "version": "1.0.0",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Due": { "type": { "type": "date", "required": true } }
            } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from entity in context.Changes?.Entities ?? []
        from attribute in entity.Removed
        where attribute.IsRequired
        select Report(entity.After.Node.Position, entity.After.Path,
            $"'{attribute.Key}' is gone, but its column stays in the database and still demands a value. New records are then refused.",
            $"Take the demand off the column in each database (on PostgreSQL: ALTER COLUMN \"{attribute.SchemaName}\" DROP NOT NULL), or keep the attribute.");
}

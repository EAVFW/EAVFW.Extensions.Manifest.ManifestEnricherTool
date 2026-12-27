using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class RequiredAttributeAdded : LintRule
{
    public override string Code => "required-attribute-added";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override LintSubject Subject => LintSubject.Versions;

    public override string Title => "A required attribute on a table that has records";

    public override string Explanation =>
        "Records that are there already get no value. The next version of the model makes the column demand one, and " +
        "stops when a record has none. An empty table has no trouble with it.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Due": { "type": { "type": "date", "required": true } }
            } }
        } }
        """,
        Right: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Due": { "type": { "type": "date" } }
            } }
        } }
        """,
        Kept: """
        { "version": "1.0.0",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true }
            } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from entity in context.Changes?.Entities ?? []
        from attribute in entity.Added
        where attribute.IsRequired
        select Report(attribute.Position, attribute.Path,
            $"'{entity.After.Key}' already has a table. Records there get no value now, and the next version will stop on them.",
            "Give every record a value before you release the version after this one, or leave 'required' out until then.");
}

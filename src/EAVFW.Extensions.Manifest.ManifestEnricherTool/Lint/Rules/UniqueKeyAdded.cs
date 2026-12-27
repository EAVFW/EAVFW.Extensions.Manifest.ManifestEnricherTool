using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class UniqueKeyAdded : LintRule
{
    public override string Code => "unique-key-added";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override LintSubject Subject => LintSubject.Versions;

    public override string Title => "A new unique key on a table that has records";

    public override string Explanation =>
        "A list under 'keys' makes the values unique. When two records already have the same, the database refuses the " +
        "key and the version stops.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "keys": { "UQ_Number": ["Number"] }, "attributes": {
              "Number": { "type": "string", "isPrimaryField": true }
            } }
        } }
        """,
        Right: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "keys": { "IX_Number": { "columns": ["Number"], "unique": false } }, "attributes": {
              "Number": { "type": "string", "isPrimaryField": true }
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
        from key in entity.After.Node["keys"]?.Named ?? []
        where key.Value["unique"] is not { IsFalse: true } && !ManifestExpander.IsSame(entity.Before.Node["keys"]?[key.Name], key.Value)
        select Report(key.Position, $"{entity.After.Path}/keys/{key.Name}",
            "this makes the values unique, and the version stops if two records have the same.",
            "Check the records first. For an index only, write { \"columns\": [...], \"unique\": false }.");
}

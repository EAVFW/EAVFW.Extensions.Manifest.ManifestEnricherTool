using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class TableRenamed : LintRule
{
    public override string Code => "table-renamed";

    public override LintSubject Subject => LintSubject.Versions;

    public override string Title => "A table that gets another name";

    public override string Explanation =>
        "The name of the table comes from 'pluralName', unless 'collectionSchemaName' says something else. When it " +
        "changes, no table is made or renamed, so the app asks for a table that is not there.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Sales Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true }
            } }
        } }
        """,
        Right: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Sales Orders", "collectionSchemaName": "Orders", "attributes": {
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
        let before = entity.Before.TableName
        let after = entity.After.TableName
        where before != null && after != null && before != after
        select Report(entity.After.Node["collectionSchemaName"] ?? entity.After.Node["pluralName"] ?? entity.After.Node, entity.After.Path,
            $"the name of the table changes from '{before}' to '{after}', but no table is made or renamed.",
            $"Write \"collectionSchemaName\": \"{before}\" to keep the table and show the new name.");
}

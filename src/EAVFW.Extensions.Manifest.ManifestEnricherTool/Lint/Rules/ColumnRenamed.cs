using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ColumnRenamed : LintRule
{
    public override string Code => "column-renamed";

    public override LintSubject Subject => LintSubject.Versions;

    public override string Title => "A column that gets another name";

    public override string Explanation =>
        "An attribute with another key is another attribute: it gets a new, empty column, and the values stay in the old " +
        "one. To show another name, keep the key and write the name in 'displayName'. The names of the column come from " +
        "it too, so write them as they were.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Total Price": { "type": "decimal" }
            } }
        } }
        """,
        Right: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Total": { "type": "decimal", "displayName": "Total Price", "schemaName": "Total", "logicalName": "total" }
            } }
        } }
        """,
        Kept: """
        { "version": "1.0.0",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Total": { "type": "decimal" }
            } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        (context.Changes?.Entities ?? []).SelectMany(entity => entity.Renamed.Select(change =>
            Report(change.After.Position, change.After.Path,
                $"this looks like '{change.Before.Key}' with a new name. It becomes a new, empty column.",
                $"Keep the key '{change.Before.Key}' and write \"displayName\": \"{change.After.Key}\", {DescribeNames(change.Before)}. If it is something new, turn this rule off here with that as the reason."))
        .Concat(entity.Same.Where(change => change.After.HasColumn && change.Before.SchemaName != null && change.After.SchemaName != null && change.Before.SchemaName != change.After.SchemaName).Select(change =>
            Report(change.After.Position, change.After.Path,
                $"the column changes from '{change.Before.SchemaName}' to '{change.After.SchemaName}', but the one in the database keeps its name.",
                $"Write {DescribeNames(change.Before)}."))));

    private static string DescribeNames(LintAttribute attribute) =>
        $"\"schemaName\": \"{attribute.SchemaName}\", \"logicalName\": \"{attribute.LogicalName}\"";
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class DuplicateTableName : LintRule
{
    public override string Code => "duplicate-table-name";

    public override string Title => "Two tables with one name";

    public override string Explanation =>
        "The plural name becomes the name of the table and the address in the API. Two entities with the same one would " +
        "share a table, so making the tables stops. Capital and small letters count as the same.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Client": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } }
        } }
        """,
        Right: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Client": { "pluralName": "Clients", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, table, node, position) in GetTables(context))
        {
            if (table != null && !seen.TryAdd(table, path))
                yield return Report(node?.Position ?? position, path, $"the table gets the name '{table}', and so does the one of '{seen[table]}'.",
                    "Write another 'pluralName'. If people should see this one, write the name of the table in 'collectionSchemaName'.");
        }
    }

    private static IEnumerable<(string Path, string Table, ManifestNode Node, SourcePosition Position)> GetTables(LintContext context)
    {
        foreach (var entity in context.Manifest.Entities)
            yield return (entity.Path, entity.TableName, entity.Node["collectionSchemaName"] ?? entity.Node["pluralName"], entity.Node.Position);

        // The type 'choices' makes a table too. Its own rule tells when the name is that of an entity.
        foreach (var attribute in context.Attributes.Where(attribute => attribute.TypeName == "choices"))
        {
            var plural = attribute.Type?["pluralName"];
            if (context.Manifest.FindEntity(attribute.Type?["name"]?.Text ?? "") == null)
                yield return ($"{attribute.Path}/type", LintEntity.ToTableName(plural?.Text), plural, attribute.Position);
        }
    }
}

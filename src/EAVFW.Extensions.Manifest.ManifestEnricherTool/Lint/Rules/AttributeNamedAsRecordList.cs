using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class AttributeNamedAsRecordList : LintRule
{
    public override string Code => "attribute-named-as-record-list";

    public override string Title => "An attribute with the name of a list of records";

    public override string Explanation =>
        "An entity that others point at gets a list of those records, with the name of their table. An attribute with the same name " +
        "takes its place, and making the tables stops with 'Many to Many navigation properties must be collections'.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": {
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Notes": { "type": "multilinetext" } } },
          "Note": { "pluralName": "Notes", "attributes": {
            "Name": { "type": "string", "isPrimaryField": true },
            "Order": { "type": { "type": "lookup", "referenceType": "Order" } } } }
        } }
        """,
        Right: """
        { "entities": {
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Description": { "type": "multilinetext" } } },
          "Note": { "pluralName": "Notes", "attributes": {
            "Name": { "type": "string", "isPrimaryField": true },
            "Order": { "type": { "type": "lookup", "referenceType": "Order" } } } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from entity in context.Manifest.Entities
        from lookups in context.Attributes
            .Where(attribute => attribute.Target == entity.Key && attribute.HasColumn && attribute.Entity.TableName != null && attribute.SchemaName != null)
            .GroupBy(attribute => attribute.Entity)
        from lookup in lookups
        // With several lookups from the same entity, the name of the lookup stands before that of the table.
        let list = lookups.Count() == 1 ? lookups.Key.TableName : WithoutId(lookup.SchemaName) + lookups.Key.TableName
        from attribute in entity.Attributes
        where attribute.HasColumn && attribute.SchemaName == list
        select Report(attribute.Position, attribute.Path,
            $"'{list}' is also the name of the list of records from {lookup.Path}, so the tables cannot be made.",
            $"Write another key, such as '{attribute.Key} Text', or another 'pluralName' for '{lookups.Key.Key}'.");

    private static string WithoutId(string name) => name.EndsWith("Id") ? name[..^2] : name;
}

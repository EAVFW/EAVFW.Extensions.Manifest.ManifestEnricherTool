using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class UnknownCascadeWord : LintRule
{
    public override string Code => "unknown-cascade-word";

    public override string Title => "An unknown word in 'cascade'";

    public override string Explanation =>
        "'cascade' says what the database does with the records that point at a record that is deleted. Another word than " +
        "those it knows cannot be read, and making the tables stops.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Customer": { "type": { "type": "lookup", "referenceType": "Customer", "cascade": { "delete": "remove" } } }
          } }
        } }
        """,
        Right: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Customer": { "type": { "type": "lookup", "referenceType": "Customer", "cascade": { "delete": "cascade" } } }
          } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from attribute in context.Attributes
        from member in attribute.Type?["cascade"]?.Named ?? []
        where member.Name is "delete" or "update" && member.Value.Text != null
        where !ManifestKeys.CascadeWords.Contains(member.Value.Text.ToLowerInvariant())
        select Report(member.Value, $"{attribute.Path}/type/cascade/{member.Name}", $"'{member.Value.Text}' is not known.",
            $"Use one of: {string.Join(", ", ManifestKeys.CascadeWords)}.");
}

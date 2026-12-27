using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class KeyNamesUnknownAttribute : LintRule
{
    public override string Code => "key-names-unknown-attribute";

    public override string Title => "A key of an attribute that does not exist";

    public override string Explanation =>
        "'keys' makes unique keys and indexes from attributes, and names them as they are written in the manifest. With " +
        "another name, making the tables stops.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "keys": { "UQ_Number": ["ordernumber"] },
          "attributes": { "Order Number": { "type": "string", "isPrimaryField": true } }
        } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "keys": { "UQ_Number": ["Order Number"] },
          "attributes": { "Order Number": { "type": "string", "isPrimaryField": true } }
        } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from entity in context.Manifest.Entities
        where !entity.HasUnknownAttributes
        from key in entity.Node["keys"]?.Named ?? []
        from column in ReadColumns(key.Value)
        where column.Text != null && !entity.HasAttribute(column.Text)
        let similar = entity.AllAttributes.FirstOrDefault(attribute => attribute.LogicalName == column.Text.ToLowerInvariant())?.Key
            ?? Similar.Find(entity.AllAttributes.Select(attribute => attribute.Key), column.Text)
        select Report(column, $"{entity.Path}/keys/{key.Name}", $"'{column.Text}' is not an attribute of '{entity.Key}'.",
            "Use the key of an attribute as it is written in the manifest" +
            (similar == null ? $", one of: {string.Join(", ", entity.AllAttributes.Select(attribute => attribute.Key).Take(20))}." : $": '{similar}'."));

    /// <summary>The names in a key, which is a list or an object with <c>columns</c>.</summary>
    public static IEnumerable<ManifestNode> ReadColumns(ManifestNode key) => (key.IsObject ? key["columns"]?.Items : key.Items) ?? [];
}

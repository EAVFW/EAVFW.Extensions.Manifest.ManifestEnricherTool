using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class AttributeWithoutType : LintRule
{
    public override string Code => "attribute-without-type";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "An attribute without 'type'";

    public override string Explanation =>
        "Without 'type' an attribute becomes a text column. That is fine for a name, but it is easily a mistake for a " +
        "number or a date, and it is hard to change when there are records. The primary field may leave it out.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Name": { "isPrimaryField": true }, "Total": {}
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Name": { "isPrimaryField": true }, "Total": { "type": "decimal" }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from attribute in context.Attributes
        where !attribute.Node.IsOpen && (!attribute.Node.Has("type") || attribute.Type is { IsOpen: false } type && !type.Has("type"))
        where attribute.Node["isPrimaryField"] is not { IsTrue: true }
        select Report(attribute.Position, attribute.Path, "the attribute has no 'type', so it becomes a text column.",
            "Write the type out, for example \"type\": \"string\".");
}

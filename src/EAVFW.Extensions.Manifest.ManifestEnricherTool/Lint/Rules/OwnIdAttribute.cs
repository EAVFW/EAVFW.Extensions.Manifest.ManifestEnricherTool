using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class OwnIdAttribute : LintRule
{
    public override string Code => "own-id-attribute";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "An own attribute 'Id'";

    public override string Explanation =>
        "Every entity gets a key 'Id' when none of its attributes has 'isPrimaryKey'. It takes the place of an attribute " +
        "with that name, so the type and the settings you write are gone.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Id": { "type": "string" }, "Name": { "type": "string", "isPrimaryField": true }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string" }, "Name": { "type": "string", "isPrimaryField": true }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from entity in context.Manifest.Entities
        where !entity.Node["attributes"]?.IsOpen == true && !entity.Attributes.Any(attribute => attribute.Node["isPrimaryKey"] is { IsTrue: true })
        from attribute in entity.Attributes
        where attribute.Key == "Id"
        select Report(attribute.Position, attribute.Path, "'Id' is made for you, and what is written here is thrown away.",
            "Remove it. For a number or a code of your own, use another name, for example 'Number'.");
}

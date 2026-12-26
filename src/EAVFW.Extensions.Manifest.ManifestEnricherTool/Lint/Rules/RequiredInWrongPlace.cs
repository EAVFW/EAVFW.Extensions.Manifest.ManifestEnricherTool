using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class RequiredInWrongPlace : LintRule
{
    public override string Code => "required-in-wrong-place";

    public override string Title => "'required' stands beside 'type'";

    public override string Explanation =>
        "The form asks for a value when 'required' stands inside 'type'. Beside 'type' it is not read there, so people " +
        "can save without a value.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true, "required": true }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": { "type": "string", "required": true }, "isPrimaryField": true }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from attribute in context.Attributes
        from member in attribute.Node.Members
        where member.Name is "required" or "isRequired" && !attribute.IsRequired && attribute.Node["isRowVersion"] is not { IsTrue: true }
        select Report(member.Position, attribute.Path,
            $"'{member.Name}' must stand inside 'type'. Here the form does not ask for a value.",
            $"Write \"type\": {{ \"type\": \"{attribute.TypeName ?? "string"}\", \"required\": true }}.");
}

using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class RequiredInWrongPlace : LintRule
{
    public override string Code => "required-in-wrong-place";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "'required' stands beside 'type'";

    public override string Explanation =>
        "The form and the database ask for a value when 'required' stands inside 'type'. Beside 'type' nobody reads " +
        "'required', and only the database reads 'isRequired'.";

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
            member.Name == "required"
                ? "'required' must stand inside 'type'. Here nothing reads it, so people can save without a value."
                : "'isRequired' is read by the database only. The form does not ask for a value, so a save without one fails.",
            attribute.DescribeMove(member.Name, "\"required\": true"));
}

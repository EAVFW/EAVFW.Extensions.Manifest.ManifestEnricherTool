using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class MaxLengthInWrongPlace : LintRule
{
    public override string Code => "max-length-in-wrong-place";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "'maxLength' is not read where it stands";

    public override string Explanation =>
        "The length of a column is read from 'maxLength' inside 'type', with a capital L. Anywhere else it is left out, " +
        "and the column gets the default length.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true, "maxLength": 20 }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": { "type": "string", "maxLength": 20 }, "isPrimaryField": true }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from attribute in context.Attributes
        from member in attribute.Node.Members.Where(member => IsMaxLength(member.Name))
            .Concat(attribute.Type?.Members.Where(member => IsMaxLength(member.Name) && member.Name != "maxLength") ?? [])
        select Report(member.Position, attribute.Path,
            "'maxLength' is read only inside 'type', and with a capital L. Now the column gets the default length.",
            attribute.DescribeMove(member.Name, $"\"maxLength\": {member.Value.Written ?? "100"}"));

    private static bool IsMaxLength(string name) => name.Equals("maxLength", StringComparison.OrdinalIgnoreCase);
}

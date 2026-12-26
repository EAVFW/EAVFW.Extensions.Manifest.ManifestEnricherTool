using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ValidationNeverShown : LintRule
{
    public override string Code => "validation-never-shown";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "A rule at a field that is never shown";

    public override string Explanation =>
        "The form shows the entries under 'validation' that have the type 'warning', and leaves the others out. They " +
        "never stop a save. To stop one, write a plugin on the server or a check in the app.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" },
          "Discount": { "type": "integer", "validation": { "high": {
            "isValid": "@lessOrEquals(formvalue('discount'), 20)", "message": "That is more than usual." } } }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" },
          "Discount": { "type": "integer", "validation": { "high": { "type": "warning",
            "isValid": "@lessOrEquals(formvalue('discount'), 20)", "message": "That is more than usual." } } }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.PlacesOf(ManifestKeys.Validation)
        let type = place.Node["type"]
        where !place.Node.IsOpen && type is not { IsComputed: true } && type?.Text != "warning"
        select Report(type ?? place.Node, place.Path, "only rules with \"type\": \"warning\" are used, so this one does nothing.",
            "Write \"type\": \"warning\". To stop a save, write a plugin on the server.");
}

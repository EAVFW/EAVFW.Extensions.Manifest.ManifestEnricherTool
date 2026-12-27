using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class RolesWithoutAllowed : LintRule
{
    public override string Code => "roles-without-allowed";

    public override string Title => "'roles' without the list 'allowed'";

    public override string Explanation =>
        "'roles' decides which users the user interface shows a part to. It looks for the names in 'allowed'. Without " +
        "that list there is nobody to show the part to, so it disappears for everyone.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All": { "roles": ["Sales Manager"], "columns": { "Order Number": {} } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All": { "roles": { "allowed": ["Sales Manager"] }, "columns": { "Order Number": {} } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.Places
        where place.Shape.Keys.GetValueOrDefault("roles")?.Shape == ManifestKeys.Roles
        let roles = place.Node["roles"]
        where roles is { IsComputed: false, IsOpen: false } && !HasAllowed(roles)
        select Report(roles, $"{place.Path}/roles", "there is no list 'allowed' with a role in it, so nobody sees this part.",
            "Write \"roles\": { \"allowed\": [\"Sales Manager\"] }, with the names of your roles.");

    private static bool HasAllowed(ManifestNode roles) =>
        roles["allowed"] is { } allowed && (allowed.IsComputed || allowed.Items.Count > 0);
}

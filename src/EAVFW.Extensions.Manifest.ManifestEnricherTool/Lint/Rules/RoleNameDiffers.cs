using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class RoleNameDiffers : LintRule
{
    public override string Code => "role-name-differs";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "A role that is written in two ways";

    public override string Explanation =>
        "The names of roles are compared letter by letter with the Security Roles of the user. A name that is written in " +
        "another way in one place matches nobody, and that part is not shown. The linter cannot see which roles there " +
        "are; it only compares the names in the manifest.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": {
            "Open": { "roles": { "allowed": ["Sales Manager"] }, "columns": { "Order Number": {} } },
            "Won": { "roles": { "allowed": ["Sales Manager"] }, "columns": { "Order Number": {} } },
            "Lost": { "roles": { "allowed": ["Sales manager"] }, "columns": { "Order Number": {} } }
          },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": {
            "Open": { "roles": { "allowed": ["Sales Manager"] }, "columns": { "Order Number": {} } },
            "Won": { "roles": { "allowed": ["Sales Manager"] }, "columns": { "Order Number": {} } },
            "Lost": { "roles": { "allowed": ["Sales Manager"] }, "columns": { "Order Number": {} } }
          },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        var uses = context.PlacesOf(ManifestKeys.Roles)
            .SelectMany(place => place.Node["allowed"]?.Items.Where(item => item.Text != null).Select(item => (place.Path, Node: item)) ?? [])
            .DistinctBy(use => use.Node.Position)
            .ToArray();
        var names = uses.GroupBy(use => use.Node.Text).ToDictionary(group => group.Key, group => group.Count());

        foreach (var (path, node) in uses.Where(use => names[use.Node.Text] == 1))
        {
            var similar = names.Keys.FirstOrDefault(name => names[name] > 1 && IsNearly(name, node.Text));
            if (similar != null)
                yield return Report(node, $"{path}/allowed",
                    $"'{node.Text}' is used only here, and '{similar}' is used in other places. The names of roles are compared letter by letter.",
                    "Use the name of the Security Role exactly as it is in the app.");
        }
    }

    /// <summary>The same but for spaces and capital letters, or one letter. Numbers must be the same: Level 1 is not Level 2.</summary>
    private static bool IsNearly(string a, string b) =>
        a != b && a.Where(char.IsDigit).SequenceEqual(b.Where(char.IsDigit)) &&
        (Similar.Simplify(a) == Similar.Simplify(b) || a.Length > 5 && Similar.GetDistance(a.ToLowerInvariant(), b.ToLowerInvariant()) == 1);
}

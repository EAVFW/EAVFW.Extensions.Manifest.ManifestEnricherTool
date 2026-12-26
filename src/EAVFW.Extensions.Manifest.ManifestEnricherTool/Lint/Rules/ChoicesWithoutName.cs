using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ChoicesWithoutName : LintRule
{
    public override string Code => "choices-without-name";

    public override string Title => "The type 'choices' without its names";

    public override string Explanation =>
        "One record can have several choices, so they are kept in a table of their own. The table takes its names from " +
        "the type. Without them it has no name, and making the complete manifest or the tables stops.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Tags": { "type": { "type": "choices", "options": { "Urgent": 0, "Gift": 1 } } }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Tags": { "type": { "type": "choices", "name": "Order Tag", "pluralName": "Order Tags", "options": { "Urgent": 0, "Gift": 1 } } }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from attribute in context.Attributes
        where attribute.TypeName == "choices" && attribute.Type?.IsOpen != true
        let missing = new[] { "name", "pluralName" }.Where(name => IsMissing(attribute.Type?[name])).ToArray()
        where missing.Length > 0
        select Report(attribute.Type?.Position ?? attribute.Position, $"{attribute.Path}/type",
            $"'choices' gets a table of its own, and has no {string.Join(" and no ", missing.Select(name => $"'{name}'"))} for it.",
            $"Write \"name\": \"{attribute.Entity.Key} {attribute.Key.TrimEnd('s')}\", \"pluralName\": \"{attribute.Entity.Key} {attribute.Key.TrimEnd('s')}s\".");

    private static bool IsMissing(ManifestNode node) => node == null || !node.IsComputed && string.IsNullOrWhiteSpace(node.Text);
}

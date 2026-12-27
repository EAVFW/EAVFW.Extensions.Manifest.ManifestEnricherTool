using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class LookupToUnknownEntity : LintRule
{
    public override string Code => "lookup-to-unknown-entity";

    public override string Title => "A lookup that points at no entity";

    public override string Explanation =>
        "'referenceType' is the key of the entity a lookup points at, letter by letter as under 'entities'. The type 'polylookup' " +
        "has a list of them in 'referenceTypes'. When the entity is not there, the complete manifest cannot be made.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Customer": { "type": { "type": "lookup", "referenceType": "Customers" } }
          } }
        } }
        """,
        Right: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Customer": { "type": { "type": "lookup", "referenceType": "Customer" } }
          } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        if (context.Manifest.IsPart || context.Manifest.Root["entities"] is { IsOpen: true })
            yield break;

        var made = context.Attributes.SelectMany(GetMade).ToHashSet();
        foreach (var attribute in context.Attributes)
        {
            if (attribute.TypeName == "lookup" && attribute.Type?.IsOpen != true && attribute.Type?["referenceType"] == null)
                yield return Report(attribute.TypeNameNode, attribute.Path, "the lookup does not say which entity it points at, so the complete manifest cannot be made.",
                    "Write \"type\": { \"type\": \"lookup\", \"referenceType\": \"...\" } with the key of an entity.");

            foreach (var target in attribute.Targets.Where(target => target.Text != null && context.Manifest.FindEntity(target.Text) == null && !made.Contains(target.Text)))
                yield return Report(target, attribute.Path, $"it points at '{target.Text}', but there is no entity '{target.Text}'. The complete manifest cannot be made.",
                    Similar.Find(context.Manifest.Entities.Select(entity => entity.Key), target.Text) is { } similar
                        ? $"Write '{similar}'."
                        : $"Add the entity '{target.Text}', or write the key of one that is there.");
        }
    }

    /// <summary>The generation makes entities for some types, and a lookup may point at those.</summary>
    private static IEnumerable<string> GetMade(LintAttribute attribute) => attribute.TypeName switch
    {
        "choices" => [attribute.Type?["name"]?.Text],
        "polylookup" => [$"{attribute.Type?["name"]?.Text ?? $"{attribute.Entity.Key} {attribute.Key}"} Reference",
            .. attribute.Targets.Select(target => $"{attribute.Entity.Key} {target.Text} Reference")],
        _ => [],
    };
}

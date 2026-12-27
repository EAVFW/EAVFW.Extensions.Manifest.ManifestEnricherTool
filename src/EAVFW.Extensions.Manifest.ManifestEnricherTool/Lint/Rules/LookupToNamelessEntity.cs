using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class LookupToNamelessEntity : LintRule
{
    public override string Code => "lookup-to-nameless-entity";

    public override string Title => "A lookup to an entity without a primary field";

    public override string Explanation =>
        "A lookup shows the name of the record it points at: the attribute with 'isPrimaryField'. An entity without one can be " +
        "in the manifest, but as soon as a lookup points at it, the complete manifest cannot be made.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string" } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Customer": { "type": { "type": "lookup", "referenceType": "Customer" } }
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

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from lookup in context.Attributes
        where lookup.Target != null && !context.Manifest.IsPart
        group lookup by context.Manifest.FindEntity(lookup.Target) into lookups
        where lookups.Key is { HasUnknownAttributes: false } entity && !entity.AllAttributes.Any(attribute => MayBePrimary(attribute))
        select Report(lookups.Key.Node, lookups.Key.Path,
            $"the entity has no primary field, but {lookups.First().Path} points at it. The complete manifest cannot be made.",
            "Write \"isPrimaryField\": true on the attribute that is the name of a record" +
            (lookups.Key.Attributes.FirstOrDefault(attribute => attribute.TypeName is "string" or "text") is { } name ? $", such as '{name.Key}'." : "."));

    private static bool MayBePrimary(LintAttribute attribute) =>
        attribute.Node.IsOpen || attribute.Node.IsComputed || attribute.Node["isPrimaryField"] is { IsTrue: true } or { IsComputed: true };
}

using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class TypeWithoutUi : LintRule
{
    public override string Code => "type-without-ui";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "A type the user interface has no field for";

    public override string Explanation =>
        "The table gets its column, but a form shows no field for it and a list no column. Give the field a 'control' of " +
        "your own, or use a type that has a field.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Name": { "type": "string", "isPrimaryField": true }, "Seats": { "type": "int" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Name": { "type": "string", "isPrimaryField": true }, "Seats": { "type": "integer" }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from attribute in context.Attributes
        where ManifestKeys.TypesWithoutField.Contains(attribute.TypeName) && !HasControl(context, attribute)
        select Report(attribute.TypeNameNode, attribute.Path,
            $"the user interface has no field for the type '{attribute.TypeName}'.", attribute.TypeName switch
            {
                "int" => "Write \"type\": \"integer\".",
                "number" => "Write \"type\": \"decimal\".",
                "customer" when context.Manifest.Entities.FirstOrDefault(entity => entity.LogicalName == "customer") is { } customer =>
                    $"To point at the entity '{customer.Key}', write \"type\": {{ \"type\": \"lookup\", \"referenceType\": \"{customer.Key}\" }}.",
                "customer" => "Use the type 'polylookup' with 'referenceTypes'.",
                _ => "Give the field on the form a 'control' of your own.",
            });

    private static bool HasControl(LintContext context, LintAttribute attribute) =>
        context.Manifest.Root["controls"]?.Members.Any(member => member.Name.ToLowerInvariant() == attribute.TypeName) == true ||
        context.PlacesOf(ManifestKeys.Field).Any(place =>
            place.Name == attribute.Key && place.Node.Has("control") && place.Entity.FindAttribute(attribute.Key) == attribute);
}

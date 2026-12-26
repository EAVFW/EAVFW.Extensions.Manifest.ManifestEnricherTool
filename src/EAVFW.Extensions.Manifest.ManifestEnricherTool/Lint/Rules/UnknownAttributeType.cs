using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class UnknownAttributeType : LintRule
{
    public override string Code => "unknown-attribute-type";

    public override string Title => "A type that does not exist";

    public override string Explanation =>
        "The type decides the column in the table and the property in the class. For a type nobody knows there is no " +
        "column to make, so making the tables stops.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Name": { "type": "string", "isPrimaryField": true }, "Phone": { "type": "phone" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Name": { "type": "string", "isPrimaryField": true }, "Phone": { "type": { "type": "string", "format": "phone" } }
        } } } }
        """);

    private static readonly Dictionary<string, string> Instead = new()
    {
        ["phone"] = "{ \"type\": \"string\", \"format\": \"phone\" }",
        ["email"] = "{ \"type\": \"string\", \"format\": \"email\" }",
        ["url"] = "{ \"type\": \"string\", \"format\": \"url\" }",
        ["bool"] = "\"boolean\"",
        ["float"] = "\"decimal\"",
        ["double"] = "\"decimal\"",
        ["money"] = "\"decimal\"",
        ["currency"] = "\"decimal\"",
        ["long"] = "\"integer\"",
        ["picklist"] = "\"choice\"",
        ["enum"] = "\"choice\"",
        ["file"] = "\"binary\"",
        ["image"] = "\"binary\"",
        ["memo"] = "\"multilinetext\"",
        ["textarea"] = "\"multilinetext\"",
        ["timestamp"] = "\"datetime\"",
        ["uuid"] = "\"guid\"",
        ["reference"] = "\"lookup\"",
    };

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from attribute in context.Attributes
        where attribute.TypeName != null && !ManifestKeys.AttributeTypes.Contains(attribute.TypeName)
        select Report(attribute.TypeNameNode, attribute.Path,
            $"there is no type '{attribute.TypeNameNode.Text}', so the tables cannot be made.", Advise(context, attribute));

    private static string Advise(LintContext context, LintAttribute attribute)
    {
        var type = attribute.TypeName;
        if (context.Manifest.Entities.FirstOrDefault(entity => Similar.Simplify(entity.Key) == Similar.Simplify(type)) is { } target)
            return $"To point at the entity '{target.Key}', write \"type\": {{ \"type\": \"lookup\", \"referenceType\": \"{target.Key}\" }}.";

        var instead = Instead.GetValueOrDefault(type) ?? (Similar.Find(ManifestKeys.AttributeTypes, type) is { } similar ? $"\"{similar}\"" : null);
        return (instead == null ? "" : $"Write \"type\": {instead}. ") + $"The types are: {string.Join(", ", ManifestKeys.AttributeTypes)}.";
    }
}

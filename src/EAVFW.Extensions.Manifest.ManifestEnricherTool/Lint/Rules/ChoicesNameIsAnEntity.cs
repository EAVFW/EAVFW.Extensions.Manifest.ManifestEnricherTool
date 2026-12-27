using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ChoicesNameIsAnEntity : LintRule
{
    public override string Code => "choices-name-is-an-entity";

    public override string Title => "The name of 'choices' is taken";

    public override string Explanation =>
        "The type 'choices' makes an entity with the name in the type. When there is an entity with that name already, " +
        "the new one takes its place and its attributes are gone.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": {
          "Tag": { "pluralName": "Tags", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Tags": { "type": { "type": "choices", "name": "Tag", "pluralName": "Order Tags", "options": { "Urgent": 0 } } }
          } }
        } }
        """,
        Right: """
        { "entities": {
          "Tag": { "pluralName": "Tags", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Tags": { "type": { "type": "choices", "name": "Order Tag", "pluralName": "Order Tags", "options": { "Urgent": 0 } } }
          } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        // A complete manifest already has the entities that were made for choices.
        var taken = context.Manifest.Entities.Where(entity => entity.FindAttribute($"{entity.Key} Value") == null).ToDictionary(entity => entity.Key, _ => "already an entity");
        foreach (var attribute in context.Attributes.Where(attribute => attribute.TypeName == "choices"))
        {
            var name = attribute.Type?["name"];
            if (name?.Text != null && !taken.TryAdd(name.Text, $"also the name of the choices in {attribute.Path}"))
                yield return Report(name, $"{attribute.Path}/type/name", $"'{name.Text}' is {taken[name.Text]}, and these choices would take its place.",
                    $"Write a name that nothing else has, for example '{attribute.Entity.Key} {attribute.Key.TrimEnd('s')}'.");
        }
    }
}

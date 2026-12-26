using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ListInsteadOfObject : LintRule
{
    public override string Code => "list-instead-of-object";

    public override string Title => "A list where names are needed";

    public override string Explanation =>
        "Entities, attributes, forms, views, columns and options stand under their names in an object. In a list they have no names, so " +
        "nobody finds them. A list of entities, attributes or options is an error, as the tables need them.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All Orders": { "columns": ["Number"] } },
          "attributes": { "Number": { "type": "string", "isPrimaryField": true } }
        } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All Orders": { "columns": { "Number": {} } } },
          "attributes": { "Number": { "type": "string", "isPrimaryField": true } }
        } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.Places
        from member in place.Node.Named
        let expected = place.Shape.Each ?? place.Shape.Keys.GetValueOrDefault(member.Name)
        // An empty list is what some editors write for nothing.
        where expected is { Shape.Each: not null, Values: 0 } && member.Value.Kind == ManifestNodeKind.List && member.Value.Items.Count > 0
        select Report(member.Position, $"{place.Path}/{member.Name}".TrimStart('/'), $"'{member.Name}' is a list, but must be an object with names. Nothing in it is found.",
            Advise(member), member.Name is "entities" or "attributes" or "options" ? LintSeverity.Error : LintSeverity.Warning);

    private static string Advise(ManifestMember list)
    {
        var names = list.Value.Items.Select(item => item.Text).Where(name => name != null).ToArray();
        if (names.Length == 0)
            return $"Write \"{list.Name}\": {{ \"...\": {{ ... }} }}, with the name of each as its key.";

        return $"Write \"{list.Name}\": {{ {string.Join(", ", names.Select((name, number) => $"\"{name}\": {(list.Name == "options" ? number.ToString() : "{}")}"))} }}.";
    }
}

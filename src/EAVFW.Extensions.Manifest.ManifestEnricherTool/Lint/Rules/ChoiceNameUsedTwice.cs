using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ChoiceNameUsedTwice : LintRule
{
    public override string Code => "choice-name-used-twice";

    public override string Title => "Two choices with one name";

    public override string Explanation =>
        "Each choice becomes an enum in C#, named by 'name' in the type. Two choices with the same name and other options " +
        "cannot share one enum. The same list in both places is fine.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": {
            "Name": { "type": "string", "isPrimaryField": true },
            "Stage": { "type": { "type": "choice", "name": "Stage", "options": { "Cold": 0, "Warm": 1 } } }
          } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Stage": { "type": { "type": "choice", "name": "Stage", "options": { "New": 0, "Won": 1 } } }
          } }
        } }
        """,
        Right: """
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": {
            "Name": { "type": "string", "isPrimaryField": true },
            "Stage": { "type": { "type": "choice", "name": "Customer Stage", "options": { "Cold": 0, "Warm": 1 } } }
          } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Stage": { "type": { "type": "choice", "name": "Order Stage", "options": { "New": 0, "Won": 1 } } }
          } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        var seen = new Dictionary<string, LintAttribute>();
        foreach (var attribute in context.Attributes.Where(attribute => attribute.TypeName == "choice"))
        {
            var name = attribute.Type?["name"];
            if (name?.Text == null || seen.TryAdd(name.Text, attribute) || HasSameOptions(attribute, seen[name.Text]))
                continue;

            yield return Report(name, $"{attribute.Path}/type/name",
                $"'{name.Text}' is also the name of the choice in {seen[name.Text].Path}, which has other options. Each becomes an enum in C#, so the names must differ.",
                $"Write '{attribute.Entity.Key} {name.Text}'.");
        }
    }

    private static bool HasSameOptions(LintAttribute a, LintAttribute b) =>
        Describe(a).SequenceEqual(Describe(b));

    private static IEnumerable<string> Describe(LintAttribute attribute) =>
        (attribute.Type["options"]?.Named ?? []).Select(option => $"{option.Name}={ChoiceNumberUsedTwice.ReadNumber(option.Value)}");
}

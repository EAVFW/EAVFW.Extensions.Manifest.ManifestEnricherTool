using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ChoiceNumberUsedTwice : LintRule
{
    public override string Code => "choice-number-used-twice";

    public override string Title => "Two options with one number";

    public override string Explanation =>
        "A record stores the number of the option, not its name. Two options with the same number cannot be told apart " +
        "later.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Stage": { "type": { "type": "choice", "name": "Order Stage", "options": { "New": 0, "Won": 1, "Lost": 1 } } }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Stage": { "type": { "type": "choice", "name": "Order Stage", "options": { "New": 0, "Won": 1, "Lost": 2 } } }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        foreach (var attribute in context.Attributes.Where(attribute => attribute.TypeName is "choice" or "choices"))
        {
            var options = attribute.Type?["options"]?.Named ?? [];
            var numbers = options.Select(option => ReadNumber(option.Value)).Where(number => number != null).ToArray();
            var free = numbers.Select(number => decimal.TryParse(number, out var value) ? value : 0).Append(-1).Max() + 1;
            var seen = new Dictionary<string, string>();

            foreach (var option in options.Where(option => ReadNumber(option.Value) != null))
            {
                var number = ReadNumber(option.Value);
                if (!seen.TryAdd(number, option.Name))
                    yield return Report(option.Position, $"{attribute.Path}/type/options",
                        $"'{seen[number]}' and '{option.Name}' both have the number {number}. The number is what is stored, so the two become one.",
                        $"Give the new option a number that is free, such as {free}.");
            }
        }
    }

    /// <summary>The number of an option, which is written directly or as <c>value</c>.</summary>
    public static string ReadNumber(ManifestNode option) => (option.IsObject ? option["value"] : option)?.Written;
}

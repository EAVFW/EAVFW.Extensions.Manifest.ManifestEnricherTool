using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed partial class ChoiceComparedWithText : LintRule
{
    public override string Code => "choice-compared-with-text";

    public override string Title => "A filter that compares a choice with its text";

    public override string Explanation =>
        "A choice is stored as the number of the option, and a filter is sent to the server as it is written. " +
        "Compared with a text, the server refuses it and the list shows an error.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "Won": { "filter": "stage eq 'Won'", "columns": { "Number": {} } } },
          "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Stage": { "type": { "type": "choice", "name": "Order Stage", "options": { "New": 0, "Won": 1 } } }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "Won": { "filter": "stage eq 1", "columns": { "Number": {} } } },
          "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Stage": { "type": { "type": "choice", "name": "Order Stage", "options": { "New": 0, "Won": 1 } } }
        } } } }
        """);

    [GeneratedRegex(@"(?<![\w/'])(?<name>\w+)\s+(?<sign>eq|ne)\s+'(?<text>(?:[^']|'')*)'")]
    private static partial Regex Comparison();

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from filter in FilterWithManifestKey.GetFilters(context)
        where filter.Entity != null && filter.Node?.Text != null
        from Match match in Comparison().Matches(filter.Node.Text)
        let name = match.Groups["name"].Value
        let choice = filter.Entity.AllAttributes.FirstOrDefault(attribute =>
            attribute.TypeName == "choice" && name.Equals(attribute.LogicalName, StringComparison.OrdinalIgnoreCase))
        where choice != null
        select Report(filter.Node, $"{filter.Path}/filter",
            $"'{name}' is a choice, and this compares it with a text. A choice is stored as a number.",
            Advise(choice, name, match.Groups["sign"].Value, match.Groups["text"].Value));

    private static string Advise(LintAttribute choice, string name, string sign, string text)
    {
        var options = (choice.Type?["options"]?.Named ?? [])
            .Select(option => (option.Name, Number: ChoiceNumberUsedTwice.ReadNumber(option.Value)))
            .Where(option => option.Number != null).ToList();
        var meant = options.FirstOrDefault(option => Similar.Simplify(option.Name) == Similar.Simplify(text));
        return meant.Name != null ? $"Write '{name} {sign} {meant.Number}'."
            : options.Count > 0 ? $"The numbers are {string.Join(", ", options.Take(20).Select(option => $"{option.Number} for '{option.Name}'"))}."
            : "Write the number of the option.";
    }
}

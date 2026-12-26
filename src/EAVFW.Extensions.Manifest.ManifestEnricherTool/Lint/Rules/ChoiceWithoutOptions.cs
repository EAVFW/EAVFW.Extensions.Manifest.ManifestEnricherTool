using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ChoiceWithoutOptions : LintRule
{
    public override string Code => "choice-without-options";

    public override string Title => "A choice with nothing to choose";

    public override string Explanation =>
        "The options become an enum in C# and the list people choose from. Without any, making the tables stops.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Stage": { "type": { "type": "choice", "name": "Order Stage" } }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Stage": { "type": { "type": "choice", "name": "Order Stage", "options": { "New": 0, "Won": 1 } } }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from attribute in context.Attributes
        where attribute.TypeName is "choice" or "choices" && attribute.Type?.IsOpen != true
        let options = attribute.Type?["options"]
        where options == null || options.Items.Count == 0 && !options.IsComputed && !options.IsOpen && options.Members.Count == 0
        select Report(options?.Position ?? attribute.Type?.Position ?? attribute.Position, $"{attribute.Path}/type",
            $"a '{attribute.TypeName}' must have 'options'.", "Write \"options\": { \"New\": 0, \"Won\": 1 }.");
}

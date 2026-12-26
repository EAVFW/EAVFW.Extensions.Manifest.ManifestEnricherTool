using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ChoiceNumberChanged : LintRule
{
    public override string Code => "choice-number-changed";

    public override LintSubject Subject => LintSubject.Versions;

    public override string Title => "An option that gets another number";

    public override string Explanation =>
        "Records store the number. When 'Won' goes from 1 to 2, every record that was won now shows the option that has " +
        "1.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Stage": { "type": { "type": "choice", "name": "Order Stage", "options": { "New": 0, "Lost": 1, "Won": 2 } } }
            } }
        } }
        """,
        Right: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Stage": { "type": { "type": "choice", "name": "Order Stage", "options": { "New": 0, "Won": 1, "Lost": 2 } } }
            } }
        } }
        """,
        Kept: """
        { "version": "1.0.0",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Stage": { "type": { "type": "choice", "name": "Order Stage", "options": { "New": 0, "Won": 1 } } }
            } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from change in context.Changes?.Attributes ?? []
        where change.After.TypeName is "choice" or "choices" && change.Before.TypeName == change.After.TypeName
        from option in change.After.Type?["options"]?.Named ?? []
        let earlier = change.Before.Type?["options"]?[option.Name]
        where earlier != null
        let before = ChoiceNumberUsedTwice.ReadNumber(earlier)
        let after = ChoiceNumberUsedTwice.ReadNumber(option.Value)
        where before != null && after != null && before != after
        select Report(option.Position, $"{change.After.Path}/type/options/{option.Name}",
            $"the number was {before} in version {context.Newest.Manifest.Version} and is now {after}. Records store the number, so they would change meaning.",
            $"Keep {before}, and give new options numbers that were never used.");
}

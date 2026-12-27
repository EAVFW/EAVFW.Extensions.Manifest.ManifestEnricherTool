using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class TwoPrimaryFields : LintRule
{
    public override string Code => "two-primary-fields";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "Several primary fields";

    public override string Explanation =>
        "The primary field is the name of a record: in lookups, in links and at the top of the page. Only one can be " +
        "that, and the first one is taken.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true }, "Title": { "type": "string", "isPrimaryField": true }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true }, "Title": { "type": "string" }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        foreach (var entity in context.Manifest.Entities)
        {
            var primary = entity.Attributes.Where(attribute => attribute.Node["isPrimaryField"] is { IsTrue: true }).ToArray();
            if (primary.Length > 1)
                yield return Report(primary[1].Position, entity.Path,
                    $"{string.Join(" and ", primary.Select(attribute => $"'{attribute.Key}'"))} have 'isPrimaryField', but only the first is used as the name of a record.",
                    "Keep it on one of them.");
        }
    }
}

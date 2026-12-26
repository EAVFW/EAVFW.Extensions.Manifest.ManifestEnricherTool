using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>Found by <see cref="LintSettings"/>.</summary>
public sealed class SettingsRule : LintRule
{
    public const string RuleCode = "lint-settings";

    public override string Code => RuleCode;

    public override string Title => $"A mistake in {LintSettings.FileName}";

    public override string Explanation =>
        "This file stands beside the manifest and says which rules are turned off. Every entry needs a reason, " +
        "so that the next one can see whether it still holds. 'where' is a path in the manifest, with * for anything, " +
        "and may be left out.";

    public override bool IsAlwaysOn => true;

    private const string Manifest = """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true }
        } } } }
        """;

    public override LintExample Example { get; } = new(Manifest, Manifest,
        Settings: """
        {
          "off": [
            { "rule": "type-without-ui", "reason": "" }
          ]
        }
        """,
        RightSettings: """
        {
          "off": [
            { "rule": "type-without-ui", "where": "entities/Meter/*", "reason": "Only a machine writes these." }
          ],
          "extraKeys": ["graphId"],
          "names": { "controls": ["ColorControl"], "functions": ["isWeekend"] }
        }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        context.ReadFindings.Where(finding => finding.Code == RuleCode);
}

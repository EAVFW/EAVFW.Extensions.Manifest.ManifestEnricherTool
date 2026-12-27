using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>Found by <see cref="ManifestReader"/>, as only one of the two is left after reading.</summary>
public sealed class KeyWrittenTwice : LintRule
{
    private const string RuleCode = "key-written-twice";

    public override string Code => RuleCode;

    public override string Title => "A key that stands twice in one object";

    public override string Explanation =>
        "JSON has room for one value for each key. The last one counts, and everything in the first one is gone without a word.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "integer" },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """);

    public static LintFinding Describe(SourcePosition position, string path, string key, SourcePosition earlier) =>
        new(RuleCode, LintSeverity.Error, position, path,
            $"'{key}' is already in line {earlier.Line}. Only this one counts, and what stands there is gone.", "Make the two into one.");

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        context.ReadFindings.Where(finding => finding.Code == RuleCode);
}

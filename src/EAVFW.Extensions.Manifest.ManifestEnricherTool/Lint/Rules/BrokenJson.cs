using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>Found by <see cref="ManifestReader"/>, as nothing can be checked in a file that cannot be read.</summary>
public sealed class BrokenJson : LintRule
{
    public const string RuleCode = "broken-json";

    public override string Code => RuleCode;

    public override string Title => "A file that cannot be read as JSON";

    public override string Explanation =>
        "The place is where the reader stopped. The mistake is most often there or just before it: a comma, a quote " +
        "or a bracket that is missing or left over. Comments are allowed.";

    public override bool IsAlwaysOn => true;

    public override LintExample Example { get; } = new(
        Wrong: """
        { "version": "1.0.0" "entities": {} }
        """,
        Right: """
        { "version": "1.0.0", "entities": {} }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        context.ReadFindings.Where(finding => finding.Code == RuleCode);
}

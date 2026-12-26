using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed partial class UnknownVariable : LintRule
{
    public override string Code => "unknown-variable";

    public override string Title => "A variable that does not exist";

    public override string Explanation =>
        "[variables('name')] is replaced by what stands under 'variables'. With a name that is not there the value " +
        "becomes empty, or making the complete manifest stops far from the mistake. Capital and small letters count.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "variables": { "audit": { "Created On": { "type": "datetime" } } },
          "entities": { "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "[merge()]": "[variables('Audit')]"
        } } } }
        """,
        Right: """
        { "variables": { "audit": { "Created On": { "type": "datetime" } } },
          "entities": { "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "[merge()]": "[variables('audit')]"
        } } } }
        """);

    [GeneratedRegex(@"variables\('(?<name>[^']+)'\)(\.(?<member>\w+))?")]
    private static partial Regex Variable();

    public override IEnumerable<LintFinding> Check(LintContext context) => Look(context.Manifest, context.Manifest.Written, "");

    private IEnumerable<LintFinding> Look(LintManifest manifest, ManifestNode node, string path)
    {
        if (node.Value is string text && text.StartsWith('[') && !text.StartsWith("[["))
        {
            foreach (Match use in Variable().Matches(text))
            {
                if (Describe(manifest, use.Groups["name"].Value, use.Groups["member"].Value) is var (message, fix) && message != null)
                    yield return Report(node, path, message, fix);
            }
        }

        foreach (var finding in node.Members.SelectMany(member => Look(manifest, member.Value, path.Length == 0 ? member.Name : $"{path}/{member.Name}"))
            .Concat(node.Items.SelectMany(item => Look(manifest, item, path))))
            yield return finding;
    }

    private static (string Message, string Fix) Describe(LintManifest manifest, string name, string member)
    {
        var variable = manifest.FindVariable(name);
        if (variable == null)
            return manifest.IsPart ? default : ($"there is no variable '{name}'. The value becomes empty, and nothing says so later.",
                Advise(manifest.Written["variables"], name, "The variables are"));

        return member.Length > 0 && !manifest.IsPart && variable.IsObject && !variable.IsOpen && !variable.Has("[merge()]") && !variable.Has(member)
            ? ($"the variable '{name}' has no '{member}'. The value becomes empty, and nothing says so later.", Advise(variable, member, "It has"))
            : default;
    }

    private static string Advise(ManifestNode node, string name, string introduction)
    {
        var names = node?.Named.Select(member => member.Name).ToArray() ?? [];
        if (names.Length == 0)
            return $"Add '{name}' under 'variables'.";

        var similar = Similar.Find(names, name);
        return (similar == null ? "" : $"Write '{similar}'. ") + $"{introduction}: {string.Join(", ", names)}. Capital and small letters count.";
    }
}

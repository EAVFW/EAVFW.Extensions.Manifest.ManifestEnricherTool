using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>What <c>--explain</c> says about a rule.</summary>
public static class LintExplanation
{
    public static string Write(LintRule rule)
    {
        var example = rule.Example;
        var text = new StringBuilder()
            .AppendLine($"{rule.Code} ({rule.Severity.ToString().ToLowerInvariant()}): {rule.Title}")
            .AppendLine()
            .AppendLine(rule.Explanation);

        foreach (var other in example.Others ?? new Dictionary<string, string>())
            Show(text, other.Key, other.Value);

        if (example.Kept != null)
            Show(text, "The version that is kept in manifests/", example.Kept);

        // The rule about the settings has the same manifest twice.
        var place = example.File == null ? "" : $", in {example.File}";
        if (example.Wrong != example.Right)
        {
            Show(text, $"Wrong{place}", example.Wrong);
            Show(text, $"Right{place}", example.Right);
        }

        if (example.Settings != null)
            Show(text, example.RightSettings == null ? $"With this in {LintSettings.FileName}" : $"Wrong, in {LintSettings.FileName}", example.Settings);
        if (example.RightSettings != null)
            Show(text, $"Right, in {LintSettings.FileName}", example.RightSettings);

        text.AppendLine().Append(rule.IsAlwaysOn
            ? "This rule cannot be turned off."
            : $$"""To turn it off, write in {{LintSettings.FileName}} beside the manifest: { "off": [ { "rule": "{{rule.Code}}", {{(rule.Subject == LintSubject.Project ? "" : "\"where\": \"entities/Order/*\", ")}}"reason": "..." } ] }""");
        return text.ToString();
    }

    private static void Show(StringBuilder text, string heading, string example)
    {
        text.AppendLine().AppendLine($"{heading}:");
        foreach (var line in example.Split('\n').Select(line => line.TrimEnd('\r')))
            text.AppendLine($"  {line}".TrimEnd());
    }
}
